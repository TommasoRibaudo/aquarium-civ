"""#352 AnimBench renderer: track.json + render.json -> sheet.png, curves.png, clip.mp4/.gif at 1x and 0.25x.

Usage: /c/Python311/python Tools/AnimBench/render.py <out/clip dir> [--no-video] [--ffmpeg PATH] [--width N]

Peg dolls are drawn the way the style kit builds them (PegDoll: tapered tunic, round head and hair, two stub arms, one prop)
in the palette's flat colours (parsed from View/Palette.cs), through a fake orthographic camera at BoxCamera's default
yaw 28 / pitch 34 (and a level side view). An approximation for timing and staging: the Editor is the authority for the look.
"""
import json
import math
import os
import re
import shutil
import subprocess
import sys
import time

from PIL import Image, ImageDraw, ImageFont

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.normpath(os.path.join(HERE, "..", ".."))
PALETTE_CS = os.path.join(REPO, "AquariumCiv", "Assets", "Game", "View", "Palette.cs")

# PegDoll proportions (adult units; times the doll's scale)
BODY_H, SHOULDER_X, ARM_LEN, HEAD_R, BODY_R, BODY_RT = 0.13, 0.046, 0.075, 0.043, 0.055, 0.038
HEAD_Y = BODY_H + 0.04


# ----------------------------------------------------------------------------------------------- palette
def hexrgb(h):
    h = h.lstrip("#")
    return (int(h[0:2], 16), int(h[2:4], 16), int(h[4:6], 16))


def load_palette():
    pal = {}
    try:
        src = open(PALETTE_CS, encoding="utf-8").read()
    except OSError:
        src = ""
    for name, hx in re.findall(r"(\w+) = H\(\"#([0-9A-Fa-f]{6})\"\)", src):
        pal[name] = hexrgb(hx)
    for name, body in re.findall(r"(\w+) = \{([^}]*)\}", src):
        cols = re.findall(r"H\(\"#([0-9A-Fa-f]{6})\"\)", body)
        if cols:
            pal[name] = [hexrgb(c) for c in cols]
    defaults = {
        "GrassA": (141, 170, 91), "GrassB": (122, 156, 78), "Dirt": (176, 141, 98), "Water": (111, 166, 168),
        "LeafA": (110, 154, 75), "LeafB": (92, 138, 69), "Bark": (107, 78, 58), "WoodLight": (164, 123, 85),
        "RockLight": (189, 183, 173), "Rock": (162, 156, 147), "Iron": (74, 68, 64), "Hide": (185, 140, 98),
        "Thatch": (207, 166, 94), "Ember": (196, 67, 43), "Fire": (255, 154, 60), "FireCore": (255, 224, 122),
        "Straw": (224, 194, 122), "Canvas": (226, 211, 179), "Plaster": (239, 227, 204), "Door": (90, 61, 43),
        "Tunics": [(181, 82, 59), (79, 124, 168), (217, 164, 65)], "Skins": [(241, 201, 165)], "Hair": [(59, 42, 32)],
        "Accents": [(224, 64, 42), (242, 182, 48), (46, 134, 200)],
    }
    for k, v in defaults.items():
        pal.setdefault(k, v)
    return pal


PAL = load_palette()


def mix(a, b, t):
    return tuple(int(round(a[i] + (b[i] - a[i]) * t)) for i in range(3))


def darker(c, k=0.75):
    return tuple(int(v * k) for v in c)


def doll_look(seed, camp):
    tunics, skins, hair, acc = PAL["Tunics"], PAL["Skins"], PAL["Hair"], PAL["Accents"]
    tunic = tunics[seed % len(tunics)]
    if camp:
        tunic = mix(tunic, PAL["Hide"], 0.4)
    return {
        "tunic": tunic,
        "skin": skins[(seed // 7) % len(skins)],
        "hair": hair[(seed // 35) % len(hair)],
        "accent": acc[(seed // 3) % len(acc)] if camp else None,
    }


# ----------------------------------------------------------------------------------------------- fonts
def font(size, bold=False):
    for name in (("arialbd.ttf" if bold else "arial.ttf"), "DejaVuSans.ttf"):
        for d in ("C:/Windows/Fonts", "/usr/share/fonts/truetype/dejavu"):
            p = os.path.join(d, name)
            if os.path.exists(p):
                return ImageFont.truetype(p, size)
    return ImageFont.load_default()


# ----------------------------------------------------------------------------------------------- camera
def v_add(a, b):
    return (a[0] + b[0], a[1] + b[1], a[2] + b[2])


def v_mul(a, k):
    return (a[0] * k, a[1] * k, a[2] * k)


def euler_cam(pitch, yaw):
    """Unity: Quaternion.Euler(pitch, yaw, 0) applied to the unit axes (rotate about x, then about y)."""
    p, y = math.radians(pitch), math.radians(yaw)

    def rot(v):
        x, yy, z = v
        y1 = yy * math.cos(p) - z * math.sin(p)
        z1 = yy * math.sin(p) + z * math.cos(p)
        x2 = x * math.cos(y) + z1 * math.sin(y)
        z2 = -x * math.sin(y) + z1 * math.cos(y)
        return (x2, y1, z2)

    return rot((1, 0, 0)), rot((0, 1, 0)), rot((0, 0, 1))


class Cam:
    """Orthographic camera: world point -> pixel (x, y) and depth (larger = farther)."""

    def __init__(self, yaw, pitch, w, h):
        self.r, self.u, self.f = euler_cam(pitch, yaw)
        self.pitch = pitch
        self.w, self.h = w, h
        self.scale, self.cx, self.cy = 100.0, 0.0, 0.0

    def screen(self, p):
        return (p[0] * self.r[0] + p[1] * self.r[1] + p[2] * self.r[2], p[0] * self.u[0] + p[1] * self.u[1] + p[2] * self.u[2])

    def depth(self, p):
        return p[0] * self.f[0] + p[1] * self.f[1] + p[2] * self.f[2]

    def px(self, p):
        sx, sy = self.screen(p)
        return (self.w * 0.5 + (sx - self.cx) * self.scale, self.h * 0.5 - (sy - self.cy) * self.scale)

    def fit(self, pts, margin=0.12, span=None, focus=None):
        if focus is not None:
            self.cx, self.cy = self.screen((focus[0], 0.06, focus[1]))
            span = span or 1.2
            self.scale = self.w / span
            return
        xs, ys = zip(*[self.screen(p) for p in pts]) if pts else ((0,), (0,))
        x0, x1, y0, y1 = min(xs), max(xs), min(ys), max(ys)
        self.cx, self.cy = (x0 + x1) / 2, (y0 + y1) / 2
        wx, wy = max(x1 - x0, 0.2) + 2 * margin, max(y1 - y0, 0.2) + 2 * margin
        self.scale = min(self.w / wx, self.h / wy)
        if span:
            self.scale = self.w / span


def view_angles(view, cam):
    yaw, pitch = cam.get("yaw", 28.0), cam.get("pitch", 34.0)
    if view == "side":
        return cam.get("sideYaw", yaw + 90.0), 4.0
    return yaw, pitch


def action_side_yaw(track):
    """A level side view across the action: perpendicular to the first hit's doll -> target line, else to the widest motion."""
    def yaw_across(dx, dz):
        # look along the perpendicular, so the action runs left to right on screen
        return math.degrees(math.atan2(dz, -dx)) if abs(dx) + abs(dz) > 1e-6 else None
    objs = {o["id"]: o for o in track["objects"]}
    dolls = {d["id"]: d for d in track["dolls"]}
    for h in track.get("hits", []):
        tg = h.get("target")
        d = dolls.get(h["doll"])
        if tg is None or d is None:
            continue
        f = h["f0"]
        if tg in objs:
            tp = objs[tg]["ch"]["pos"][f]
            tx_, tz_ = tp[0], tp[2]
        elif tg in dolls:
            tx_, tz_ = dolls[tg]["ch"]["x"][f], dolls[tg]["ch"]["z"][f]
        else:
            continue
        y = yaw_across(tx_ - d["ch"]["x"][f], tz_ - d["ch"]["z"][f])
        if y is not None:
            return y
    best, by = 0.0, None
    for d in track["dolls"]:
        xs, zs = d["ch"]["x"], d["ch"]["z"]
        dx, dz = xs[-1] - xs[0], zs[-1] - zs[0]
        if dx * dx + dz * dz > best and dx * dx + dz * dz > 0.01:
            best, by = dx * dx + dz * dz, yaw_across(dx, dz)
    return by


# ----------------------------------------------------------------------------------------------- frames (affine)
def fpoint(fr, p):
    o = fr
    return (o[0] + o[3] * p[0] + o[6] * p[1] + o[9] * p[2],
            o[1] + o[4] * p[0] + o[7] * p[1] + o[10] * p[2],
            o[2] + o[5] * p[0] + o[8] * p[1] + o[11] * p[2])


def hull(points):
    pts = sorted(set((round(x, 2), round(y, 2)) for x, y in points))
    if len(pts) <= 2:
        return pts

    def cross(o, a, b):
        return (a[0] - o[0]) * (b[1] - o[1]) - (a[1] - o[1]) * (b[0] - o[0])

    lower, upper = [], []
    for p in pts:
        while len(lower) >= 2 and cross(lower[-2], lower[-1], p) <= 0:
            lower.pop()
        lower.append(p)
    for p in reversed(pts):
        while len(upper) >= 2 and cross(upper[-2], upper[-1], p) <= 0:
            upper.pop()
        upper.append(p)
    return lower[:-1] + upper[:-1]


RING = [(math.cos(a * math.pi / 4), math.sin(a * math.pi / 4)) for a in range(8)]


def prism_hull(cam, fr, r0, r1, y0, y1):
    pts = []
    for c, s in RING:
        pts.append(cam.px(fpoint(fr, (c * r0, y0, s * r0))))
        pts.append(cam.px(fpoint(fr, (c * r1, y1, s * r1))))
    return hull(pts)


# Prop shapes in the prop's own frame (PegDoll.BuildProp): ("seg", a, b, colour, width) / ("blob", centre, radius, colour)
def prop_shapes(kind):
    W, R, I = PAL["WoodLight"], PAL["RockLight"], PAL["Iron"]
    k = kind
    if k == "Spear":
        return [("seg", (0, -0.05, 0), (0, 0.17, 0), W, 0.009), ("seg", (0, 0.165, 0), (0, 0.205, 0), R, 0.02)]
    if k == "Axe":
        return [("seg", (0, -0.05, 0), (0, 0.15, 0), W, 0.016), ("seg", (0, 0.115, 0.0), (0, 0.115, -0.056), I, 0.05)]
    if k == "Hoe":
        return [("seg", (0, -0.05, 0), (0, 0.19, 0), W, 0.014), ("seg", (0, 0.185, 0), (0, 0.17, -0.05), I, 0.03)]
    if k in ("Rod", "MeasuringRod"):
        return [("seg", (0, -0.03, 0), (0, 0.29, 0), W if k == "Rod" else PAL["Plaster"], 0.008), ("seg", (0, 0.29, 0), (0, 0.19, -0.004), I, 0.003)]
    if k == "Hammer":
        return [("seg", (0, -0.03, 0), (0, 0.1, 0), W, 0.014), ("seg", (0, 0.1, 0.021), (0, 0.1, -0.037), I, 0.03)]
    if k == "Broom":
        return [("seg", (0, -0.05, 0), (0, 0.15, 0), W, 0.012), ("blob", (0, -0.075, 0), 0.03, PAL["Straw"])]
    if k == "Stick":
        return [("seg", (0, -0.08, 0), (0, 0.18, 0), PAL["Bark"], 0.012)]
    if k == "Fish":
        return [("seg", (0, -0.015, 0), (0, 0.085, 0), W, 0.006), ("blob", (0, 0.0, -0.012), 0.018, PAL["Water"])]
    if k == "Basket":
        return [("blob", (0, -0.01, 0), 0.038, PAL["Thatch"]), ("blob", (0, 0.008, 0), 0.02, PAL["Ember"])]
    if k == "Bowl":  # #365: a clay bowl of stew
        return [("blob", (0, -0.008, 0), 0.034, (198, 111, 78)), ("blob", (0, 0.006, 0), 0.022, (204, 133, 51))]
    if k in ("Bucket", "BucketEmpty", "BucketMuddy"):
        top = {"Bucket": PAL["Water"], "BucketMuddy": (107, 77, 43), "BucketEmpty": PAL["Door"]}[k]
        return [("blob", (0, -0.06, 0), 0.032, W), ("blob", (0, -0.04, 0), 0.018, top)]
    if k == "Rabbit":
        return [("seg", (0, 0, -0.05), (0, 0, 0.05), (150, 135, 118), 0.04)]
    if k in ("Bundle", "Sack"):
        return [("blob", (0, 0, 0), 0.05, PAL["Canvas"])]
    if k == "Log":
        return [("seg", (0, 0, -0.08), (0, 0, 0.08), PAL["Bark"], 0.035)]
    if k == "Lantern":
        return [("blob", (0, -0.035, 0), 0.022, PAL["Lamp"] if "Lamp" in PAL else (255, 200, 107))]
    if k == "Egg":  # #428: a white duck egg
        return [("blob", (0, 0.012, 0), 0.017, (247, 245, 230))]
    if k == "Feather":
        return [("seg", (0, 0.0, 0), (0, 0.13, 0), (247, 245, 235), 0.02)]
    if k in ("Bow", "BowFletched"):
        sh = [("seg", (0, -0.02, 0), (0, 0.14, 0), PAL["Bark"], 0.01)]
        if k == "BowFletched":
            sh.append(("blob", (0.012, 0.0, 0), 0.012, (250, 248, 238)))
        return sh
    return [("blob", (0, 0, 0), 0.03, (150, 150, 150))]


# ----------------------------------------------------------------------------------------------- #897 houses, ladders, piles
# Colours the house looks use that Palette.cs may not have yet (#894/#895 add them): mixes as in F:/GameDev-media/686-houses/houses.py.
def _derived():
    P = PAL
    def m(a, b, t):
        return mix(P.get(a, (128, 128, 128)), P.get(b, (128, 128, 128)), t)
    return {
        "Daub": m("PlasterWarm", "Loam", 0.42) if "PlasterWarm" in P else mix((232, 210, 174), (155, 122, 85), 0.42),
        "Wattle": m("Bark", "Thatch", 0.35), "ThatchOld": m("Thatch", "Loam", 0.38), "ThatchDark": m("Thatch", "Bark", 0.38),
        "TerraDark": m("Terracotta", "Bark", 0.22), "SlateDark": m("Slate", "Iron", 0.3), "Shingle": m("WoodLight", "Rock", 0.45),
        "Tar": m("Timber", "Iron", 0.45), "FaluRed": m("Terracotta", "Ember", 0.35), "Ochre": m("Thatch", "PlasterWarm", 0.35),
        "Turf": P.get("GrassB", (122, 156, 78)),
    }


def look_col(o, key, default):
    name = (o.get("look") or {}).get(key)
    if not name:
        return default
    if name.startswith("#"):
        return hexrgb(name)
    if name in PAL and not isinstance(PAL[name], list):
        return PAL[name]
    d = _derived()
    return d.get(name, default)


HOUSE_BIAS = 0.25  # house faces draw before a doll standing on them or in front of them (nobody walks behind a house in these clips)
INSIDE_BIAS = 3.0  # the dark inside (#897, owner 2026-12-04) draws before every other face of the house: anything standing covers it


def _poly(prims, cam, pts, col, bias=HOUSE_BIAS, outline=True, normal=None):
    """A flat face (world points), culled when its normal faces away from the camera."""
    if normal is not None and normal[0] * cam.f[0] + normal[1] * cam.f[1] + normal[2] * cam.f[2] > 0.02:
        return
    c = (sum(p[0] for p in pts) / len(pts), sum(p[1] for p in pts) / len(pts), sum(p[2] for p in pts) / len(pts))
    px = [cam.px(p) for p in pts]

    def draw(dr, px=px, col=col):
        dr.polygon(px, fill=col, outline=darker(col, 0.72) if outline else None)
    prims.append((cam.depth(c) + bias, draw))


def _seg(prims, cam, a, b, col, width, bias=0.0):
    c = ((a[0] + b[0]) / 2, (a[1] + b[1]) / 2, (a[2] + b[2]) / 2)
    pa, pb = cam.px(a), cam.px(b)

    def draw(dr, pa=pa, pb=pb):
        dr.line([pa, pb], fill=col, width=max(1, int(width * cam.scale)))
    prims.append((cam.depth(c) + bias, draw))


def house_prims(o, ch, f, cam, prims):
    p = ch["pos"][f]
    st = lambda k, d=0.0: ch[k][f] if k in ch else d
    yaw = math.radians(ch["yaw"][f])
    fx, fz = math.sin(yaw), math.cos(yaw)     # front (toward the camera side)
    ax, az = -fz, fx                          # along the front, left to right as seen
    w, d, eave, rise, over, thick = st("w"), st("d"), st("eave"), st("rise"), st("over"), st("thick")
    mode = int(st("mode"))
    strips, old_off, panels = int(st("strips")), int(st("oldOff")), int(st("panels"))
    wipes = [st("wipe%d" % i) for i in range(3)]
    wipe = min(wipes) if panels >= 3 else 0.0
    stone, storey, walls, daub, done = int(st("stone")), int(st("storey")), int(st("walls")), int(st("daub")), st("done") > 0.5
    roof_old = look_col(o, "roofOld", PAL["Thatch"])
    roof_new = look_col(o, "roofNew", PAL["Thatch"])
    wall_old = look_col(o, "wallOld", PAL["Plaster"])
    wall_new = look_col(o, "wallNew", wall_old)
    low_new = look_col(o, "lowNew", None)
    course = (o.get("look") or {}).get("walls") == "course"
    # the insides (owner 2026-12-04, RoofPlan.Shell): rafters + battens on these front bands, the dark inside, the strip popping in
    rafters, inside, roof_on = int(st("rafters")), int(st("inside")), int(st("roofOn", 1.0))
    pop_band, pop_scale = int(st("popBand", -1.0)), st("popScale", 1.0)
    dark_floor = darker(PAL.get("Loam", (120, 90, 60)), 0.42)
    dark_board = darker(PAL["Timber"], 0.5)
    dark_fill = darker(PAL["Timber"], 0.36)
    dark_wall = darker(wall_old, 0.42)
    rafter_col = PAL["Timber"]
    batten_col = PAL.get("WoodLight", mix(PAL["Timber"], (230, 210, 170), 0.4))

    def P(u, out, y):
        return (p[0] + fx * out + ax * u, y, p[2] + fz * out + az * u)

    def N(nu, nout, ny):
        return (fx * nout + ax * nu, ny, fz * nout + az * nu)

    hd, hw = d / 2, w / 2
    # the walls' height: R.d's old storey, then the upper one; R.b's courses
    top = eave
    if mode == 2 and storey >= 2:
        top = st("e1")
    if mode == 1 and course:
        top = eave * min(3, walls) / 3.0
    if mode == 1 and walls == 0:
        top = 0.0
    floor_y = eave * 0.55 if low_new is not None else -1

    def wall_col(i, y0, y1):
        if mode == 1:
            if course:
                return wall_old
            half_new = st("daub%d" % (0 if i == 0 else 1), 1.0 if daub >= (1 if i == 0 else 2) else 0.0) > 0.5
            return wall_new if half_new else wall_old
        if low_new is not None and y1 <= floor_y + 1e-4:
            return low_new if stone > i else wall_old
        return wall_new if wipes[i] >= 1.0 else wall_old

    side_walls_up = top > 0 and (mode != 1 or course or walls >= 3)
    if inside == 2:  # Floor: no roof frame yet; the floor and the inner faces of the walls that stand
        _poly(prims, cam, [P(-hw, hd, 0.003), P(hw, hd, 0.003), P(hw, -hd, 0.003), P(-hw, -hd, 0.003)], dark_floor, bias=INSIDE_BIAS + 0.1, normal=N(0, 0, 1))
        if side_walls_up:
            for su in (-1, 1):
                _poly(prims, cam, [P(su * hw, hd, top), P(su * hw, -hd, top), P(su * hw, -hd, 0), P(su * hw, hd, 0)], dark_wall, bias=INSIDE_BIAS, normal=N(-su, 0, 0))
            _poly(prims, cam, [P(hw, -hd, top), P(-hw, -hd, top), P(-hw, -hd, 0), P(hw, -hd, 0)], dark_wall, bias=INSIDE_BIAS, normal=N(0, 1, 0))
    if inside == 1:  # Attic: a dark ceiling at the wall plate (the boards of the floor above); the roof() below adds the fill under the roof
        ce = top if top > 0 else eave
        _poly(prims, cam, [P(-hw, hd, ce), P(hw, hd, ce), P(hw, -hd, ce), P(-hw, -hd, ce)], dark_board, bias=INSIDE_BIAS + 0.1, normal=N(0, 0, 1))
        for j in range(1, 6):  # the boards' joints
            uu = -hw + j * w / 6
            _seg(prims, cam, P(uu, hd, ce + 0.001), P(uu, -hd, ce + 0.001), darker(dark_board, 0.75), 0.004, INSIDE_BIAS + 0.05)
    # front wall: three panels (R.a 6), each wiping top to bottom behind the brush
    if top > 0:
        for i in range(3):
            u0, u1 = -hw + i * w / 3, -hw + (i + 1) * w / 3
            if mode == 1 and not course:
                if (i < 2 and walls < 1) or (i == 2 and walls < 2):
                    continue
            bands = [(0.0, top)] if floor_y < 0 else [(0.0, floor_y), (floor_y, top)]
            for (y0, y1) in bands:
                col = wall_col(i, y0, y1)
                if mode != 1 and 0.0 < wipes[i] < 1.0 and not (low_new is not None and y1 <= floor_y + 1e-4):
                    ym = y1 - (y1 - y0) * wipes[i]
                    _poly(prims, cam, [P(u0, hd, ym), P(u1, hd, ym), P(u1, hd, y0), P(u0, hd, y0)], wall_old, normal=N(0, 1, 0))
                    _poly(prims, cam, [P(u0, hd, y1), P(u1, hd, y1), P(u1, hd, ym), P(u0, hd, ym)], wall_new, normal=N(0, 1, 0))
                else:
                    _poly(prims, cam, [P(u0, hd, y1), P(u1, hd, y1), P(u1, hd, y0), P(u0, hd, y0)], col, normal=N(0, 1, 0))
        side_new = (mode != 1 and panels >= 3 and wipe >= 1.0) or (mode == 1 and daub >= 2)
        sc = wall_new if side_new else wall_old
        if side_walls_up:
            for su in (-1, 1):
                _poly(prims, cam, [P(su * hw, hd, top), P(su * hw, -hd, top), P(su * hw, -hd, 0), P(su * hw, hd, 0)], sc, normal=N(su, 0, 0))
            _poly(prims, cam, [P(hw, -hd, top), P(-hw, -hd, top), P(-hw, -hd, 0), P(hw, -hd, 0)], sc, normal=N(0, -1, 0))
        # the door
        du = st("doorU")
        dh = min(0.17, top * 0.8)
        if dh > 0.04 and (mode != 1 or walls >= 2):
            _poly(prims, cam, [P(du - 0.05, hd + 0.002, dh), P(du + 0.05, hd + 0.002, dh), P(du + 0.05, hd + 0.002, 0), P(du - 0.05, hd + 0.002, 0)], PAL["Door"], bias=HOUSE_BIAS - 0.01, normal=N(0, 1, 0))
    # R.d: the corner posts of the upper storey
    if mode == 2 and storey >= 1:
        e1 = st("e1")
        for su in (-1, 1):
            for so in (-1, 1):
                _seg(prims, cam, P(su * hw, so * hd, eave), P(su * hw, so * hd, e1), PAL["Timber"], 0.02, HOUSE_BIAS - 0.02)
        if storey < 2:
            _seg(prims, cam, P(-hw, hd, e1), P(hw, hd, e1), PAL["Timber"], 0.018, HOUSE_BIAS - 0.02)

    # the roof
    def roof(e, rs, ov, th, laid, gone, bare):
        """laid: bands drawn new; gone: bands removed from the top (R.d); bare: unlaid bands are not covered yet.
        The rafters + battens (channel rafters) and the attic fill (inside 1) come from RoofPlan.Shell, never from here."""
        run = hd + ov
        ohx = ov * 0.7

        def y_at(fr):
            return e + th + rs * (1 - (1 - fr) * run / hd)

        def ring(fr, su):
            return P(su * (hw + ohx), run * (1 - fr), y_at(fr))
        nrm = N(0, rs, run)
        for k in range(3):
            f0, f1 = k / 3, (k + 1) / 3
            if rafters & (1 << k):
                # five rafters at the gable pitch over this band, a batten across them
                for j in range(5):
                    uu = -hw + j * w / 4
                    _seg(prims, cam, P(uu, run * (1 - f0), y_at(f0) - 0.004), P(uu, run * (1 - f1), y_at(f1) - 0.004), rafter_col, 0.013, HOUSE_BIAS + 0.02)
                fb = (k + 0.5) / 3
                _seg(prims, cam, P(-hw - ohx, run * (1 - fb), y_at(fb)), P(hw + ohx, run * (1 - fb), y_at(fb)), batten_col, 0.009, HOUSE_BIAS + 0.01)
                if k == 2:  # the ridge beam
                    _seg(prims, cam, P(-hw - ohx * 0.5, 0, y_at(1)), P(hw + ohx * 0.5, 0, y_at(1)), rafter_col, 0.014, HOUSE_BIAS + 0.01)
            if (gone and k >= 3 - gone) or (bare and k >= laid):
                continue
            col = roof_new if k < laid else roof_old
            pts = [ring(f1, -1), ring(f1, 1), ring(f0, 1), ring(f0, -1)]
            if k == pop_band and abs(pop_scale - 1.0) > 1e-3:
                c = tuple(sum(q[i] for q in pts) / 4 for i in range(3))
                pts = [tuple(c[i] + (q[i] - c[i]) * pop_scale for i in range(3)) for q in pts]
            _poly(prims, cam, pts, col, normal=nrm)
        if not bare or laid >= 3:
            back = roof_new if laid >= 3 else roof_old
            _poly(prims, cam, [P(-hw - ohx, 0, y_at(1)), P(hw + ohx, 0, y_at(1)), P(hw + ohx, -run, y_at(0)), P(-hw - ohx, -run, y_at(0))], back, normal=N(0, -rs, run))
        # the gable ends (wall colour) up to the roof's underside: they stand with the roof frame
        sc2 = wall_new if ((mode != 1 and panels >= 3 and wipe >= 1.0) or done or (mode == 1 and daub >= 2)) else wall_old

        def gable(su):
            return [P(su * hw, hd, e), P(su * hw, hd, e + th), P(su * hw, 0, e + th + rs), P(su * hw, -hd, e + th), P(su * hw, -hd, e)]
        for su in (-1, 1):
            _poly(prims, cam, gable(su), sc2, normal=N(su, 0, 0))
        if inside == 1:
            # the attic's dark fill: the back slope's underside and the gables' inner faces (drawn first: everything else covers them)
            _poly(prims, cam, [P(-hw, 0, e + th + rs), P(hw, 0, e + th + rs), P(hw, -hd, e + th), P(hw, -hd, e - 0.002), P(-hw, -hd, e - 0.002), P(-hw, -hd, e + th)], dark_fill, bias=INSIDE_BIAS, outline=False, normal=N(0, rs, -run))
            for su in (-1, 1):
                _poly(prims, cam, gable(su), dark_fill, bias=INSIDE_BIAS, outline=False, normal=N(-su, 0, 0))

    if mode == 2:
        if roof_on == 1 and storey == 0:
            roof(eave, rise, over, thick, 0, old_off, False)
        if roof_on == 2 or storey >= 2:
            roof(st("e1"), st("rise1"), st("over1"), st("thick1"), strips, 0, True)
    elif mode == 1:
        if walls >= 3:
            roof(top, rise, over, thick, strips, 0, True)
    else:
        roof(eave, rise, over, thick, strips, 0, False)

    # the rest of the look comes in at the done beat: a chimney, the windows
    if done:
        e = st("e1") if mode == 2 else eave
        rs = st("rise1") if mode == 2 else rise
        cx = hw * 0.55
        ch_top = e + rs + 0.08
        for (a, b, nn) in (((cx - 0.03, hd * 0.2), (cx + 0.03, hd * 0.2), N(0, 1, 0)), ((cx + 0.03, hd * 0.2), (cx + 0.03, -0.0), N(1, 0, 0))):
            _poly(prims, cam, [P(a[0], a[1], ch_top), P(b[0], b[1], ch_top), P(b[0], b[1], e + rs * 0.5), P(a[0], a[1], e + rs * 0.5)], PAL["Stone"] if "Stone" in PAL else PAL["Rock"], bias=HOUSE_BIAS - 0.05, normal=nn)
        wy = min(e * 0.6, 0.18)
        for wu in (-hw * 0.55,):
            _poly(prims, cam, [P(wu - 0.035, hd + 0.003, wy + 0.035), P(wu + 0.035, hd + 0.003, wy + 0.035), P(wu + 0.035, hd + 0.003, wy - 0.03), P(wu - 0.035, hd + 0.003, wy - 0.03)], PAL.get("WindowLit", (255, 217, 138)), bias=HOUSE_BIAS - 0.01, normal=N(0, 1, 0))


def tent_prims(o, ch, f, cam, prims):
    p = ch["pos"][f]
    st = lambda k, d=0.0: ch[k][f] if k in ch else d
    if st("tentGone") > 0.5:
        return
    yaw = math.radians(ch["yaw"][f])
    fx, fz = math.sin(yaw), math.cos(yaw)
    r = 0.16
    h = 0.3 * (1 - 0.85 * st("slump"))
    col = look_col(o, "tent", PAL["Hide"])
    band = look_col(o, "band", _derived()["Ochre"])
    n = 10
    apex = (p[0], h, p[2])
    for i in range(n):
        a0, a1 = 2 * math.pi * i / n, 2 * math.pi * (i + 1) / n
        b0 = (p[0] + math.cos(a0) * r, 0, p[2] + math.sin(a0) * r)
        b1 = (p[0] + math.cos(a1) * r, 0, p[2] + math.sin(a1) * r)
        am = (a0 + a1) / 2
        nrm = (math.cos(am) * h, r, math.sin(am) * h)
        _poly(prims, cam, [apex, b1, b0], col, bias=0.15, normal=nrm)
    # the band: three arcs round the camera side, at a third of the height
    front_a = math.atan2(fz, fx)
    arcs = int(st("arcs"))
    yb = h * 0.35
    rb = r * (1 - 0.35) + 0.004
    for k in range(arcs):
        c0 = front_a + (k - 1) * math.radians(55)
        pts = []
        for j in range(7):
            a = c0 - math.radians(26) + math.radians(52) * j / 6
            pts.append((p[0] + math.cos(a) * rb, yb, p[2] + math.sin(a) * rb))
        for j in range(6):
            _seg(prims, cam, pts[j], pts[j + 1], band, 0.022, 0.1)
    for k in range(int(st("dots"))):
        a = front_a + math.radians(-20 + 25 * k)
        q = (p[0] + math.cos(a) * rb * 1.02, yb + 0.03, p[2] + math.sin(a) * rb * 1.02)
        x, y = cam.px(q)
        rr = max(2, 0.008 * cam.scale)
        prims.append((cam.depth(q) + 0.05, lambda dr, x=x, y=y, rr=rr: dr.ellipse([x - rr, y - rr, x + rr, y + rr], fill=PAL["Ember"])))
    if st("pelt") > 0.5:
        dx, dz = fx * r * 0.75, fz * r * 0.75
        q0, q1 = (p[0] + dx, h * 0.62, p[2] + dz), (p[0] + dx * 1.2, h * 0.3, p[2] + dz * 1.2)
        _seg(prims, cam, q0, q1, darker(PAL["Hide"], 0.7), 0.045, 0.05)
    if st("hurdle") > 0.5:
        ax, az = -fz, fx
        c = (p[0] - ax * (r + 0.07), 0, p[2] - az * (r + 0.07))
        a = (c[0] - fx * 0.06, 0, c[2] - fz * 0.06)
        b = (c[0] + fx * 0.06, 0, c[2] + fz * 0.06)
        _poly(prims, cam, [(a[0], 0.08, a[2]), (b[0], 0.08, b[2]), b, a], _derived()["Wattle"], bias=0.0, normal=None)


def ladder_prims(o, ch, f, cam, prims):
    st = lambda k, d=0.0: ch[k][f] if k in ch else d
    raise_ = st("raise")
    foot = ch["pos"][f]
    top = (st("tx"), st("ty"), st("tz"))
    ly = st("ly")
    l0, l1 = (st("lx0"), ly, st("lz0")), (st("lx1"), ly, st("lz1"))
    k = raise_ * raise_ * (3 - 2 * raise_)
    a = tuple(l0[i] + (foot[i] - l0[i]) * k for i in range(3))
    b = tuple(l1[i] + (top[i] - l1[i]) * k for i in range(3))
    if 0 < raise_ < 1:
        b = (b[0], b[1] + 0.12 * math.sin(math.pi * raise_), b[2])
    dx, dz = b[0] - a[0], b[2] - a[2]
    # the rails' offset: across the ladder, level
    L = math.hypot(dx, dz) or 1.0
    sx, sz = -dz / L * 0.032, dx / L * 0.032
    if raise_ > 0.5:
        # leaning: across is along the wall, i.e. perpendicular to the foot-to-top ground direction
        pass
    n = max(2, int(st("rungs", 4)))
    col = PAL["WoodLight"]
    pts = [tuple(a[i] + (b[i] - a[i]) * j / (n + 1) for i in range(3)) for j in range(n + 2)]
    for j in range(n + 1):
        p0, p1 = pts[j], pts[j + 1]
        for s in (-1, 1):
            _seg(prims, cam, (p0[0] + s * sx, p0[1], p0[2] + s * sz), (p1[0] + s * sx, p1[1], p1[2] + s * sz), darker(col, 0.85), 0.009)
    for j in range(1, n + 1):
        q = pts[j]
        _seg(prims, cam, (q[0] - sx, q[1], q[2] - sz), (q[0] + sx, q[1], q[2] + sz), col, 0.007)


ITEM_COLS = {1: "Timber", 2: "Wattle", 3: "Turf", 4: "Hide", 5: "Bucket"}


def item_col(o, kind):
    if kind == 6:  # R.d: an old bundle pulled off the roof
        return look_col(o, "roofOld", PAL["Thatch"])
    if kind in ITEM_COLS:
        nm = ITEM_COLS[kind]
        return PAL.get(nm) if nm in PAL else _derived().get(nm, (140, 110, 80))
    return look_col(o, "item", PAL["Thatch"])


def pile_prims(o, ch, f, cam, prims):
    p = ch["pos"][f]
    n = int(ch["n"][f]) if "n" in ch else 0
    yaw = math.radians(ch["yaw"][f])
    fx, fz = math.sin(yaw), math.cos(yaw)
    ax, az = -fz, fx
    col = item_col(o, 0)
    for i in range(n):
        u = ((i % 3) - 1) * 0.03
        y = 0.02 + 0.02 * (i // 3)
        q = (p[0] + ax * u, y, p[2] + az * u)
        x, yy = cam.px(q)
        rx, ry = 0.022 * cam.scale, 0.014 * cam.scale

        def draw(dr, x=x, yy=yy, rx=rx, ry=ry):
            dr.rounded_rectangle([x - rx, yy - ry, x + rx, yy + ry], radius=max(1, ry * 0.5), fill=col, outline=darker(col, 0.6))
        prims.append((cam.depth(q), draw))


def item_prims(o, ch, f, cam, prims):
    p = ch["pos"][f]
    kind = int(ch["kind"][f]) if "kind" in ch else 0
    sc = ch["scale"][f] if "scale" in ch else 1.0
    col = item_col(o, kind)
    x, y = cam.px(p)
    rx, ry = 0.024 * sc * cam.scale, 0.015 * sc * cam.scale
    if kind == 1:
        rx, ry = 0.05 * cam.scale, 0.01 * cam.scale

    def draw(dr):
        dr.rounded_rectangle([x - rx, y - ry, x + rx, y + ry], radius=max(1, ry * 0.5), fill=col, outline=darker(col, 0.55))
    prims.append((cam.depth(p) - 0.02, draw))


def fence_prims(o, ch, f, cam, prims):
    p = ch["pos"][f]
    b = (ch["x1"][f], 0, ch["z1"][f])
    top = ch["top"][f]
    col = PAL["WoodLight"]
    for q in (p, b):
        _seg(prims, cam, (q[0], 0, q[2]), (q[0], top + 0.01, q[2]), darker(col, 0.8), 0.014)
    for yy in (top, top * 0.55):
        _seg(prims, cam, (p[0], yy, p[2]), (b[0], yy, b[2]), col, 0.01)


# ----------------------------------------------------------------------------------------------- the scene at one frame
class Scene:
    def __init__(self, track, render):
        self.t = track
        self.r = render
        self.dolls = []
        for i, d in enumerate(track["dolls"]):
            rd = render["dolls"][i]
            self.dolls.append({"meta": d, "r": rd, "look": doll_look(d["seed"], d.get("camp", True))})
        self.objects = track["objects"]
        self.n = track["frames"]
        hits = set()
        for h in track.get("hits", []):
            for f in range(h["f0"], h["f1"] + 1):
                hits.add(f)
        self.hit_frames = hits
        self.answers = set()
        for p in track.get("principles", []):
            for m in p.get("marks", []):
                if m["kind"] == "answer":
                    self.answers.add(int(round(m["t0"] * track["fps"])))

    def fit_points(self):
        pts = []
        for d in self.dolls:
            for f in range(0, self.n, max(1, self.n // 60)):
                g = d["r"]["ground"][f]
                pts.append((g[0], 0.0, g[1]))
                pts.append((g[0], 0.24 * d["meta"]["scale"], g[1]))
        for o in self.objects:
            for f in range(0, self.n, max(1, self.n // 30)):
                p = o["ch"]["pos"][f]
                pts.append(tuple(p))
        return pts

    def draw(self, img, cam, f, labels=False, mark_hits=True):
        dr = ImageDraw.Draw(img)
        s = cam.scale
        self.draw_ground(dr, cam)
        prims = []  # (depth, fn)

        for o in self.objects:
            self.object_prims(o, f, cam, prims)
        for d in self.dolls:
            self.doll_prims(d, f, cam, prims)

        # shadows first (on the ground), then everything far to near
        for dep, fn in sorted((p for p in prims if p[0] is None), key=lambda p: 0):
            fn(dr)
        for dep, fn in sorted((p for p in prims if p[0] is not None), key=lambda p: -p[0]):
            fn(dr)

        if mark_hits:
            for d in self.dolls:
                ch = d["meta"]["ch"]
                if ch["hit"][f] > 0.5:
                    x, y = cam.px(ch["tip"][f])
                    rr = max(5, 0.03 * s)
                    dr.ellipse([x - rr, y - rr, x + rr, y + rr], outline=(230, 30, 30), width=max(2, int(s / 180)))
        if labels:
            fnt = font(max(10, int(s * 0.045)))
            for d in self.dolls:
                if d["r"]["hidden"][f]:
                    continue
                hx, hy = cam.px(d["meta"]["ch"]["head"][f])
                dr.text((hx, hy - 0.08 * s * d["meta"]["scale"] * (d["r"]["size"][f] if "size" in d["r"] else 1.0) - 4), d["meta"]["id"], fill=(30, 30, 30), font=fnt, anchor="ms")
            for o in self.objects:
                if o["kind"] in ("rabbit",):
                    x, y = cam.px(o["ch"]["pos"][f])
                    dr.text((x, y - 0.07 * s), o["id"], fill=(60, 50, 40), font=fnt, anchor="ms")

    def draw_ground(self, dr, cam):
        w, h = cam.w, cam.h
        dr.rectangle([0, 0, w, h], fill=PAL["GrassA"])
        # cell lines every 0.1 u (the site grid): a scale you can count
        line = mix(PAL["GrassA"], PAL["GrassB"], 0.55)
        # find the world range visible: unproject corners on the ground plane roughly
        span = (w / cam.scale) * 1.6 + (h / cam.scale) * 2.5
        cx, cz = self.ground_centre(cam)
        k0 = int(math.floor((cx - span) * 10)); k1 = int(math.ceil((cx + span) * 10))
        j0 = int(math.floor((cz - span) * 10)); j1 = int(math.ceil((cz + span) * 10))
        for k in range(k0, k1 + 1):
            x = k / 10.0
            dr.line([cam.px((x, 0, j0 / 10.0)), cam.px((x, 0, j1 / 10.0))], fill=line, width=1)
        for j in range(j0, j1 + 1):
            z = j / 10.0
            dr.line([cam.px((k0 / 10.0, 0, z)), cam.px((k1 / 10.0, 0, z))], fill=line, width=1)

    def ground_centre(self, cam):
        # the ground point under the screen centre (ortho: walk back along the view direction to y = 0)
        best = None
        for d in self.dolls[:1]:
            g = d["r"]["ground"][0]
            best = (g[0], g[1])
        if best is None and self.objects:
            p = self.objects[0]["ch"]["pos"][0]
            best = (p[0], p[2])
        return best or (0.0, 0.0)

    # ---------------------------------------------------------------- dolls
    def doll_prims(self, d, f, cam, prims):
        r = d["r"]
        if r["hidden"][f]:
            return
        sc = d["meta"]["scale"] * (r["size"][f] if "size" in r else 1.0)  # B90 fix: the drawn size (a fit inside a shop's opening)
        look = d["look"]
        body = r["body"][f]
        arms = (r["armL"][f], r["armR"][f])
        prop = r["prop"][f]
        s = cam.scale
        g = r["ground"][f]

        # shadow
        def shadow(dr, b=body):
            x, y = cam.px((b[0], 0.0, b[2]))  # under the body as drawn (a hop's offset moves it off the planned spot)
            rx = BODY_R * 1.1 * sc * s
            ry = rx * max(0.15, math.sin(math.radians(cam.pitch)))
            dr.ellipse([x - rx, y - ry, x + rx, y + ry], fill=darker(PAL["GrassA"], 0.78))
        prims.append((None, shadow))

        centre = fpoint(body, (0, BODY_H * 0.5 * sc, 0))
        dep_body = cam.depth(centre)
        tunic = look["tunic"]
        outline = darker(tunic, 0.55)

        def draw_body(dr):
            poly = prism_hull(cam, body, BODY_R * sc, BODY_RT * sc, 0.0, BODY_H * sc)
            dr.polygon(poly, fill=tunic, outline=outline)
            belt = prism_hull(cam, body, 0.0505 * sc, 0.0475 * sc, BODY_H * 0.42 * sc - 0.006 * sc, BODY_H * 0.42 * sc + 0.006 * sc)
            dr.polygon(belt, fill=mix(tunic, PAL["Door"], 0.6))
            if look["accent"]:
                band = prism_hull(cam, body, 0.0445 * sc, 0.040 * sc, BODY_H * 0.8 * sc - 0.012 * sc, BODY_H * 0.8 * sc + 0.012 * sc)
                dr.polygon(band, fill=look["accent"])
        prims.append((dep_body, draw_body))

        head = fpoint(body, (0, HEAD_Y * sc, 0))
        hair_c = fpoint(body, (0, HEAD_Y * sc + 0.012 * sc, 0.008 * sc))
        hr = HEAD_R * sc * s

        def draw_hair(dr):
            x, y = cam.px(hair_c)
            rr = 0.047 * sc * s
            dr.ellipse([x - rr, y - rr * 0.85, x + rr, y + rr * 0.85], fill=look["hair"])

        def draw_head(dr):
            x, y = cam.px(head)
            dr.ellipse([x - hr, y - hr, x + hr, y + hr], fill=look["skin"], outline=darker(look["skin"], 0.7))
            if look["accent"]:
                # the camp headband: a bright strip across the brow
                bw = max(1, int(0.02 * sc * s))
                dr.line([(x - hr * 0.98, y - hr * 0.05), (x + hr * 0.98, y - hr * 0.05)], fill=look["accent"], width=bw)
        dh, dhair = cam.depth(head), cam.depth(hair_c)
        # the head and hair sit just above the body: nudge them nearer so the body never covers its own head
        prims.append((min(dh, dep_body) - 0.0005, draw_head))
        prims.append((min(dhair, dep_body) - (0.001 if dhair < dh else 0.0), draw_hair))

        for i, arm in enumerate(arms):
            sh = (arm[0], arm[1], arm[2])
            hand = fpoint(arm, (0, -ARM_LEN * sc, 0))
            elbow = fpoint(arm, (0, -ARM_LEN * 0.78 * sc, 0))
            dep = cam.depth(fpoint(arm, (0, -ARM_LEN * 0.5 * sc, 0)))

            def draw_arm(dr, sh=sh, hand=hand, elbow=elbow):
                a, b, c = cam.px(sh), cam.px(elbow), cam.px(hand)
                wsl = max(2, int(0.026 * sc * s))
                dr.line([a, b], fill=tunic, width=wsl)
                rr = max(1.5, 0.013 * sc * s)
                dr.ellipse([a[0] - wsl / 2, a[1] - wsl / 2, a[0] + wsl / 2, a[1] + wsl / 2], fill=tunic)
                dr.line([b, c], fill=look["skin"], width=max(2, int(0.022 * sc * s)))
                dr.ellipse([c[0] - rr, c[1] - rr, c[0] + rr, c[1] + rr], fill=look["skin"])
            prims.append((dep - 0.0002, draw_arm))

        if prop:
            fr = prop["f"]
            for shp in prop_shapes(prop["k"]):
                if shp[0] == "seg":
                    a, b = fpoint(fr, shp[1]), fpoint(fr, shp[2])
                    if a[1] < 0 and b[1] < 0:
                        continue
                    if a[1] < 0 or b[1] < 0:  # cut at the ground: in the game the grass hides the rest
                        lo_, hi_ = (a, b) if a[1] < 0 else (b, a)
                        k = hi_[1] / (hi_[1] - lo_[1])
                        a, b = hi_, (hi_[0] + (lo_[0] - hi_[0]) * k, 0.0, hi_[2] + (lo_[2] - hi_[2]) * k)
                    dep = cam.depth(((a[0] + b[0]) / 2, (a[1] + b[1]) / 2, (a[2] + b[2]) / 2))

                    def draw_seg(dr, a=a, b=b, col=shp[3], wd=shp[4]):
                        dr.line([cam.px(a), cam.px(b)], fill=col, width=max(2, int(wd * s)))
                    prims.append((dep - 0.0003, draw_seg))
                else:
                    c = fpoint(fr, shp[1])

                    def draw_blob(dr, c=c, rad=shp[2], col=shp[3]):
                        x, y = cam.px(c)
                        rr = max(2, rad * s)
                        dr.ellipse([x - rr, y - rr, x + rr, y + rr], fill=col, outline=darker(col, 0.6))
                    prims.append((cam.depth(c) - 0.0003, draw_blob))

    # ---------------------------------------------------------------- objects
    def object_prims(self, o, f, cam, prims):
        ch = o["ch"]
        if ch["visible"][f] < 0.5:
            return
        p = ch["pos"][f]
        kind = o["kind"]
        s = cam.scale
        rad = o.get("radius", 0.05)
        dep = cam.depth(p)
        if kind == "rabbit":
            act = ch["act"][f]
            yaw = math.radians(ch["yaw"][f])
            fx, fz = math.sin(yaw), math.cos(yaw)
            fur, belly = (150, 135, 118), (230, 222, 205)
            up = act == "SitUp"
            down = act == "Fallen"   # #362: on its side
            hop = p[1]
            body_c = (p[0], 0.028 + hop + (0.008 if up else 0), p[2])
            head_c = (p[0] + fx * (0.022 if up else 0.035), (0.068 if up else 0.04) + hop, p[2] + fz * (0.022 if up else 0.035))
            tail_c = (p[0] - fx * 0.035, 0.03 + hop, p[2] - fz * 0.035)

            def shadow(dr):
                x, y = cam.px((p[0], 0, p[2]))
                rx = 0.04 * s
                dr.ellipse([x - rx, y - rx * 0.5, x + rx, y + rx * 0.5], fill=darker(PAL["GrassA"], 0.8))
            prims.append((None, shadow))

            def draw(dr):
                bx, by = cam.px(body_c)
                rx, ry = 0.034 * s, (0.036 if up else 0.024) * s
                if down:
                    rx, ry = 0.036 * s, 0.017 * s
                if act == "Flee":
                    rx *= 1.15
                tx, ty = cam.px(tail_c)
                dr.ellipse([tx - 0.012 * s, ty - 0.012 * s, tx + 0.012 * s, ty + 0.012 * s], fill=belly)
                dr.ellipse([bx - rx, by - ry, bx + rx, by + ry], fill=fur, outline=darker(fur, 0.6))
                hx, hy = cam.px(head_c)
                hr = 0.018 * s
                ear = (0.045 if up else 0.03) * s
                lean = 0.3 if act == "Flee" else 0.0
                for side in (-1, 1):
                    ex = hx + side * hr * 0.45
                    dr.line([(ex, hy - hr * 0.5), (ex + side * ear * 0.15 + lean * ear, hy - ear)], fill=darker(fur, 0.9), width=max(2, int(0.008 * s)))
                dr.ellipse([hx - hr, hy - hr, hx + hr, hy + hr], fill=fur, outline=darker(fur, 0.6))
            prims.append((dep, draw))
        elif kind == "house":  # #897
            house_prims(o, ch, f, cam, prims)
        elif kind == "camptent":  # #897 R.c
            tent_prims(o, ch, f, cam, prims)
        elif kind == "ladder":  # #897
            ladder_prims(o, ch, f, cam, prims)
        elif kind == "pile":  # #897
            pile_prims(o, ch, f, cam, prims)
        elif kind == "item":  # #897
            item_prims(o, ch, f, cam, prims)
        elif kind == "fence":  # #897 L.a
            fence_prims(o, ch, f, cam, prims)
        elif kind == "marker":  # #897: a hit's target (the strip, the panel): the house draws it
            return
        elif kind in ("duck", "duckling"):  # #428: the game's DuckFrame (body, head forward, the neck out, wings up when spread)
            yaw = math.radians(ch["yaw"][f])
            fx, fz = math.sin(yaw), math.cos(yaw)
            def stv(name):
                v = ch.get(name)
                return v[f] if isinstance(v, list) and f < len(v) else 0.0
            wing, neck = stv("wing"), stv("neck")
            small = kind == "duckling"
            k = 0.36 if small else 1.0
            body_col = (219, 184, 82) if small else (128, 97, 61)
            head_col = (219, 184, 82) if small else (36, 102, 56)
            hop = p[1]
            body_c = (p[0], 0.018 * k + hop, p[2])
            reach = (0.034 + 0.02 * neck) * k
            head_c = (p[0] + fx * reach, (0.04 - 0.008 * neck) * k + hop, p[2] + fz * reach)

            def shadow(dr):
                x, y = cam.px((p[0], 0, p[2]))
                rx = 0.03 * k * s
                dr.ellipse([x - rx, y - rx * 0.5, x + rx, y + rx * 0.5], fill=darker(PAL["Water"], 0.8))
            prims.append((None, shadow))

            def draw(dr):
                bx, by = cam.px(body_c)
                rx, ry = 0.032 * k * s, 0.02 * k * s
                dr.ellipse([bx - rx, by - ry, bx + rx, by + ry], fill=body_col, outline=darker(body_col, 0.6))
                if wing > 5:
                    up = 0.03 * math.sin(math.radians(min(wing, 90)))
                    for side in (-1, 1):
                        sx = (p[0] + side * fz * 0.03, 0.03 + up + hop, p[2] - side * fx * 0.03)
                        dr.line([cam.px((p[0], 0.026 + hop, p[2])), cam.px(sx)], fill=darker(body_col, 0.8), width=max(3, int(0.012 * s)))
                hx, hy = cam.px(head_c)
                hr = 0.014 * k * s
                dr.ellipse([hx - hr, hy - hr, hx + hr, hy + hr], fill=head_col, outline=darker(head_col, 0.6))
                bk = cam.px((head_c[0] + fx * 0.016 * k, head_c[1] - 0.003 * k, head_c[2] + fz * 0.016 * k))
                dr.ellipse([bk[0] - hr * 0.5, bk[1] - hr * 0.35, bk[0] + hr * 0.5, bk[1] + hr * 0.35], fill=(242, 166, 38))
            prims.append((dep, draw))
        elif kind == "fire":
            def draw(dr):
                x, y = cam.px((p[0], 0, p[2]))
                rx = 0.1 * s
                ry = rx * max(0.2, math.sin(math.radians(cam.pitch)))
                dr.ellipse([x - rx, y - ry, x + rx, y + ry], fill=PAL["Rock"], outline=darker(PAL["Rock"], 0.6))
                tip = cam.px((p[0], 0.13, p[2]))
                dr.polygon([(x - rx * 0.55, y), (x + rx * 0.55, y), tip], fill=PAL["Fire"])
                tip2 = cam.px((p[0], 0.08, p[2]))
                dr.polygon([(x - rx * 0.3, y), (x + rx * 0.3, y), tip2], fill=PAL["FireCore"])
                act = ch["act"][f]
                if act.startswith("flare"):  # #365/#370: the fire flares and sparks rise (HitFx draws them in the game)
                    g = f
                    while g > 0 and ch["act"][g - 1] == act:
                        g -= 1
                    age = (f - g) / 30.0
                    k = max(0.0, 1.0 - age / 0.4)
                    tip3 = cam.px((p[0], 0.13 + 0.07 * k, p[2]))
                    dr.polygon([(x - rx * 0.7, y), (x + rx * 0.7, y), tip3], fill=PAL["FireCore"])
                    for i in range(6):
                        a = i * 1.9
                        sx_, sy_ = cam.px((p[0] + math.cos(a) * 0.04 * (1 + age * 2), 0.12 + age * (0.25 + 0.04 * i), p[2] + math.sin(a) * 0.04 * (1 + age * 2)))
                        rr = max(1.5, 0.012 * s * max(0.2, 1.0 - age / 0.9))
                        dr.ellipse([sx_ - rr, sy_ - rr, sx_ + rr, sy_ + rr], fill=(255, 205, 70))
            prims.append((dep, draw))
        elif kind == "pot":  # #365: the stew pot on its stones; steam blobs rise at the top of each stir
            def draw(dr):
                x, y = cam.px((p[0], 0, p[2]))
                rx = 0.07 * s
                ry = rx * max(0.2, math.sin(math.radians(cam.pitch)))
                dr.ellipse([x - rx, y - ry, x + rx, y + ry], fill=PAL["Rock"], outline=darker(PAL["Rock"], 0.6))
                bx, by = cam.px((p[0], 0.07, p[2]))
                rr = 0.05 * s
                dr.ellipse([bx - rr, by - rr * 0.9, bx + rr, by + rr * 0.9], fill=(198, 111, 78), outline=darker((198, 111, 78), 0.6))
                tx, ty = cam.px((p[0], 0.11, p[2]))
                dr.ellipse([tx - rr * 0.85, ty - rr * 0.3, tx + rr * 0.85, ty + rr * 0.3], fill=(204, 133, 51))
                act = ch["act"][f]
                if act.startswith("steam"):
                    g = f
                    while g > 0 and ch["act"][g - 1] == act:
                        g -= 1
                    age = (f - g) / 30.0
                    k = min(1.0, age / 1.2)
                    for i, dx in enumerate((-0.012, 0.014)):
                        sx_, sy_ = cam.px((p[0] + dx + 0.01 * math.sin(age * 4 + i), 0.13 + k * (0.16 + 0.03 * i), p[2]))
                        rr2 = max(1.5, 0.022 * s * (1.0 - max(0.0, (k - 0.6) / 0.4)))
                        dr.ellipse([sx_ - rr2, sy_ - rr2, sx_ + rr2, sy_ + rr2], fill=(236, 238, 240), outline=(200, 204, 208))
            prims.append((dep, draw))
        elif kind == "bush":
            berries = int(round(ch.get("berries", [0] * (f + 1))[f]))

            def draw(dr):
                x, y = cam.px((p[0], rad * 0.8, p[2]))
                rr = rad * s
                dr.ellipse([x - rr, y - rr * 0.9, x + rr, y + rr * 0.9], fill=PAL["LeafB"], outline=darker(PAL["LeafB"], 0.6))
                for i in range(berries):
                    a = i * 2.39996
                    q = 0.35 + 0.5 * ((i * 0.618) % 1.0)
                    bx, by = x + math.cos(a) * rr * q, y + math.sin(a) * rr * q * 0.8
                    br = max(2, 0.014 * s)
                    dr.ellipse([bx - br, by - br, bx + br, by + br], fill=(181, 40, 60))
            prims.append((dep, draw))
        elif kind == "tree":
            def draw(dr):
                a, b = cam.px((p[0], 0, p[2])), cam.px((p[0], 0.3, p[2]))
                dr.line([a, b], fill=PAL["Bark"], width=max(3, int(0.03 * s)))
                rr = rad * 1.4 * s
                dr.ellipse([b[0] - rr, b[1] - rr, b[0] + rr, b[1] + rr], fill=PAL["LeafA"], outline=darker(PAL["LeafA"], 0.6))
            prims.append((dep, draw))
        elif kind in ("water", "pond", "puddle"):
            sz = o.get("size") or [rad * 2, rad * 2]

            def draw(dr):
                pts = []
                for k in range(16):
                    a = k * math.pi / 8
                    pts.append(cam.px((p[0] + math.cos(a) * sz[0] / 2, 0.0, p[2] + math.sin(a) * sz[1] / 2)))
                dr.polygon(pts, fill=PAL["Water"], outline=darker(PAL["Water"], 0.7))
            prims.append((None, draw))
        elif kind == "spear":
            yaw = math.radians(ch["yaw"][f])
            d = (math.sin(yaw) * 0.11, 0.0, math.cos(yaw) * 0.11)

            def draw(dr):
                a, b = cam.px(v_add(p, v_mul(d, -1))), cam.px(v_add(p, d))
                dr.line([a, b], fill=PAL["WoodLight"], width=max(2, int(0.009 * s)))
                dr.ellipse([b[0] - 3, b[1] - 3, b[0] + 3, b[1] + 3], fill=PAL["RockLight"])
            prims.append((dep, draw))
        elif kind in B86_KINDS:  # B86: the house pieces and the things people move about on them
            self.b86_prims(o, f, cam, prims, kind, p, rad)
        elif kind == "soup":  # #1101 (B98): the pot over the fire, its three poles, the carrying pole, the ladle, the fire itself
            _soup_prims(o, f, cam, prims)
        elif kind in TRADE_KINDS:  # B87 / B90: the market's parts and the shop counter
            self.trade_prims(o, f, cam, prims, kind, p, rad)
        elif kind == "mill":  # #930 (B89.11): the post mill or the smock mill, its body (cap) at its yaw, the sails at their spin, the cloths
            self.mill_prims(o, f, cam, prims)
        else:
            col = {"ball": PAL["Accents"][0], "berry": (181, 40, 60), "fish": PAL["Water"], "basket": PAL["Thatch"],
                   "stash": PAL["Hide"], "tent": PAL["Canvas"], "songbird": (190, 100, 60), "mat": (185, 140, 98), "patch": (120, 30, 90), "snare": (150, 120, 80), "sack": (200, 180, 130), "spray": PAL["Water"], "snowball": (245, 248, 252)}.get(kind, (140, 140, 140))

            def shadow(dr):
                x, y = cam.px((p[0], 0, p[2]))
                rx = rad * s
                dr.ellipse([x - rx, y - rx * 0.45, x + rx, y + rx * 0.45], fill=darker(PAL["GrassA"], 0.82))
            prims.append((None, shadow))

            sq = ch["squash"][f] if kind == "stash" and "squash" in ch else 1.0  # #361: the pile squashes when a tipped berry lands

            def draw(dr):
                x, y = cam.px((p[0], p[1] + rad, p[2]))
                rr = max(2, rad * s)
                ry = rr * sq
                dr.ellipse([x - rr * (1 + (1 - sq) * 0.5), y + rr - ry * 2 * 0.5 - ry, x + rr * (1 + (1 - sq) * 0.5), y + rr], fill=col, outline=darker(col, 0.6)) if kind == "stash" else                     dr.ellipse([x - rr, y - rr, x + rr, y + rr], fill=col, outline=darker(col, 0.6))
            prims.append((dep, draw))


    # ---------------------------------------------------------------- the mill (#930)
    def mill_prims(self, o, f, cam, prims):
        ch = o["ch"]
        P = ch["pos"][f]

        def stv(name, d=0.0):
            v = ch.get(name)
            return v[f] if isinstance(v, list) and f < len(v) else d
        body_yaw, lot_yaw, spin, base = stv("bodyYaw"), stv("lotYaw"), stv("spin"), stv("base")
        squash, town = stv("squash", 1.0), stv("town") > 0.5
        cloth = [stv("cloth%d" % i, 1.0) for i in range(4)]
        fwd = cam.f

        def W(local, yaw):  # the mill's own (x, y, z) -> world, turned as Quaternion.Euler(0, yaw, 0)
            r = math.radians(yaw)
            c, sn = math.cos(r), math.sin(r)
            x, y, z = local
            return (P[0] + x * c + z * sn, P[1] + y, P[2] - x * sn + z * c)

        def seg(a, b, col, wd, bias=0.0):
            dep = cam.depth(((a[0] + b[0]) / 2, (a[1] + b[1]) / 2, (a[2] + b[2]) / 2)) + bias

            def fn(dr, a=a, b=b):
                dr.line([cam.px(a), cam.px(b)], fill=col, width=max(1, int(wd * cam.scale)))
            prims.append((dep, fn))

        def poly(pts, col, outline=True, bias=0.0, cull=None):
            if cull is not None and (cull[0] * fwd[0] + cull[1] * fwd[1] + cull[2] * fwd[2]) > 0:
                return
            c = (sum(q[0] for q in pts) / len(pts), sum(q[1] for q in pts) / len(pts), sum(q[2] for q in pts) / len(pts))

            def fn(dr, pts=pts):
                dr.polygon([cam.px(q) for q in pts], fill=col, outline=darker(col, 0.6) if outline else None)
            prims.append((cam.depth(c) + bias, fn))

        def box(c, h, yaw, col, top=None):  # c: centre (local), h: half sizes, culled faces
            corners = {}
            for sx in (-1, 1):
                for sy in (-1, 1):
                    for sz in (-1, 1):
                        corners[(sx, sy, sz)] = W((c[0] + sx * h[0], c[1] + sy * h[1], c[2] + sz * h[2]), yaw)
            r = math.radians(yaw)
            ax = (math.cos(r), 0.0, -math.sin(r)); az = (math.sin(r), 0.0, math.cos(r)); ay = (0.0, 1.0, 0.0)
            faces = [((1, 0, 0), ax), ((-1, 0, 0), tuple(-v for v in ax)), ((0, 0, 1), az), ((0, 0, -1), tuple(-v for v in az)), ((0, 1, 0), ay), ((0, -1, 0), (0, -1, 0))]
            for (nx, ny, nz), nrm in faces:
                if nx:
                    pts = [corners[(nx, a, b)] for a, b in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
                elif ny:
                    pts = [corners[(a, ny, b)] for a, b in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
                else:
                    pts = [corners[(a, b, nz)] for a, b in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
                poly(pts, (top or col) if ny == 1 else (darker(col, 0.85) if nx else col), cull=nrm)

        timber, wood, stone = PAL.get("Timber", (110, 80, 58)), PAL["WoodLight"], PAL.get("Stone", PAL["Rock"])
        canvas = PAL["Canvas"]
        if not town:
            # the trestle (stays): four piers, the crosstrees, the main post
            for x, z in ((-0.12, 0), (0.12, 0), (0, -0.12), (0, 0.12)):
                box((x, 0.025, z), (0.025, 0.025, 0.025), lot_yaw, PAL["RockLight"])
            seg(W((-0.135, 0.065, 0), lot_yaw), W((0.135, 0.065, 0), lot_yaw), timber, 0.03)
            seg(W((0, 0.065, -0.135), lot_yaw), W((0, 0.065, 0.135), lot_yaw), timber, 0.03)
            for x, z in ((-0.11, 0), (0.11, 0), (0, -0.11), (0, 0.11)):
                seg(W((x, 0.07, z), lot_yaw), W((x * 0.15, 0.27, z * 0.15), lot_yaw), timber, 0.018)
            seg(W((0, 0.05, 0), lot_yaw), W((0, 0.34, 0), lot_yaw), timber, 0.04)
            # the body (turns): the buck and its gable roof, the door at the back
            bw, bd, by0, bh = 0.19, 0.25, 0.34, 0.22 * squash
            box((0, by0 + bh / 2, 0), (bw / 2, bh / 2, bd / 2), body_yaw, mix(wood, PAL["Rock"], 0.3))
            ry = by0 + bh
            for sd in (-1, 1):
                pts = [W((sd * (bw / 2 + 0.02), ry - 0.006, -bd / 2 - 0.02), body_yaw), W((sd * (bw / 2 + 0.02), ry - 0.006, bd / 2 + 0.02), body_yaw),
                       W((0, ry + 0.075, bd / 2 + 0.02), body_yaw), W((0, ry + 0.075, -bd / 2 - 0.02), body_yaw)]
                poly(pts, mix(timber, PAL["Iron"], 0.45), bias=-0.01)
            for zz in (-bd / 2, bd / 2):
                poly([W((-bw / 2, ry, zz), body_yaw), W((bw / 2, ry, zz), body_yaw), W((0, ry + 0.075, zz), body_yaw)], mix(wood, PAL["Rock"], 0.3), bias=-0.002)
            poly([W((-0.035, by0 + 0.005, bd / 2 + 0.003), body_yaw), W((0.035, by0 + 0.005, bd / 2 + 0.003), body_yaw), W((0.035, by0 + 0.145, bd / 2 + 0.003), body_yaw), W((-0.035, by0 + 0.145, bd / 2 + 0.003), body_yaw)], PAL["Door"], bias=-0.003, cull=(math.sin(math.radians(body_yaw)), 0, math.cos(math.radians(body_yaw))))
            # the ladder (turns): two rails and six rungs from the sill to the foot
            for sx in (-1, 1):
                seg(W((sx * 0.045, by0, bd / 2), body_yaw), W((sx * 0.05, 0.0, 0.166), body_yaw), wood, 0.012, bias=-0.004)
            for i in range(1, 7):
                u = i / 7.0
                z = bd / 2 + (0.166 - bd / 2) * u
                seg(W((-0.05, by0 * (1 - u), z), body_yaw), W((0.05, by0 * (1 - u), z), body_yaw), wood, 0.01, bias=-0.004)
            # the tail pole (turns) and its push bar
            a, b = W((0, by0 - 0.02, bd / 2 - 0.04), body_yaw), W((0.1, 0.1, 0.15), body_yaw)
            seg(a, b, timber, 0.02, bias=-0.005)
            seg(W((0.1 - 0.025 * math.sin(math.radians(40)), 0.096, 0.15 - 0.025 * math.cos(math.radians(40))), body_yaw), W((0.1 + 0.025 * math.sin(math.radians(40)), 0.096, 0.15 + 0.025 * math.cos(math.radians(40))), body_yaw), timber, 0.014, bias=-0.006)
            hub, L, wide, rest = (0.0, 0.62, -0.13), 0.4, 0.07, 45.0
            # the sacks at the front corner (stay)
            for x, z in ((-0.13, -0.14), (-0.085, -0.15)):
                c = W((x, 0.03, z), lot_yaw)

                def sack(dr, c=c):
                    x_, y_ = cam.px(c)
                    rr = 0.03 * cam.scale
                    dr.ellipse([x_ - rr, y_ - rr, x_ + rr, y_ + rr], fill=mix(canvas, PAL["Straw"], 0.15), outline=darker(canvas, 0.6))
                prims.append((cam.depth(c), sack))
        else:
            # the smock (stays): a tapering octagon on a stone foot, the stage ring with its rail
            def ring(r, y, yaw, n=8, ph=math.pi / 8):
                return [W((math.cos(ph + k * 2 * math.pi / n) * r, y, math.sin(ph + k * 2 * math.pi / n) * r), yaw) for k in range(n)]
            foot0, foot1 = ring(0.165, 0.0, lot_yaw), ring(0.16, 0.1, lot_yaw)
            sm0, sm1 = ring(0.15, 0.1, lot_yaw), ring(0.1, 0.62, lot_yaw)
            red = mix(timber, PAL["Iron"], 0.45)
            for k in range(8):
                k2 = (k + 1) % 8
                mid = ((foot0[k][0] + foot0[k2][0]) / 2 - P[0], 0, (foot0[k][2] + foot0[k2][2]) / 2 - P[2])
                poly([foot0[k], foot0[k2], foot1[k2], foot1[k]], stone, cull=mid)
                mid2 = ((sm0[k][0] + sm0[k2][0]) / 2 - P[0], 0.05, (sm0[k][2] + sm0[k2][2]) / 2 - P[2])
                poly([sm0[k], sm0[k2], sm1[k2], sm1[k]], red if k % 2 else darker(red, 0.9), cull=mid2)
            st = ring(0.19, 0.174, lot_yaw)
            sti = ring(0.135, 0.174, lot_yaw)
            for k in range(8):  # the stage's boards: eight pieces round the smock, each at its own depth
                k2 = (k + 1) % 8
                poly([sti[k], st[k], st[k2], sti[k2]], wood, bias=0.004)
            rail = ring(0.19, 0.21, lot_yaw)
            for k in range(8):
                seg(rail[k], rail[(k + 1) % 8], timber, 0.006, bias=-0.002)
                seg(st[k], rail[k], timber, 0.006, bias=-0.002)
            seg(W((-0.01 - 0.02, 0.19, 0.152), lot_yaw), W((-0.01 + 0.02, 0.19, 0.152), lot_yaw), wood, 0.03)  # the winch (stays)
            poly([W((-0.033, 0.0, -0.152), lot_yaw), W((0.033, 0.0, -0.152), lot_yaw), W((0.033, 0.15, -0.152), lot_yaw), W((-0.033, 0.15, -0.152), lot_yaw)], PAL["Door"], bias=-0.003, cull=(-math.sin(math.radians(lot_yaw)), 0, -math.cos(math.radians(lot_yaw))))
            # the cap (turns): a boat cap, its tail pole down to the stage's back rail
            box((0, 0.66 + 0.03 * squash, 0), (0.1, 0.03 * squash + 0.01, 0.125), body_yaw, mix(PAL["WoodLight"], PAL["Rock"], 0.45))
            back = 0.19 * 0.924 - 0.006
            seg(W((0, 0.64, 0.12), body_yaw), W((0, 0.214, back), body_yaw), timber, 0.018, bias=-0.004)
            hub, L, wide, rest = (0.0, 0.69, -0.15), 0.5, 0.085, 30.0
        # the windshaft's head and the four sails (turn with the body), each cloth set or furled
        hw = W(hub, body_yaw)
        frame = PAL.get("Plaster", (239, 227, 204)) if town else timber
        for i in range(4):
            a = math.radians(base - spin - rest - 90.0 * i)
            d = (-math.sin(a), math.cos(a))
            sd = (math.cos(a), math.sin(a))

            def SP(r, side, out=-0.03):  # a point on sail i: r along it, side across it (the hub's plane), out in front
                return W((hub[0] + d[0] * r + sd[0] * side, hub[1] + d[1] * r + sd[1] * side, hub[2] + out), body_yaw)
            seg(hw, SP(L, 0, -0.026), frame, 0.014, bias=-0.02)
            seg(SP(L * 0.22, wide * 1.08), SP(L * 0.98, wide * 1.08), frame, 0.007, bias=-0.02)
            for k in range(4):
                rr = L * (0.26 + 0.68 * k / 3.0)
                seg(SP(rr, 0.0), SP(rr, wide * 1.1), frame, 0.005, bias=-0.02)
            c = max(0.0, min(1.0, cloth[i]))
            ln = 0.1 + 0.9 * c
            r0, r1 = L * 0.23, L * (0.23 + 0.74 * ln)
            col = canvas if c > 0.5 else mix(canvas, PAL["Straw"], 0.35)
            th = 1.0 + 2.0 * (1.0 - c)
            poly([SP(r0, wide * 0.05), SP(r1, wide * 0.05), SP(r1, wide * (0.05 + 1.0 / th)), SP(r0, wide * (0.05 + 1.0 / th))], col, bias=-0.021)
# ----------------------------------------------------------------------------------------------- B86: the house pieces
B86_KINDS = {"hut", "smoke", "patch", "house", "bench", "barrel", "post", "rail", "pile", "alestake", "bushball", "gallery", "roof", "mug", "log", "cloth", "spigot", "table", "panel", "puff"}
DAUB, BROWN_BUSH = (214, 196, 160), (150, 112, 62)


def _b86_axes(yaw_deg):
    """The facing (sin, cos) of a yaw, and the right-hand side seen from in front (the street side)."""
    y = math.radians(yaw_deg)
    fx, fz = math.sin(y), math.cos(y)
    return (fx, fz), (-fz, fx)


def _b86_pt(base, fwd, right, x, h, o):
    """base (x, z) + right * x + fwd * o at height h."""
    return (base[0] + right[0] * x + fwd[0] * o, h, base[1] + right[1] * x + fwd[1] * o)


def _jolt(ch, f):
    act = ch["act"][f] if "act" in ch else ""
    if not act.startswith("jolt"):
        return 0.0
    g = f
    while g > 0 and ch["act"][g - 1] == act:
        g -= 1
    age = (f - g) / 30.0
    return math.sin(age * 40.0) * max(0.0, 1.0 - age / 0.25)


def _b86_prims(self, o, f, cam, prims, kind, p, rad):
    ch = o["ch"]
    s = cam.scale
    st = dict(o.get("state") or {})
    for k_, v_ in ch.items():
        if isinstance(v_, list) and f < len(v_) and isinstance(v_[f], (int, float)) and k_ not in ("yaw", "visible"):
            st[k_] = v_[f]
    def sv(name, default=0.0):
        v = ch.get(name)
        if isinstance(v, list) and f < len(v):
            return v[f]
        return st.get(name, default)
    yaw = ch["yaw"][f]
    fwd, right = _b86_axes(yaw)
    base = (p[0], p[2])
    jolt = _jolt(ch, f)
    W = lambda d: max(1, int(d * s))

    def poly(pts, fill, outline=None, width=1):
        def fn(dr, pts=pts):
            dr.polygon([cam.px(q) for q in pts], fill=fill, outline=outline or darker(fill, 0.6))
        return fn

    if kind == "house":
        w, dep = o.get("size", [0.6, 0.3])
        eave, roof = sv("eave", 0.24), sv("roof", 0.25)
        pt = lambda x, h, oo=0.0: _b86_pt(base, fwd, right, x, h, oo)
        def draw(dr):
            # the roof first (it slopes back from the eave over the front), then the wall, the door, the windows
            rf = [pt(-w / 2 - 0.04, eave, 0.05), pt(w / 2 + 0.04, eave, 0.05), pt(w / 2, eave + roof, -dep / 2), pt(-w / 2, eave + roof, -dep / 2)]
            dr.polygon([cam.px(q) for q in rf], fill=PAL["Thatch"], outline=darker(PAL["Thatch"], 0.6))
            wall = [pt(-w / 2, 0, 0), pt(w / 2, 0, 0), pt(w / 2, eave, 0), pt(-w / 2, eave, 0)]
            dr.polygon([cam.px(q) for q in wall], fill=DAUB, outline=darker(DAUB, 0.6))
            dx, dw, dh = sv("doorX"), sv("doorW", 0.1), sv("doorH", 0.15)
            dr.polygon([cam.px(q) for q in [pt(dx - dw / 2, 0, 0.001), pt(dx + dw / 2, 0, 0.001), pt(dx + dw / 2, dh, 0.001), pt(dx - dw / 2, dh, 0.001)]], fill=(52, 38, 30))
            wy, ww, wh = sv("winY", 0.15), sv("winW", 0.06), sv("winH", 0.05)
            for k in ("win0", "win1"):
                if k in st:
                    x = st[k]
                    dr.polygon([cam.px(q) for q in [pt(x - ww / 2, wy - wh / 2, 0.001), pt(x + ww / 2, wy - wh / 2, 0.001), pt(x + ww / 2, wy + wh / 2, 0.001), pt(x - ww / 2, wy + wh / 2, 0.001)]], fill=(70, 66, 70))
            uy, uw, uh = sv("upY", 0.33), sv("upW", 0.06), sv("upH", 0.06)
            for k in ("upWin0", "upWin1"):
                if k in st:
                    x = st[k]
                    dr.polygon([cam.px(q) for q in [pt(x - uw / 2, uy - uh / 2, 0.001), pt(x + uw / 2, uy - uh / 2, 0.001), pt(x + uw / 2, uy + uh / 2, 0.001), pt(x - uw / 2, uy + uh / 2, 0.001)]], fill=(70, 66, 70))
            if "gdoorX" in st:  # g.0: the gallery door, glazed (the middle upper window run down to the floor)
                x, gw, gh = st["gdoorX"], st.get("gdoorW", 0.06), st.get("gdoorH", 0.13)
                g0 = 0.23
                dr.polygon([cam.px(q) for q in [pt(x - gw / 2, g0, 0.001), pt(x + gw / 2, g0, 0.001), pt(x + gw / 2, g0 + gh, 0.001), pt(x - gw / 2, g0 + gh, 0.001)]], fill=(96, 112, 126), outline=PAL["Plaster"])
                dr.line([cam.px(pt(x, g0, 0.002)), cam.px(pt(x, g0 + gh, 0.002))], fill=PAL["Plaster"], width=W(0.004))
        prims.append((1e9, draw))
        return
    if kind == "hut":  # B86 e/f: the set A wattle hut (v1_wattle at k 0.85): daub box on a timber footing, hipped thatch, smoke holes
        w, dep = o.get("size", [0.374, 0.272])
        eave, foot = sv("eave", 0.187), sv("foot", 0.0255)
        reH, rtop, rhalf, oh = sv("roofEave", 0.166), sv("ridge", 0.516), sv("ridgeHalf", 0.0425), sv("overhang", 0.051)
        pt = lambda x, h, oo=0.0: _b86_pt(base, fwd, right, x, h, oo)
        cen = pt(0, eave * 0.5, -dep / 2)

        def face(pts, col, extra=None, outline=None):
            # one face, drawn only when it faces the camera (its centre moved along its outward normal comes nearer)
            c = tuple(sum(q[i] for q in pts) / len(pts) for i in range(3))
            a, b2, c2 = pts[0], pts[1], pts[2]
            u_ = [b2[i] - a[i] for i in range(3)]; v_ = [c2[i] - a[i] for i in range(3)]
            n = [u_[1] * v_[2] - u_[2] * v_[1], u_[2] * v_[0] - u_[0] * v_[2], u_[0] * v_[1] - u_[1] * v_[0]]
            if sum(n[i] * (c[i] - cen[i]) for i in range(3)) < 0:
                n = [-x for x in n]
            ln_ = math.sqrt(sum(x * x for x in n)) or 1.0
            ahead = tuple(c[i] + n[i] / ln_ * 0.01 for i in range(3))
            if cam.depth(ahead) >= cam.depth(c):
                return
            def fn(dr, pts=pts, col=col, extra=extra):
                dr.polygon([cam.px(q) for q in pts], fill=col, outline=outline or darker(col, 0.6))
                if extra:
                    extra(dr)
            prims.append((cam.depth(c), fn))

        hw = w / 2
        # walls: front (door, window), back, the two sides (a patch of bare wattle on the right)
        def front_bits(dr):
            dx, dw, dh = sv("doorX", 0.068), sv("doorW", 0.085), sv("doorH", 0.145)
            dr.polygon([cam.px(q) for q in [pt(dx - dw / 2, foot, 0.002), pt(dx + dw / 2, foot, 0.002), pt(dx + dw / 2, foot + dh, 0.002), pt(dx - dw / 2, foot + dh, 0.002)]], fill=darker(PAL["Hide"], 0.8), outline=darker(PAL["Hide"], 0.5))
            dr.line([cam.px(pt(dx - dw / 2, foot + dh * 0.92, 0.003)), cam.px(pt(dx + dw / 2, foot + dh * 0.92, 0.003))], fill=PAL["Bark"], width=W(0.006))
            wx, wy, ww, wh_ = sv("winX", -0.085), sv("winY", 0.128), sv("winW", 0.0425), sv("winH", 0.038)
            dr.polygon([cam.px(q) for q in [pt(wx - ww / 2, wy - wh_ / 2, 0.002), pt(wx + ww / 2, wy - wh_ / 2, 0.002), pt(wx + ww / 2, wy + wh_ / 2, 0.002), pt(wx - ww / 2, wy + wh_ / 2, 0.002)]], fill=(48, 40, 36))
        def right_bits(dr):
            for r_ in range(4):
                hh = 0.081 + r_ * 0.0145
                dr.line([cam.px(pt(hw + 0.002, hh, -dep / 2 - 0.08)), cam.px(pt(hw + 0.002, hh, -dep / 2 + 0.005))], fill=mix(PAL["Thatch"], PAL["Bark"], 0.55), width=W(0.005))
        for (q, col, ex) in (
            ([pt(-hw, 0, 0), pt(hw, 0, 0), pt(hw, eave, 0), pt(-hw, eave, 0)], DAUB, front_bits),
            ([pt(-hw, 0, -dep), pt(hw, 0, -dep), pt(hw, eave, -dep), pt(-hw, eave, -dep)], DAUB, None),
            ([pt(hw, 0, 0), pt(hw, 0, -dep), pt(hw, eave, -dep), pt(hw, eave, 0)], darker(DAUB, 0.9), right_bits),
            ([pt(-hw, 0, 0), pt(-hw, 0, -dep), pt(-hw, eave, -dep), pt(-hw, eave, 0)], darker(DAUB, 0.9), None)):
            face(q, col, ex)
        # the footing (timber), front and sides, and the corner posts
        for (q, col) in (([pt(-hw - 0.008, 0, 0.008), pt(hw + 0.008, 0, 0.008), pt(hw + 0.008, foot, 0.008), pt(-hw - 0.008, foot, 0.008)], PAL["Bark"]),
                         ([pt(hw + 0.008, 0, 0.008), pt(hw + 0.008, 0, -dep - 0.008), pt(hw + 0.008, foot, -dep - 0.008), pt(hw + 0.008, foot, 0.008)], darker(PAL["Bark"], 0.9)),
                         ([pt(-hw - 0.008, 0, 0.008), pt(-hw - 0.008, 0, -dep - 0.008), pt(-hw - 0.008, foot, -dep - 0.008), pt(-hw - 0.008, foot, 0.008)], darker(PAL["Bark"], 0.9))):
            face(q, col)
        # the hipped thatch: front and back trapezoids to the ridge, the two side triangles (each with its smoke hole)
        ey = dep / 2 + oh
        e1, e2 = pt(-hw - oh, reH, -dep / 2 + ey), pt(hw + oh, reH, -dep / 2 + ey)
        e3, e4 = pt(hw + oh, reH, -dep / 2 - ey), pt(-hw - oh, reH, -dep / 2 - ey)
        r1, r2 = pt(-rhalf, rtop, -dep / 2), pt(rhalf, rtop, -dep / 2)
        thatch = mix(PAL["Thatch"], PAL["Bark"], 0.25)
        def hole(r, a, b2):
            def fn(dr):
                p_ = tuple(r[i] + (a[i] - r[i]) * 0.22 for i in range(3)); q_ = tuple(r[i] + (b2[i] - r[i]) * 0.22 for i in range(3))
                dr.polygon([cam.px(r), cam.px(p_), cam.px(q_)], fill=(40, 32, 28))
            return fn
        face([e1, e2, r2, r1], thatch)
        face([e3, e4, r1, r2], darker(thatch, 0.92))
        face([e2, e3, r2], darker(thatch, 0.85), hole(r2, e2, e3))
        face([e4, e1, r1], darker(thatch, 0.85), hole(r1, e4, e1))
        return
    if kind == "smoke":  # B86 e.1: smoke from the smoke hole; state "thick" 1: the fire just fed (x 1.5, darker)
        thick = sv("thick", 0.0)
        tt = f / 30.0
        def draw(dr):
            n = 7 if thick > 0.5 else 4
            for i in range(n):
                u = ((tt * 0.35 + i / n) % 1.0)
                c = (p[0] + 0.03 * math.sin(u * 5 + i), p[1] + u * (0.2 if thick > 0.5 else 0.12), p[2])
                x, y = cam.px(c); r_ = (0.014 + u * (0.035 if thick > 0.5 else 0.018)) * s
                g = int(140 - 40 * thick + 70 * u)
                dr.ellipse([x - r_, y - r_, x + r_, y + r_], fill=(g, g, g))
        prims.append((-1e8, draw))
        return
    if kind == "patch":  # B86 f (owner 2026-12-04): the kitchen garden the hurdle closes: dark soil, rows of small greens
        w, dep = o.get("size", [0.22, 0.24])
        rows = int(sv("rows", 4))
        pt = lambda x, oo: _b86_pt(base, fwd, right, x, 0.0, oo)
        soil = (92, 70, 52)
        def ground(dr):
            dr.polygon([cam.px(q) for q in [pt(-w / 2, dep / 2), pt(w / 2, dep / 2), pt(w / 2, -dep / 2), pt(-w / 2, -dep / 2)]], fill=soil, outline=darker(soil, 0.7))
            for r_ in range(rows):
                xx = -w / 2 + (r_ + 0.5) * w / rows
                dr.line([cam.px(pt(xx, dep / 2 - 0.02)), cam.px(pt(xx, -dep / 2 + 0.02))], fill=darker(soil, 0.8), width=W(0.012))
        prims.append((None, ground))
        for r_ in range(rows):
            xx = -w / 2 + (r_ + 0.5) * w / rows
            n = max(3, int((dep - 0.04) / 0.045))
            for j in range(n):
                oo = -dep / 2 + 0.03 + j * (dep - 0.06) / max(1, n - 1)
                c = _b86_pt(base, fwd, right, xx, 0.0, oo)
                big = 0.016 if r_ % 2 == 0 else 0.012  # cabbages and beans
                col = (96, 150, 70) if r_ % 2 == 0 else (70, 128, 60)
                def plant(dr, c=c, big=big, col=col):
                    x, y = cam.px(c); r_ = big * s
                    dr.ellipse([x - r_, y - r_ * 1.2, x + r_, y + r_ * 0.3], fill=col, outline=darker(col, 0.65))
                    dr.ellipse([x - r_ * 0.45, y - r_ * 0.95, x + r_ * 0.35, y - r_ * 0.3], fill=mix(col, (230, 240, 200), 0.3))
                prims.append((cam.depth(c), plant))
        return
    if kind == "gallery":
        w, dep = o.get("size", [0.49, 0.085])
        g0, up = p[1], sv("railUp", 0.06)
        door = sv("doorX", 0.07)
        pt = lambda x, h, oo: _b86_pt(base, fwd, right, x, h, oo)
        def floor(dr):
            for x in (-w / 2 + 0.01, w / 2 - 0.01):  # its posts at the two ends
                dr.line([cam.px(pt(x, 0, dep)), cam.px(pt(x, g0, dep))], fill=PAL["Bark"], width=W(0.014))
            dr.polygon([cam.px(q) for q in [pt(-w / 2, g0, 0), pt(w / 2, g0, 0), pt(w / 2, g0, dep), pt(-w / 2, g0, dep)]], fill=PAL["WoodLight"], outline=darker(PAL["WoodLight"], 0.6))
            dr.polygon([cam.px(q) for q in [pt(-w / 2, g0 - 0.014, dep), pt(w / 2, g0 - 0.014, dep), pt(w / 2, g0, dep), pt(-w / 2, g0, dep)]], fill=PAL["Bark"])
        prims.append((1e9 - 1, floor))
        n = 12
        for k in range(n):
            x0, x1 = -w / 2 + k * w / n, -w / 2 + (k + 1) * w / n
            a, b = pt(x0, g0 + up, dep), pt(x1, g0 + up, dep)
            def rail(dr, a=a, b=b, x0=x0):
                dr.line([cam.px(pt(x0, g0, dep)), cam.px(pt(x0, g0 + up, dep))], fill=PAL["Plaster"], width=W(0.005))
                dr.line([cam.px(a), cam.px(b)], fill=PAL["Plaster"], width=W(0.011))
            prims.append((cam.depth(((a[0] + b[0]) / 2, g0 + up, (a[2] + b[2]) / 2)) - 0.02, rail))
        return
    if kind == "roof":  # b: the porch's lean-to, an outline over everything (heads under it are the AnimLab check)
        w, edge = o.get("size", [0.24, 0.11])
        eh, wh = sv("edgeH", 0.19), p[1]
        pt = lambda x, h, oo: _b86_pt(base, fwd, right, x, h, oo)
        q = [pt(-w / 2 - 0.03, eh, edge), pt(w / 2 + 0.03, eh, edge), pt(w / 2 + 0.03, wh, 0), pt(-w / 2 - 0.03, wh, 0)]
        def draw(dr):
            pts = [cam.px(x) for x in q]
            dr.line(pts + [pts[0]], fill=(120, 84, 60), width=W(0.006))
            for k in range(1, 5):
                u = k / 5.0
                a = pt(-w / 2 - 0.03 + (w + 0.06) * u, eh, edge); b = pt(-w / 2 - 0.03 + (w + 0.06) * u, wh, 0)
                dr.line([cam.px(a), cam.px(b)], fill=(150, 110, 80), width=W(0.002))
        prims.append((-1e9, draw))
        return
    if kind == "bench":
        ln = (o.get("size") or [rad * 2])[0]
        top, n = p[1] + 0.006 * jolt, 6
        for k in range(n):
            x0, x1 = -ln / 2 + k * ln / n, -ln / 2 + (k + 1) * ln / n
            q = [_b86_pt(base, fwd, right, x0, top, -0.02), _b86_pt(base, fwd, right, x1, top, -0.02), _b86_pt(base, fwd, right, x1, top, 0.02), _b86_pt(base, fwd, right, x0, top, 0.02)]
            fr = [_b86_pt(base, fwd, right, x0, top, 0.02), _b86_pt(base, fwd, right, x1, top, 0.02), _b86_pt(base, fwd, right, x1, top - 0.012, 0.02), _b86_pt(base, fwd, right, x0, top - 0.012, 0.02)]
            legs = [x for x in (-ln * 0.38, ln * 0.38) if x0 <= x < x1]
            def draw(dr, q=q, fr=fr, legs=legs):
                for x in legs:
                    dr.line([cam.px(_b86_pt(base, fwd, right, x, 0, 0.0)), cam.px(_b86_pt(base, fwd, right, x, top, 0.0))], fill=PAL["Bark"], width=W(0.014))
                dr.polygon([cam.px(x) for x in q], fill=PAL["WoodLight"], outline=darker(PAL["WoodLight"], 0.6))
                dr.polygon([cam.px(x) for x in fr], fill=darker(PAL["WoodLight"], 0.8))
            prims.append((cam.depth(_b86_pt(base, fwd, right, (x0 + x1) / 2, top * 0.5, 0.0)), draw))
        return
    if kind in ("barrel", "log", "mug", "spigot"):
        tilt = sv("tilt", 0.0)
        if kind == "barrel":
            r, h, col, band = rad, 0.06, PAL["WoodLight"], PAL["Iron"]
        elif kind == "log":
            r, h, col, band, tilt = 0.012, 0.07, PAL["Bark"], None, 90.0
        elif kind == "mug":
            r, h, col, band = 0.01, 0.022, (172, 160, 150), None
        else:
            r, h, col, band = 0.006, 0.014, PAL["Iron"], None
        lying = tilt > 45.0
        c = (p[0], p[1] + (r if lying else 0.0) + 0.004 * jolt, p[2])
        if kind in ("mug", "spigot") and ch["act"][f] == "held":
            c = (p[0], p[1] - h / 2, p[2])
        def shadow(dr, c=c):
            x, y = cam.px((c[0], 0, c[2]))
            rx = (h / 2 if lying else r) * s
            dr.ellipse([x - rx, y - rx * 0.45, x + rx, y + rx * 0.45], fill=darker(PAL["GrassA"], 0.82))
        if c[1] < 0.03 or kind == "barrel":
            prims.append((None, shadow))
        if lying:
            ax = (math.cos(math.radians(yaw)) if kind != "log" else fwd[0], 0.0, -math.sin(math.radians(yaw)) if kind != "log" else fwd[1])
            a = (c[0] - ax[0] * h / 2, c[1], c[2] - ax[2] * h / 2); b = (c[0] + ax[0] * h / 2, c[1], c[2] + ax[2] * h / 2)
            stave = None
            if kind == "barrel":  # B86 d (owner 2026-12-07): a dark stave turns over the top as it rolls (state "roll": u rolled along the facing)
                ang = sv("roll", 0.0) / r
                fc = (-math.sin(math.radians(yaw)), -math.cos(math.radians(yaw)))
                off = (fc[0] * r * math.sin(ang), r * math.cos(ang), fc[1] * r * math.sin(ang))
                if math.cos(ang) > -0.3:
                    stave = ((a[0] + off[0] + ax[0] * h * 0.08, a[1] + off[1], a[2] + off[2] + ax[2] * h * 0.08),
                             (b[0] + off[0] - ax[0] * h * 0.08, b[1] + off[1], b[2] + off[2] - ax[2] * h * 0.08))
            def draw(dr, a=a, b=b, stave=stave):
                dr.line([cam.px(a), cam.px(b)], fill=darker(col, 0.6), width=W(2 * r) + 2)
                dr.line([cam.px(a), cam.px(b)], fill=col, width=W(2 * r))
                if stave:
                    dr.line([cam.px(stave[0]), cam.px(stave[1])], fill=darker(col, 0.45), width=max(2, W(0.006)))
                for e in (a, b):
                    x, y = cam.px(e); rr = r * s
                    dr.ellipse([x - rr * 0.6, y - rr, x + rr * 0.6, y + rr], fill=darker(col, 0.85), outline=darker(col, 0.6))
            prims.append((cam.depth(c), draw))
        else:
            def draw(dr, c=c):
                x0, y0 = cam.px(c); x1, y1 = cam.px((c[0], c[1] + h, c[2]))
                rr = r * s; ry = rr * max(0.25, math.sin(math.radians(cam.pitch)))
                dr.rectangle([x0 - rr, y1, x0 + rr, y0], fill=col)
                dr.ellipse([x0 - rr, y0 - ry, x0 + rr, y0 + ry], fill=col, outline=darker(col, 0.6))
                dr.line([(x0 - rr, y1), (x0 - rr, y0)], fill=darker(col, 0.6)); dr.line([(x0 + rr, y1), (x0 + rr, y0)], fill=darker(col, 0.6))
                if band:
                    for k in (0.2, 0.78):
                        bx, by = cam.px((c[0], c[1] + h * k, c[2]))
                        dr.arc([bx - rr, by - ry, bx + rr, by + ry], 0, 180, fill=band, width=W(0.004))
                dr.ellipse([x1 - rr, y1 - ry, x1 + rr, y1 + ry], fill=darker(col, 0.85) if kind != "mug" else (120, 80, 40), outline=darker(col, 0.6))
            prims.append((cam.depth((c[0], c[1] + h / 2, c[2])), draw))
        return
    if kind == "post":
        top = p[1]
        a, b = (p[0], 0, p[2]), (p[0] + 0.004 * jolt, top, p[2])
        def draw(dr):
            dr.line([cam.px(a), cam.px(b)], fill=PAL["Bark"], width=W(2 * max(rad, 0.006)))
        prims.append((cam.depth((p[0], top / 2, p[2])), draw))
        return
    if kind == "rail":  # f: the hurdle: stakes every 0.07 u and three woven bands
        ln = (o.get("size") or [rad * 2])[0]
        top = p[1]
        n = max(4, int(ln / 0.035))
        wob = 0.01 * jolt
        for k in range(n):
            x0, x1 = -ln / 2 + k * ln / n, -ln / 2 + (k + 1) * ln / n
            def draw(dr, x0=x0, x1=x1):
                for i in range(int(math.ceil(x0 / 0.07)), int(math.floor(x1 / 0.07)) + 1):
                    x = i * 0.07
                    if x0 <= x < x1:
                        dr.line([cam.px(_b86_pt(base, fwd, right, x, 0, 0)), cam.px(_b86_pt(base, fwd, right, x, top + 0.02, wob))], fill=PAL["Bark"], width=W(0.008))
                for j, hh in enumerate((0.02, 0.043, 0.066)):
                    col = PAL["Thatch"] if j % 2 else mix(PAL["Thatch"], PAL["Bark"], 0.4)
                    dr.line([cam.px(_b86_pt(base, fwd, right, x0, hh * top / 0.07, wob * hh / top)), cam.px(_b86_pt(base, fwd, right, x1, hh * top / 0.07, wob * hh / top))], fill=col, width=W(0.014))
            prims.append((cam.depth(_b86_pt(base, fwd, right, (x0 + x1) / 2, top * 0.5, 0)), draw))
        return
    if kind == "pile":  # e: two rows of logs along the facing
        ln, wd = o.get("size", [0.1, 0.09])
        top = p[1]
        rr = top / 4.0
        def pshadow(dr):  # a contact shadow: it sits on the ground
            q = [_b86_pt(base, fwd, right, x, 0, oo) for x, oo in ((-wd / 2 - 0.01, ln / 2 + 0.01), (wd / 2 + 0.01, ln / 2 + 0.01), (wd / 2 + 0.01, -ln / 2 - 0.01), (-wd / 2 - 0.01, -ln / 2 - 0.01))]
            dr.polygon([cam.px(x) for x in q], fill=darker(PAL["GrassA"], 0.72))
        prims.append((None, pshadow))
        nlog = int(sv("logs", 3))  # a home lot's pile may be two logs wide (#919)
        rows = [(0, nlog), (1, nlog - 1)]
        for row, cnt in rows:
            for i in range(cnt):
                x = (i - (cnt - 1) / 2.0) * (rr * 2.05)
                h = rr + row * rr * 1.8
                a = _b86_pt(base, fwd, right, x, h, -ln / 2); b = _b86_pt(base, fwd, right, x, h, ln / 2)
                def draw(dr, a=a, b=b):
                    dr.line([cam.px(a), cam.px(b)], fill=darker(PAL["Bark"], 0.6), width=W(2 * rr) + 2)
                    dr.line([cam.px(a), cam.px(b)], fill=PAL["Bark"], width=W(2 * rr))
                    x_, y_ = cam.px(b); r_ = rr * s
                    dr.ellipse([x_ - r_ * 0.7, y_ - r_, x_ + r_ * 0.7, y_ + r_], fill=PAL["WoodLight"], outline=darker(PAL["Bark"], 0.6))
                prims.append((cam.depth(((a[0] + b[0]) / 2, h, (a[2] + b[2]) / 2)) + 0.01 * (1 - row), draw))
        return
    if kind == "alestake":  # c: the ale stake's pole from the wall out to the bush
        tip = (sv("tx"), sv("ty"), sv("tz"))
        a = (p[0], p[1], p[2])
        def draw(dr):
            dr.line([cam.px(a), cam.px(tip)], fill=PAL["Bark"], width=W(0.012))
        prims.append((cam.depth(a), draw))
        return
    if kind == "bushball":
        br = sv("brown", 0.0)
        col = mix(PAL["LeafB"], BROWN_BUSH, max(0.0, min(1.0, br)))
        c = (p[0], p[1] + 0.006 * jolt, p[2])
        def draw(dr):
            x, y = cam.px(c); r_ = rad * s
            dr.ellipse([x - r_, y - r_ * 0.9, x + r_, y + r_ * 0.9], fill=col, outline=darker(col, 0.6))
            dr.ellipse([x - r_ * 0.3, y - r_ * 0.7, x + r_ * 0.5, y + r_ * 0.1], fill=mix(col, (255, 255, 255), 0.15))
        prims.append((cam.depth(c) - 0.01, draw))
        return
    if kind in ("cloth", "panel", "table"):
        col = {"cloth": PAL["Tunics"][1], "panel": PAL["Thatch"], "table": PAL["WoodLight"]}[kind]
        if kind == "panel" and sv("brown", 0) > 0.5:
            col = mix(PAL["Thatch"], PAL["Bark"], 0.5)
        hw, hh = {"cloth": (0.018, 0.02), "panel": (0.045, 0.04), "table": (0.1, 0.012)}[kind]
        c = (p[0], p[1], p[2])
        def draw(dr):
            x, y = cam.px(c)
            dr.rectangle([x - hw * s, y - hh * s, x + hw * s, y + hh * s], fill=col, outline=darker(col, 0.6))
        prims.append((cam.depth(c), draw))
        return
    if kind == "puff":
        fxk = int(st.get("fx", 0))
        col = (120, 170, 220) if fxk == 4 else (205, 190, 160) if fxk == 3 else PAL["Bark"] if fxk == 9 else BROWN_BUSH if fxk in (6, 11) else (196, 150, 70) if fxk == 7 else (200, 200, 200)  # B87: 7 the bell's bronze note
        t0 = None
        def draw(dr):
            x, y = cam.px(p)
            for i in range(4):
                a = i * 1.7
                rr_ = max(2, 0.008 * s)
                xx, yy = x + math.cos(a) * 0.02 * s, y + math.sin(a) * 0.012 * s - i * 0.004 * s
                dr.ellipse([xx - rr_, yy - rr_, xx + rr_, yy + rr_], fill=col)
        prims.append((cam.depth(p) - 0.02, draw))
        return


Scene.b86_prims = _b86_prims


# ----------------------------------------------------------------------------------------------- B87 / B90: the market's parts, the shop counter
TRADE_KINDS = {"spot", "stall", "canvasstall", "hall", "store", "rack", "shop", "board", "stick", "rope", "bell", "fishh", "coin", "goods", "loaf", "bar", "apple", "townchurch",
               # #878 (B91): stand-in boxes and rods for the smokehouse / tannery spots, and the things people move there
               "box", "rod", "fishflat", "fishopen", "strip", "basketg", "hide", "pole", "sackg", "dogx", "mat"}
# #878: the stand-in boxes' colours by index (state "col")
B91_COLS = [PAL["Plaster"], PAL["Rock"], PAL.get("Timber", (120, 86, 60)), (40, 32, 28), PAL["WoodLight"], PAL["Thatch"], (122, 96, 70),
            (226, 224, 214), (120, 66, 40), (110, 40, 80), (150, 70, 50)]
TIMBER, SLATE, LOG, SHINGLE = PAL.get("Timber", (120, 86, 60)), PAL.get("Slate", (96, 104, 116)), (140, 104, 72), (150, 112, 80)
DARK = (40, 32, 28)


def _soup_prims(o, f, cam, prims):
    ch = o["ch"]
    s = cam.scale
    def v(k, d=0.0):
        c = ch.get(k)
        return c[f] if isinstance(c, list) and f < len(c) and isinstance(c[f], (int, float)) else d
    W = lambda d: max(1, int(d * s))
    BARK, WOOD, SOOT, LIP = (104, 72, 48), (176, 132, 84), (52, 40, 34), (122, 92, 66)
    fx, fz = v("fx"), v("fz")
    warm = v("level") > 0.02
    def line(a, b, col, wd, bias=0.0):
        n = 4  # cut up, so a pole that goes behind the pot at one end and before it at the other sorts right
        for i in range(n):
            q0 = tuple(a[k] + (b[k] - a[k]) * i / n for k in range(3)); q1 = tuple(a[k] + (b[k] - a[k]) * (i + 1) / n for k in range(3))
            c = tuple((q0[k] + q1[k]) / 2 for k in range(3))
            prims.append((cam.depth(c) + bias, lambda dr, q0=q0, q1=q1: dr.line([cam.px(q0), cam.px(q1)], fill=col, width=W(wd))))
    def blob(c, r, col, bias=0.0, outline=None):
        def draw(dr):
            x, y = cam.px(c); rr = max(1.2, r * s)
            dr.ellipse([x - rr, y - rr, x + rr, y + rr], fill=col, outline=outline)
        prims.append((cam.depth(c) + bias, draw))
    # the fire: its stones, then the flames
    for i in range(9):
        a = i / 9 * math.tau
        blob((fx + math.cos(a) * 0.14, 0.012, fz + math.sin(a) * 0.14), 0.028, PAL["Rock"], 0.0, darker(PAL["Rock"], 0.6))
    def flames(dr):
        x, y = cam.px((fx, 0.0, fz))
        for k, (w, h, col) in enumerate(((0.075, 0.13, PAL["Fire"]), (0.045, 0.085, PAL["FireCore"]))):
            hh = h * (0.9 + 0.12 * math.sin(f * 0.7 + k))
            dr.polygon([(x - w * s, y), (x + w * s, y), cam.px((fx, hh, fz))], fill=col)
    prims.append((cam.depth((fx, 0.03, fz)), flames))
    if 0 <= v("spark", -1) < 0.7:
        g = v("spark")
        for i in range(6):
            a = i * 1.9
            blob((fx + math.cos(a) * 0.06 * (1 + g * 2), 0.06 + g * (0.3 + 0.05 * i), fz + math.sin(a) * 0.06 * (1 + g * 2)), 0.01 * (1 - g), (255, 205, 70), -0.1)
    # the three poles
    if v("held") > 0.5:
        for i in range(3):
            line((v("qx") - 0.12 + 0.01 * i, v("qy") + 0.05 + 0.008 * i, v("qz") + 0.10), (v("qx") + 0.1 + 0.01 * i, v("qy") - 0.01 + 0.008 * i, v("qz") - 0.10), BARK, 0.012, -0.03)
    elif v("open") > 0.001:
        op = v("open")
        for i in range(3):
            gx, gz = fx + (v("g%dx" % i) - fx) * (0.2 + 0.8 * op), fz + (v("g%dz" % i) - fz) * (0.2 + 0.8 * op)
            tx, tz = fx - (gx - fx) * 0.12, fz - (gz - fz) * 0.12
            line((gx, 0.0, gz), (tx, 0.40, tz), BARK, 0.014)
    # the cook's block of wood
    if v("block") > 0.5:
        def block(dr):
            x0, y0 = cam.px((v("bx"), 0.0, v("bz"))); x1, y1 = cam.px((v("bx"), 0.08, v("bz")))
            rx = 0.065 * s; ry = rx * math.sin(math.radians(cam.pitch)) + 1
            dr.rectangle([x0 - rx, y1, x0 + rx, y0], fill=BARK); dr.ellipse([x0 - rx, y0 - ry, x0 + rx, y0 + ry], fill=BARK)
            dr.ellipse([x1 - rx, y1 - ry, x1 + rx, y1 + ry], fill=WOOD, outline=darker(WOOD, 0.6))
        prims.append((cam.depth((v("bx"), 0.0, v("bz"))) + 0.06, block))
    # the pot
    px, py, pz = v("px"), v("py"), v("pz")
    turn = math.radians(v("turn"))
    R, H = 0.066, 0.078
    ct, sn = math.cos(turn), math.sin(turn)
    def at(x, y, z):  # pot space (foot at 0), turned about its middle, across the camera; upside down it stands on its rim
        yy = y - H / 2
        X, Y = x * ct - yy * sn, x * sn + yy * ct
        r, d = cam.r, cam.f
        gx, gz = r[0], r[2]; n = math.hypot(gx, gz) or 1; gx, gz = gx / n, gz / n
        return (px + gx * X - gz * z, py + H / 2 + Y, pz + gz * X + gx * z)
    prof = [(0.0, 0.62), (0.012, 0.8), (0.036, 0.98), (0.06, 1.0), (H, 0.96)]
    def pot(dr):
        pts = []
        for y, k in prof:
            for i in range(14):
                a = i / 14 * math.tau
                pts.append(cam.px(at(math.cos(a) * R * k, y, math.sin(a) * R * k)))
        dr.polygon(_hull(pts), fill=SOOT, outline=(24, 18, 16))
        rim = [cam.px(at(math.cos(i / 18 * math.tau) * R, H, math.sin(i / 18 * math.tau) * R)) for i in range(18)]
        base = [cam.px(at(math.cos(i / 18 * math.tau) * R * 0.62, 0.0, math.sin(i / 18 * math.tau) * R * 0.62)) for i in range(18)]
        up = ct * cam.u[1] >= 0  # its mouth is up (the camera looks down)
        if up and ct > -0.2:
            dr.polygon(rim, fill=(30, 24, 22), outline=LIP)
            lv = v("level")
            if lv > 0.02:
                y = H * (0.25 + 0.68 * lv)
                col = (128, 176, 200) if v("water") > 0.5 else (204, 133, 51)
                ins = [cam.px(at(math.cos(i / 18 * math.tau) * R * 0.88, y, math.sin(i / 18 * math.tau) * R * 0.88)) for i in range(18)]
                dr.polygon(ins, fill=col)
                if lv < 0.97:  # the near wall hides the front of a low soup
                    pass
            for a, b in zip(rim, rim[1:] + rim[:1]):
                dr.line([a, b], fill=LIP, width=W(0.007))
        elif ct < -0.2:
            dr.polygon(base, fill=(74, 58, 48), outline=(30, 22, 20))
    prims.append((cam.depth((px, py + 0.04, pz)), pot))
    if ct > 0.3 and (v("hang") > 0.5 or v("pole") > 0.5):  # the bail
        top = (px, py + H + 0.045, pz)
        for sx in (-1, 1):
            line(at(sx * R, H, 0), top, (70, 60, 56), 0.006, -0.02)
        if v("hang") > 0.5:
            line(top, (fx, 0.36, fz), WOOD, 0.006, -0.01)
    if v("pole") > 0.5:
        a, b = (v("ax"), v("ay"), v("az")), (v("cx"), v("cy"), v("cz"))
        e = tuple((b[k] - a[k]) * 0.1 for k in range(3))
        line(tuple(a[k] - e[k] for k in range(3)), tuple(b[k] + e[k] for k in range(3)), WOOD, 0.014, -0.03)
    if v("bowls") > 0.5:
        for i in range(4):
            blob((v("ox"), 0.012 + i * 0.011, v("oz")), 0.026, (198, 111, 78), -0.001 * i, darker((198, 111, 78), 0.6))
    if v("ladle") > 0.5:
        a, b = (v("sx"), v("sy"), v("sz")), (v("lx"), v("ly"), v("lz"))
        d = [b[k] - a[k] for k in range(3)]; n = math.sqrt(sum(q * q for q in d)) or 1
        line(a, tuple(b[k] + d[k] / n * 0.03 for k in range(3)), (196, 150, 96), 0.010, -0.06)
        blob(a, 0.014, (150, 108, 66), -0.05, (70, 48, 30))
    for i in range(int(v("thrown"))):
        w = v("t%dw" % i) > 0.5
        blob((v("t%dx" % i), v("t%dy" % i), v("t%dz" % i)), 0.012 if w else 0.02, (120, 178, 210) if w else (220, 130, 50), -0.1, (60, 110, 140) if w else (120, 60, 20))
    g = v("splash", -1)
    if 0 <= g < 0.45:
        for i in range(5):
            a = i * 1.26 + 0.4
            blob((v("wx") + math.cos(a) * (0.02 + g * 0.16), v("wy") + g * 0.35 - g * g * 1.1, v("wz") + math.sin(a) * (0.02 + g * 0.16)), 0.008, (150, 200, 224), -0.1)
    g = v("steam", -1)
    if 0 <= g < 1.5:
        for i in range(4):
            k = min(1.0, g / 1.4)
            c = (px + 0.025 * math.sin(i * 2.1 + g * 2), 0.2 + k * (0.14 + 0.03 * i), pz + 0.02 * math.cos(i * 1.7))
            blob(c, 0.026 * (0.5 + k) * (1 - max(0, k - 0.6)), (238, 240, 242), -0.12, (208, 212, 216))
    elif warm and v("hang") > 0.5:
        k = (f % 60) / 60
        blob((px + 0.01 * math.sin(f * 0.1), 0.19 + 0.1 * k, pz), 0.012 * (1 - k * 0.5), (238, 240, 242), -0.12)
    g = v("dust", -1)
    if 0 <= g < 0.5:
        for i in range(5):
            a = i * 1.26
            blob((v("dx") + math.cos(a) * (0.06 + g * 0.12), 0.01 + g * 0.05, v("dz") + math.sin(a) * (0.06 + g * 0.12)), 0.022 * (1 - g), (206, 190, 160), -0.02)


def _hull(pts):
    pts = sorted(set(pts))
    if len(pts) < 3:
        return pts
    def half(ps):
        out = []
        for q in ps:
            while len(out) > 1 and (out[-1][0] - out[-2][0]) * (q[1] - out[-2][1]) - (out[-1][1] - out[-2][1]) * (q[0] - out[-2][0]) <= 0:
                out.pop()
            out.append(q)
        return out[:-1]
    return half(pts) + half(pts[::-1])


def _trade_prims(self, o, f, cam, prims, kind, p, rad):
    ch = o["ch"]
    s = cam.scale
    st = dict(o.get("state") or {})
    def sv(name, default=0.0):
        v = ch.get(name)
        if isinstance(v, list) and f < len(v) and isinstance(v[f], (int, float)):
            return v[f]
        return st.get(name, default)
    yaw = ch["yaw"][f] if "yaw" in ch else o.get("yaw", 0.0)
    fwd, right = _b86_axes(yaw)
    base = (p[0], p[2])
    jolt = _jolt(ch, f)
    W = lambda d: max(1, int(d * s))
    pt = lambda x, h, oo=0.0: _b86_pt(base, fwd, right, x, h, oo)
    act = ch["act"][f] if "act" in ch else ""
    if kind == "spot":  # a hit's target on a piece (a counter's top): not drawn
        return

    def quad(pts, fill, dep_bias=0.0, outline=None):
        c = tuple(sum(q[i] for q in pts) / len(pts) for i in range(3))
        def fn(dr, pts=pts):
            dr.polygon([cam.px(q) for q in pts], fill=fill, outline=outline or darker(fill, 0.6))
        prims.append((cam.depth(c) + dep_bias, fn))

    def line(a, b, col, wd, dep_bias=0.0):
        c = ((a[0] + b[0]) / 2, (a[1] + b[1]) / 2, (a[2] + b[2]) / 2)
        def fn(dr, a=a, b=b):
            dr.line([cam.px(a), cam.px(b)], fill=col, width=W(wd))
        prims.append((cam.depth(c) + dep_bias, fn))

    def end_x(x0, x1):
        # the end face the camera sees (the one whose outward step comes nearer)
        return x1 if cam.depth(pt(x1 + 0.01, 0, 0)) < cam.depth(pt(x1, 0, 0)) else x0

    def box(x0, x1, o0, o1, h0, h1, col, bias=0.0):
        # the faces seen from the camera: the top, the front (street side, +o) and the near end
        xe = end_x(x0, x1)
        quad([pt(x0, h1, o0), pt(x1, h1, o0), pt(x1, h1, o1), pt(x0, h1, o1)], col, bias)
        quad([pt(x0, h0, o1), pt(x1, h0, o1), pt(x1, h1, o1), pt(x0, h1, o1)], darker(col, 0.88), bias)
        quad([pt(xe, h0, o0), pt(xe, h0, o1), pt(xe, h1, o1), pt(xe, h1, o0)], darker(col, 0.78), bias)

    if kind == "box":  # #878: a stand-in block (yaw 180: x along the lot's right, o toward the camera), "w" wide, "d" deep, from "h0" up to "h"
        w, d, h0, h = sv("w", 0.1), sv("d", 0.1), sv("h0", 0.0), sv("h", 0.1)
        col = B91_COLS[int(sv("col", 0)) % len(B91_COLS)]
        box(-w / 2, w / 2, -d / 2, d / 2, h0, h, col, sv("bias", 0.0))
        return
    if kind == "rod":  # #878: a pole or beam from p to (tx, ty, tz), "wd" thick
        q = (sv("tx", p[0]), sv("ty", p[1]), sv("tz", p[2]))
        line(p, q, B91_COLS[int(sv("col", 2)) % len(B91_COLS)], sv("wd", 0.01), -0.004)
        return
    if kind in ("fishflat", "fishopen", "strip", "basketg", "hide", "sackg", "dogx", "mat", "pole"):
        held = act == "held"
        if kind == "fishflat":  # a whole fish lying (or in a hand): a grey-blue lozenge
            c = p
            def draw(dr, c=c):
                x, y = cam.px(c); r_ = max(2, 0.016 * s)
                dr.ellipse([x - r_, y - r_ * 0.45, x + r_, y + r_ * 0.45], fill=(110, 140, 158), outline=(60, 74, 84))
            prims.append((cam.depth(c) - 0.008, draw)); return
        if kind == "fishopen":  # split open: two pale halves side by side
            c = p
            def draw(dr, c=c):
                x, y = cam.px(c); r_ = max(2, 0.011 * s)
                for dx in (-0.8, 0.8):
                    dr.ellipse([x + dx * r_ - r_, y - r_ * 0.5, x + dx * r_ + r_, y + r_ * 0.5], fill=(226, 180, 150), outline=(150, 100, 80))
            prims.append((cam.depth(c) - 0.008, draw)); return
        if kind == "strip":  # a meat strip hanging from p (the rod, or a hand)
            a_ = math.radians(sv("tilt", 0.0))
            top = p; bot = (top[0] + fwd[0] * math.sin(a_) * 0.055, top[1] - math.cos(a_) * 0.055, top[2] + fwd[1] * math.sin(a_) * 0.055)
            line(top, bot, (120, 52, 40), 0.013, -0.02); return
        if kind == "basketg":  # the fish basket on the ground: a wicker tub
            c = (p[0], p[1] + 0.015, p[2])
            def draw(dr, c=c):
                x, y = cam.px(c); r_ = 0.024 * s
                dr.rectangle([x - r_, y - r_ * 0.6, x + r_, y + r_ * 0.6], fill=PAL["Thatch"], outline=darker(PAL["Thatch"], 0.55))
                dr.ellipse([x - r_, y - r_ * 0.95, x + r_, y - r_ * 0.25], fill=darker(PAL["Thatch"], 0.7))
            prims.append((cam.depth(c), draw)); return
        if kind in ("hide", "sackg"):  # a hide (rolled, hung, draped, folded small) or a sack: a hide-brown / sack-tan patch
            half = sv("half", 0.028) if kind == "hide" else 0.02
            col = PAL["Hide"] if kind == "hide" else PAL["Canvas"]
            c = p
            def draw(dr, c=c, half=half, col=col):
                x, y = cam.px(c); r_ = max(2, half * s)
                dr.rectangle([x - r_, y - r_ * 0.7, x + r_, y + r_ * 0.7], fill=col, outline=darker(col, 0.55))
            prims.append((cam.depth(c) - (0.01 if held else 0.0), draw)); return
        if kind == "dogx":  # the town dog's stand-in (B56: the game's dog plays it): a brown body and head on the ground at p
            c = (p[0], p[1] + 0.03, p[2]); hd = (p[0] + fwd[0] * 0.035, p[1] + 0.045, p[2] + fwd[1] * 0.035)
            line((p[0] - fwd[0] * 0.03, c[1], p[2] - fwd[1] * 0.03), (p[0] + fwd[0] * 0.025, c[1], p[2] + fwd[1] * 0.025), (150, 100, 60), 0.03, -0.002)
            line(c, hd, (130, 86, 52), 0.022, -0.003); return
        if kind == "mat":  # the drying mat: flat on the ground (len x half), or rolled (a short thick roll: tilt 90)
            L = sv("len", 0.14); half = sv("half", 0.06)
            if sv("tilt", 0.0) > 45:
                line(pt(-L / 2, p[1] + 0.008, 0), pt(L / 2, p[1] + 0.008, 0), (150, 120, 80), 0.018, -0.002)
            else:
                quad([pt(-L / 2, p[1], -half), pt(L / 2, p[1], -half), pt(L / 2, p[1], half), pt(-L / 2, p[1], half)], (150, 120, 80), 0.02)
            return
        if kind == "pole":  # the long pole / a rack's bar: along the yaw's right, tipped "tilt" deg from upright (90 lying level)
            L = sv("len", 0.2); a_ = math.radians(sv("tilt", 90.0))
            dx, dy = math.sin(a_) * L / 2, math.cos(a_) * L / 2
            q0 = (p[0] - right[0] * dx, p[1] - dy, p[2] - right[1] * dx); q1 = (p[0] + right[0] * dx, p[1] + dy, p[2] + right[1] * dx)
            line(q0, q1, PAL.get("Timber", (120, 86, 60)), 0.009, -0.006); return
    if kind in ("stall", "canvasstall"):  # B87.0: AS2 / CS1 shutter booth, AS1 canvas booth (PiecesMarket.Booth / AS1Canvas), its middle at p
        top = 0.1 + 0.004 * jolt
        box(-0.13, 0.13, -0.06, 0.06, top - 0.015, top, PAL["WoodLight"])
        for x in (-0.118, 0.118):
            for oo in (-0.048, 0.048):
                line(pt(x, 0, oo), pt(x, top - 0.015, oo), PAL["WoodLight"], 0.012)
        post = PAL["Plaster"] if sv("red") > 0.5 else TIMBER
        for x in (-0.135, 0.135):
            line(pt(x, 0, 0.06), pt(x, 0.27, 0.06), post, 0.016)
            line(pt(x, 0, -0.1), pt(x, 0.3, -0.1), post, 0.016, 0.02)
        if kind == "stall":
            roof = SHINGLE
            quad([pt(-0.145, 0.285, 0.08), pt(0.145, 0.285, 0.08), pt(0.145, 0.315, -0.1), pt(-0.145, 0.315, -0.1)], roof, -0.03)
        else:
            cj = 0.006 * jolt
            quad([pt(-0.145, 0.24 + cj, 0.1), pt(0.145, 0.24 + cj, 0.1), pt(0.145, 0.3, -0.105), pt(-0.145, 0.3, -0.105)], PAL["Canvas"], -0.03)
            quad([pt(-0.145, 0.24 + cj, 0.1), pt(0.145, 0.24 + cj, 0.1), pt(0.145, 0.215 + cj, 0.1), pt(-0.145, 0.215 + cj, 0.1)], PAL["Tunics"][1], -0.031)
        return
    if kind == "hall":  # B87.0: AT1 (PiecesMarket.AT1House): an open ground floor on posts, the plastered upper room, the gable roof, the bell louvre
        w, d = 0.44, 0.28
        zf, zu, ridge = 0.19, 0.36, 0.56
        for oo in (-d / 2 + 0.015, d / 2 - 0.015):
            for i in range(5):
                x = -w / 2 + 0.015 + i * (w - 0.03) / 4
                line(pt(x, 0, oo), pt(x, zf, oo), TIMBER, 0.026)
        box(-w / 2, w / 2, -d / 2, d / 2 + 0.03, zf, zu, PAL["Plaster"], -0.01)
        for x in (-0.13, 0.13):
            quad([pt(x - 0.04, zf + 0.06, d / 2 + 0.031), pt(x + 0.04, zf + 0.06, d / 2 + 0.031), pt(x + 0.04, zf + 0.125, d / 2 + 0.031), pt(x - 0.04, zf + 0.125, d / 2 + 0.031)], (70, 66, 70), -0.012)
        quad([pt(-w / 2 - 0.03, zu, d / 2 + 0.06), pt(w / 2 + 0.03, zu, d / 2 + 0.06), pt(w / 2 + 0.03, ridge, 0), pt(-w / 2 - 0.03, ridge, 0)], PAL["Terracotta"] if "Terracotta" in PAL else (176, 96, 70), -0.02)
        quad([pt(-0.033, ridge, -0.033), pt(0.033, ridge, -0.033), pt(0.033, ridge + 0.08, 0.033), pt(-0.033, ridge + 0.08, 0.033)], TIMBER, -0.06)
        quad([pt(-0.033, ridge + 0.03, 0.034), pt(0.033, ridge + 0.03, 0.034), pt(0.033, ridge + 0.07, 0.034), pt(-0.033, ridge + 0.07, 0.034)], TIMBER, -0.07)
        quad([pt(-0.018, ridge + 0.035, 0.035), pt(0.018, ridge + 0.035, 0.035), pt(0.018, ridge + 0.065, 0.035), pt(-0.018, ridge + 0.065, 0.035)], DARK, -0.071)
        return
    if kind == "store":  # B87.0: CV1 (PiecesMarket.CV1Store): a low log store, the counter hatch (the lower shutter folded down, the upper propped), turf roof
        w, d, z0, wh = 0.36, 0.22, 0.02, 0.16
        box(-w / 2, w / 2, -d / 2, d / 2, 0, z0 + wh, LOG, 0.02)
        quad([pt(-0.1, 0.0875, d / 2 + 0.002), pt(0.1, 0.0875, d / 2 + 0.002), pt(0.1, 0.1625, d / 2 + 0.002), pt(-0.1, 0.1625, d / 2 + 0.002)], DARK, 0.0)
        box(-0.105, 0.105, d / 2, d / 2 + 0.06, 0.093, 0.1, PAL["WoodLight"], -0.005)
        a = math.radians(118)
        e = (d / 2 + 0.008 + 0.07 * math.sin(a), 0.165 - 0.07 * math.cos(a))
        quad([pt(-0.105, 0.165, d / 2 + 0.008), pt(0.105, 0.165, d / 2 + 0.008), pt(0.105, e[1], e[0]), pt(-0.105, e[1], e[0])], TIMBER, -0.01)
        quad([pt(-w / 2 - 0.02, z0 + wh, d / 2 + 0.05), pt(w / 2 + 0.02, z0 + wh, d / 2 + 0.05), pt(w / 2 + 0.02, z0 + wh + 0.17, 0), pt(-w / 2 - 0.02, z0 + wh + 0.17, 0)], PAL["GrassB"], 0.0)
        return
    if kind == "rack":  # B87.b: CV1's fish rack: two posts, the bar along the yaw's facing (front to back)
        hb = sv("bar", 0.175); half = sv("half", 0.08)
        for oo in (-half + 0.01, half - 0.01):
            line(pt(0, 0, oo), pt(0, hb + 0.005, oo), PAL["Bark"], 0.012)
        line(pt(0, hb, -half), pt(0, hb, half), PAL["Bark"], 0.01, -0.001)
        return
    if kind == "shop":  # B90.0: a shop's front wall with the opening (sill = the counter's top, lintel) and the door; the walls round the opening
        # are drawn a little nearer than they stand, so the keeper in the opening shows only below the lintel (the truth of a doll taller than it)
        w = sv("w", 0.38); wallH = sv("wallH", 0.3); ox, olen, sill, lintel = sv("ox"), sv("olen", 0.15), sv("sill", 0.05), sv("lintel", 0.13)
        dx, dw, dh = sv("doorX", 0.1), sv("doorW", 0.07), sv("doorH", 0.15)
        wall = PAL["Plaster"] if sv("plaster", 1) > 0.5 else PAL["RockLight"]
        quad([pt(-w / 2 - 0.02, wallH, 0.04), pt(w / 2 + 0.02, wallH, 0.04), pt(w / 2, wallH + 0.16, -0.18), pt(-w / 2, wallH + 0.16, -0.18)], SLATE, 0.03)
        xe = end_x(-w / 2, w / 2)
        quad([pt(xe, 0, 0), pt(xe, 0, -0.3), pt(xe, wallH, -0.3), pt(xe, wallH, 0)], darker(wall, 0.8), 0.04)
        quad([pt(ox - olen / 2, sill, -0.06), pt(ox + olen / 2, sill, -0.06), pt(ox + olen / 2, lintel, -0.06), pt(ox - olen / 2, lintel, -0.06)], DARK, 0.06)
        cuts = sorted([(ox - olen / 2, ox + olen / 2, sill, lintel), (dx - dw / 2, dx + dw / 2, 0.0, dh)])
        xs = [-w / 2] + [c for a in cuts for c in (a[0], a[1])] + [w / 2]
        for i in range(len(xs) - 1):
            x0, x1 = xs[i], xs[i + 1]
            if x1 - x0 < 1e-4:
                continue
            hole = next((c for c in cuts if abs(c[0] - x0) < 1e-6 and abs(c[1] - x1) < 1e-6), None)
            bands = [(0.0, wallH)] if hole is None else [(0.0, hole[2]), (hole[3], wallH)]
            for h0, h1 in bands:
                if h1 - h0 > 1e-4:
                    quad([pt(x0, h0, 0), pt(x1, h0, 0), pt(x1, h1, 0), pt(x0, h1, 0)], wall, -0.012)
            if hole is not None and hole[2] < 0.01:
                quad([pt(x0, 0, 0.001), pt(x1, 0, 0.001), pt(x1, hole[3], 0.001), pt(x0, hole[3], 0.001)], PAL["Door"], 0.05)
        for x in (ox - olen * 0.4, ox + olen * 0.4):  # the iron brackets under the counter
            line(pt(x, sill - 0.028, 0.0), pt(x, sill - 0.004, sv("depth", 0.04) * 0.95), PAL["Iron"], 0.006, -0.013)
        return
    if kind == "board":  # a hinged board at p (its hinge's middle): turned by its tilt (deg from hanging down) toward the yaw's facing
        L, hw = sv("len", 0.085), sv("half", 0.13)
        a = math.radians(sv("tilt", 0.0))
        e = (math.sin(a) * L, -math.cos(a) * L)
        corners = [pt(-hw, p[1], 0), pt(hw, p[1], 0), pt(hw, p[1] + e[1], e[0]), pt(-hw, p[1] + e[1], e[0])]
        col = PAL["WoodLight"] if sv("light", 0) > 0.5 else mix(PAL["WoodLight"], TIMBER, 0.5)
        quad(corners, col, -0.002)
        line(corners[2], corners[3], darker(col, 0.6), 0.006, -0.003)
        return
    if kind == "stick":  # a shutter's prop: set (foot at p, leaning out by its tilt) or held (in the hand, upright)
        L = sv("len", 0.18)
        a = math.radians(sv("tilt", 0.0))
        d = (fwd[0] * math.sin(a), math.cos(a), fwd[1] * math.sin(a))
        if act == "set":
            a0, b0 = p, (p[0] + d[0] * L, p[1] + d[1] * L, p[2] + d[2] * L)
        else:
            a0, b0 = (p[0] - d[0] * L * 0.35, p[1] - d[1] * L * 0.35, p[2] - d[2] * L * 0.35), (p[0] + d[0] * L * 0.65, p[1] + d[1] * L * 0.65, p[2] + d[2] * L * 0.65)
        line(a0, b0, TIMBER, 0.006, -0.004)
        return
    if kind == "rope":  # the bell rope: from where it hangs (state tx, ty, tz) down to its end at p (the hands while pulled)
        top = (sv("tx", p[0]), sv("ty", 0.36), sv("tz", p[2]))
        line(top, p, (140, 110, 70), 0.008, -0.005)
        if sv("half", 0) > 0:  # #926: the church rope's sally (red and cream bands) just above its end
            L = math.dist(top, p) or 1.0
            u = [(top[i] - p[i]) / L for i in range(3)]
            for j, col in enumerate(((190, 60, 50), (236, 224, 196), (190, 60, 50))):
                a0 = tuple(p[i] + u[i] * (0.012 + 0.014 * j) for i in range(3)); b0 = tuple(p[i] + u[i] * (0.026 + 0.014 * j) for i in range(3))
                line(a0, b0, col, sv("half") * 2.2, -0.006)
        return
    if kind == "townchurch":  # #926 (B88.c): the town church as PiecesChurch draws it (look 1 the Norman church, 3 the tiered stave church), the
        # design's x right, y back (front at -y), z up, scaled by k (x by k*sx); its front faces the yaw's facing
        k, sx, look = sv("k", 1.04), sv("sx", 1.12), int(sv("look", 1))
        P = lambda x, y, z: pt(x * k * sx, z * k, -y * k)
        def bx(x0, x1, y0, y1, z0, z1, col, bias=0.0):
            box(x0 * k * sx, x1 * k * sx, -y1 * k, -y0 * k, z0 * k, z1 * k, col, bias)
        def face(x0, x1, y, z0, z1, col, bias=-0.004):  # a flat patch on a front face at design y
            quad([P(x0, y - 0.002, z0), P(x1, y - 0.002, z0), P(x1, y - 0.002, z1), P(x0, y - 0.002, z1)], col, bias)
        def gable(hw, y0, y1, eave, ridge, col, bias=0.0, oh=0.02):  # a roof with its ridge along y and its front gable end
            quad([P(-hw - oh, y0 - oh, eave), P(0, y0 - oh, ridge), P(0, y1 + oh, ridge), P(-hw - oh, y1 + oh, eave)], col, bias)
            quad([P(hw + oh, y0 - oh, eave), P(0, y0 - oh, ridge), P(0, y1 + oh, ridge), P(hw + oh, y1 + oh, eave)], darker(col, 0.85), bias)
        stone, slate, door, hole = PAL.get("Stone", PAL["Rock"]), SLATE, PAL["Door"], (50, 44, 44)
        n0 = len(prims)  # drawn back to front in this order, all at the door face's ground depth (people in front of it draw over it)
        if look == 1:
            bx(-0.135, 0.135, -0.185, 0.175, 0, 0.25, stone, 0.05)
            quad([P(-0.135, -0.185, 0.25), P(0.135, -0.185, 0.25), P(0, -0.185, 0.43)], stone, 0.05)
            gable(0.135, -0.185, 0.175, 0.25, 0.43, slate, 0.04)
            bx(-0.085, 0.085, -0.345, -0.175, 0, 0.68, stone, 0.0)
            quad([P(-0.095, -0.355, 0.69), P(0.095, -0.355, 0.69), P(0, -0.26, 0.83)], (70, 76, 88), -0.002)
            for u in (-0.032, 0.032):
                face(u - 0.013, u + 0.013, -0.345, 0.57, 0.635, hole)
            face(-0.015, 0.015, -0.345, 0.37, 0.425, hole)
            face(-0.0425, 0.0425, -0.345, 0.0, 0.19, door)
            face(-0.058 - 0.004, -0.058 + 0.004, -0.345, 0.125, 0.14, PAL["Iron"], -0.006)  # the hook
        else:
            bx(-0.16, 0.16, -0.25, 0.21, 0, 0.1, (70, 52, 40), 0.06)
            gable(0.16, -0.25, 0.21, 0.1, 0.16, (88, 70, 56), 0.055, 0.025)
            bx(-0.12, 0.12, -0.2, 0.16, 0, 0.24, (70, 52, 40), 0.04)
            gable(0.12, -0.2, 0.16, 0.24, 0.29, (88, 70, 56), 0.035, 0.025)
            bx(-0.075, 0.075, -0.17, 0.13, 0, 0.38, (64, 48, 38), 0.02)
            quad([P(-0.075, -0.17, 0.38), P(0.075, -0.17, 0.38), P(0, -0.17, 0.6)], (64, 48, 38), 0.02)
            gable(0.075, -0.17, 0.13, 0.38, 0.6, (98, 78, 60), 0.01, 0.03)
            bx(-0.03, 0.03, -0.05, 0.01, 0.57, 0.73, (64, 48, 38), -0.01)
            quad([P(-0.035, -0.055, 0.73), P(0.035, -0.055, 0.73), P(0, -0.02, 0.93)], (98, 78, 60), -0.012)
            face(-0.015, 0.015, -0.05, 0.68, 0.73, hole, -0.012)
            face(-0.011, 0.011, -0.17, 0.339, 0.361, hole, 0.0)
            face(-0.0375, 0.0375, -0.25, 0.0, 0.15, door, -0.004)
        d0 = cam.depth(P(0, -0.345 if look == 1 else -0.25, 0))
        new_ = prims[n0:]
        prims[n0:] = [(d0 + 0.001 * (len(new_) - i), fn) for i, (_, fn) in enumerate(new_)]
        return
    if kind == "bell":  # the bell in its louvre, swinging by its tilt
        a = math.radians(sv("tilt", 0.0))
        c = (p[0] + right[0] * math.sin(a) * 0.016, p[1] - math.cos(a) * 0.016, p[2] + right[1] * math.sin(a) * 0.016)
        def draw(dr):
            x, y = cam.px(c); r_ = 0.014 * s
            dr.ellipse([x - r_, y - r_ * 1.1, x + r_, y + r_ * 0.8], fill=(214, 168, 70), outline=(120, 90, 40))
        prims.append((cam.depth(p) - 0.075, draw))
        return
    if kind == "fishh":  # a fish hanging by its tail from p (the bar, or a hand), swung by its tilt along the yaw's facing
        a = math.radians(sv("tilt", 0.0))
        L = 0.05
        top = p if act != "held" else (p[0], p[1] + 0.012, p[2])
        bot = (top[0] + fwd[0] * math.sin(a) * L, top[1] - math.cos(a) * L, top[2] + fwd[1] * math.sin(a) * L)
        line(top, bot, (70, 84, 96), 0.02, -0.02)
        line(top, bot, (176, 190, 200), 0.014, -0.021)
        line(top, (top[0] * 0.8 + bot[0] * 0.2, top[1] * 0.8 + bot[1] * 0.2, top[2] * 0.8 + bot[2] * 0.2), (90, 100, 110), 0.01, -0.022)
        return
    if kind in ("coin", "goods", "loaf", "apple"):
        col = {"coin": (240, 196, 60), "goods": PAL["Tunics"][int(sv("hue", 1)) % len(PAL["Tunics"])], "loaf": (196, 140, 72), "apple": (200, 50, 40)}[kind]
        rr = {"coin": 0.007, "goods": 0.011, "loaf": 0.012, "apple": 0.009}[kind]
        c = (p[0], p[1] + (0.0 if kind == "coin" else rr * 0.8), p[2])
        def draw(dr):
            x, y = cam.px(c); r_ = max(2, rr * s)
            if kind == "goods":
                dr.rectangle([x - r_, y - r_, x + r_, y + r_ * 0.6], fill=col, outline=darker(col, 0.6))
            elif kind == "coin":
                dr.ellipse([x - r_, y - r_ * 0.5, x + r_, y + r_ * 0.5], fill=col, outline=(150, 110, 30))
            else:
                dr.ellipse([x - r_ * (1.3 if kind == "loaf" else 1), y - r_ * 0.8, x + r_ * (1.3 if kind == "loaf" else 1), y + r_ * 0.8], fill=col, outline=darker(col, 0.6))
        prims.append((cam.depth(c) - 0.008, draw))
        return
    if kind == "bar":  # the shop's bar: across the closed shutter (tilt 0) or leant on the wall beside it (tilt 75)
        L = sv("len", 0.075)
        a = math.radians(sv("tilt", 0.0))
        if a > 0.5:
            a0, b0 = p, (p[0] + right[0] * math.cos(a) * L * 2, p[1] + math.sin(a) * L * 2, p[2] + right[1] * math.cos(a) * L * 2)
        else:
            a0, b0 = (p[0] - right[0] * L, p[1], p[2] - right[1] * L), (p[0] + right[0] * L, p[1], p[2] + right[1] * L)
        line(a0, b0, TIMBER, 0.008, -0.006)
        return


Scene.trade_prims = _trade_prims


# ----------------------------------------------------------------------------------------------- sheet
def pick_frames(track, scene):
    sh = track.get("sheet", {})
    n = track["frames"]
    fps = track["fps"]
    t0, t1 = sh.get("from", 0.0), sh.get("to", track["duration"])
    count = max(1, int(sh.get("frames", 24)))
    t1 = min(t1, (n - 1) / fps)
    if count == 1:
        return [int(round(t0 * fps))]
    frames = [min(n - 1, int(round((t0 + (t1 - t0) * k / (count - 1)) * fps))) for k in range(count)]
    # make sure every hit's first frame is on the sheet: the nearest sample moves onto it
    for h in track.get("hits", []):
        if not (t0 - 1e-6 <= h["t0"] <= t1 + 1e-6):
            continue
        if any(h["f0"] <= f <= h["f1"] for f in frames):
            continue
        k = min(range(count), key=lambda i: abs(frames[i] - h["f0"]))
        frames[k] = h["f0"]
    return sorted(set(frames))


def make_sheet(track, scene, out, width=1560):
    frames = pick_frames(track, scene)
    cols = max(1, int(track.get("sheet", {}).get("columns", 6)))
    rows = (len(frames) + cols - 1) // cols
    pad = 6
    cw = (width - pad * (cols + 1)) // cols
    main_h = int(cw * 0.78)
    side_h = int(cw * 0.36)
    cap_h = 30
    ch_ = main_h + side_h + cap_h + 4
    header_h = 118
    H = header_h + rows * (ch_ + pad) + pad
    sheet = Image.new("RGB", (width, H), (246, 243, 236))
    dr = ImageDraw.Draw(sheet)
    camspec = track.get("camera", {})
    ss = 2  # supersample the cells
    main = Cam(*view_angles(camspec.get("view", "default"), camspec), cw * ss, main_h * ss)
    side = Cam(*view_angles("side", camspec), cw * ss, side_h * ss)
    pts = scene.fit_points()
    focus = camspec.get("focus")
    span = camspec.get("span")
    main.fit(pts, focus=focus, span=span)
    side.fit(pts, span=span, focus=focus)

    f_title, f_small, f_cap = font(20, True), font(13), font(13)
    fps = track["fps"]
    step = (frames[-1] - frames[0]) / max(1, len(frames) - 1) / fps if len(frames) > 1 else 0
    dr.text((pad + 2, 6), f"{track['clip']}  |  {track['duration']:.2f}s @ {fps:g} fps  |  sheet {frames[0] / fps:.2f}-{frames[-1] / fps:.2f}s, ~{step:.3f}s apart  |  AnimBench (approximation; the Editor is the authority)", fill=(30, 30, 30), font=f_title)
    px_doll = BODY_H * 1.7 * main.scale / ss
    dr.text((pad + 2, 34), f"top: default camera (yaw {camspec.get('yaw', 28):g}, pitch {camspec.get('pitch', 34):g}); strip: side view (level). An adult here is ~{px_doll:.0f} px tall; at full-box zoom on a phone it is ~30 px.", fill=(60, 60, 60), font=f_small)
    dr.text((pad + 2, 52), "red frame + red ring at the tool = DollPose.hit; blue frame = the target answers (principle 2); grid = 0.1 u cells", fill=(60, 60, 60), font=f_small)
    y = 70
    for p in track.get("principles", []):
        if y > header_h - 14:
            break
        col = (40, 120, 40) if p["status"] == "pass" else (120, 120, 120) if p["status"] == "n/a" else (190, 40, 40)
        gap = "  [known gap]" if p["knownGap"] and p["status"] == "FAIL" else ""
        first = p["findings"][0] if p["findings"] else ""
        dr.text((pad + 2, y), f"{p['status']:<4} {p['id']}: {first}{gap}"[:200], fill=col, font=f_small)
        y += 15 if len(track.get("principles", [])) <= 3 else 9
    # principle lines: compact into two columns when there are many
    if len(track.get("principles", [])) > 3:
        dr.rectangle([0, 68, width, header_h - 2], fill=(246, 243, 236))
        for i, p in enumerate(track["principles"]):
            col = (40, 120, 40) if p["status"] == "pass" else (120, 120, 120) if p["status"] == "n/a" else (190, 40, 40)
            gap = " [known gap]" if p["knownGap"] and p["status"] == "FAIL" else ""
            first = p["findings"][0] if p["findings"] else ""
            txt = f"{p['status']:<4} {p['id']}{gap}: {first}"
            cx = pad + 2 + (i % 2) * (width // 2)
            cy = 70 + (i // 2) * 15
            dr.text((cx, cy), txt[:122], fill=col, font=f_small)

    lead = track["dolls"][0] if track["dolls"] else None
    for i, f in enumerate(frames):
        r, c = divmod(i, cols)
        x0 = pad + c * (cw + pad)
        y0 = header_h + r * (ch_ + pad)
        cell = Image.new("RGB", (cw * ss, main_h * ss))
        scene.draw(cell, main, f, labels=(i == 0))
        cell = cell.resize((cw, main_h), Image.LANCZOS)
        sheet.paste(cell, (x0, y0))
        sc = Image.new("RGB", (cw * ss, side_h * ss))
        scene.draw(sc, side, f, labels=False)
        sc = sc.resize((cw, side_h), Image.LANCZOS)
        sheet.paste(sc, (x0, y0 + main_h + 2))
        hit = f in scene.hit_frames
        ans = any(abs(f - a) <= 0 for a in scene.answers)
        border = (220, 30, 30) if hit else (40, 90, 220) if ans else (180, 175, 165)
        dr.rectangle([x0 - 2, y0 - 2, x0 + cw + 1, y0 + main_h + side_h + 3], outline=border, width=4 if (hit or ans) else 1)
        cap = f"f{f}  {f / fps:.2f}s"
        if lead is not None:
            st = lead["ch"]["style"][f]
            hp = lead["ch"]["hunt"][f]
            cap += f"  {lead['id']}: {st}" + (f"/{hp}" if hp != "None" else "")
        dr.text((x0 + 2, y0 + main_h + side_h + 6), cap, fill=(220, 30, 30) if hit else (40, 40, 40), font=f_cap)
    sheet.save(out)
    return frames


# ----------------------------------------------------------------------------------------------- curves
def deriv(v, fps):
    return [0.0] + [(v[i] - v[i - 1]) * fps for i in range(1, len(v))]


def phases_for_hit(ch, h, fps, n):
    """Wind-up / top hold / strike / contact / hold / follow-through spans (seconds) around one hit, from armR.x and lean.
    A wind-up that happens in one frame is reported as "wind-up POP" (the arm teleports to the top)."""
    a = [v[0] for v in ch["armR"]]
    lean = ch["lean"]
    f0, f1 = h["f0"], h["f1"]
    lo = max(0, f0 - int(1.2 * fps))
    ref = a[f0]
    peak = max(range(lo, f0 + 1), key=lambda i: abs(a[i] - ref)) if f0 > lo else f0
    va, vl = deriv(a, fps), deriv(lean, fps)
    moving = lambda i: abs(va[i]) > 15.0
    still = lambda i: abs(va[i]) < 20.0 and abs(vl[i]) < 20.0
    spans = []
    # wind-up: back from the peak while the arm was moving
    w0 = peak
    while w0 > lo and moving(w0):
        w0 -= 1
    if peak - w0 <= 1 and abs(a[peak] - a[max(0, peak - 1)]) > 30.0:
        spans.append(("wind-up POP", max(0, peak - 1), peak))
    elif peak > w0:
        spans.append(("wind-up", w0, peak))
    # the strike: back from the contact while the arm was moving; between the peak and it, a hold at the top
    s0 = f0
    while s0 > peak and moving(s0 - 1):
        s0 -= 1
    if s0 - peak >= 2:
        spans.append(("top hold", peak, s0))
    if f0 > s0:
        spans.append(("strike", s0, f0))
    spans.append(("contact", f0, f1))
    k = f1 + 1
    e = k
    while e < n and still(e):
        e += 1
    if e - k >= 2:
        spans.append(("hold", k, e))
        k = e
    else:
        spans.append(("no hold", k, k))
    e = k
    lim = min(n - 1, k + int(0.8 * fps))
    while e < lim and not still(e):
        e += 1
    if e > k:
        spans.append(("follow-through", k, e))
    return [(name, s_ / fps, t_ / fps) for name, s_, t_ in spans]


SPAN_COL = {"wind-up": (255, 214, 120), "wind-up POP": (255, 120, 200), "top hold": (255, 236, 170), "strike": (255, 170, 110), "contact": (240, 90, 90), "hold": (170, 200, 255),
            "no hold": (150, 150, 150), "follow-through": (190, 230, 170)}


def make_curves(track, out, width=1500):
    dolls = track["dolls"][:4]
    objs = [o for o in track["objects"] if o["kind"] == "rabbit" or o["ch"].get("berries") or o["kind"] in ("ball", "spear", "berry", "fish")][:3]
    fps = track["fps"]
    n = track["frames"]
    T = track["t"]
    panel_h, pad, left = 210, 10, 70
    H = 40 + (len(dolls) + (1 if objs else 0)) * (panel_h + pad) + pad
    img = Image.new("RGB", (width, H), (250, 248, 243))
    dr = ImageDraw.Draw(img)
    f_t, f_s = font(18, True), font(12)
    dr.text((pad, 8), f"{track['clip']}: key channels over time (degrees unless noted); shaded: wind-up / strike / contact / hold / follow-through; dashed: segment changes", fill=(30, 30, 30), font=f_t)
    pw = width - left - pad - 215
    dur = max(T[-1], 1e-3)

    def tx(t):
        return left + t / dur * pw

    series_cols = [("armR.x", (200, 60, 40)), ("armL.x", (60, 110, 200)), ("lean", (40, 140, 60)), ("offset.y x1000", (150, 80, 170)),
                   ("yaw-yaw0", (120, 120, 120)), ("squash x100", (210, 150, 30)), ("speed x500", (40, 170, 170))]
    for k, d in enumerate(dolls):
        ch = d["ch"]
        y0 = 40 + k * (panel_h + pad)
        dr.rectangle([left, y0, left + pw, y0 + panel_h], fill=(255, 255, 255), outline=(200, 200, 200))
        for h in track.get("hits", []):
            if h["doll"] != d["id"]:
                continue
            spans = phases_for_hit(ch, h, fps, n)
            for name, s_, e_ in spans:  # shading first, markers and labels on top
                if name not in ("no hold", "wind-up POP"):
                    dr.rectangle([tx(s_), y0 + 1, max(tx(s_) + 1, tx(e_)), y0 + panel_h - 1], fill=SPAN_COL[name])
            for j, (name, s_, e_) in enumerate(spans):
                marker = name in ("no hold", "wind-up POP")
                x = tx(e_) if marker else tx(s_)
                if marker:
                    dr.line([x, y0, x, y0 + panel_h], fill=(200, 40, 140) if name != "no hold" else (110, 110, 110), width=2)
                col = (200, 40, 140) if name == "wind-up POP" else (110, 110, 110) if name == "no hold" else (70, 50, 30)
                dr.text((x + 2, y0 + 2 + (j % 4) * 12), name, fill=col, font=f_s)
        for sg in d["segments"]:
            if 0 < sg["t0"] < dur:
                x = tx(sg["t0"])
                for yy in range(int(y0), int(y0 + panel_h), 6):
                    dr.line([x, yy, x, yy + 3], fill=(120, 120, 120))
                dr.text((x + 2, y0 + panel_h - 28), (sg.get("label") or sg.get("hunt") or sg["style"])[:18], fill=(90, 90, 90), font=f_s)
        yaw0 = ch["yaw"][0]
        data = {
            "armR.x": [v[0] for v in ch["armR"]], "armL.x": [v[0] for v in ch["armL"]], "lean": ch["lean"],
            "offset.y x1000": [v[1] * 1000 for v in ch["offset"]],
            "yaw-yaw0": [((y - yaw0 + 180) % 360) - 180 for y in ch["yaw"]],
            "squash x100": [v * 100 for v in ch["squash"]], "speed x500": [v * 500 for v in ch["speed"]],
        }
        lo = min(min(v) for v in data.values())
        hi = max(max(v) for v in data.values())
        lo, hi = min(lo, -10), max(hi, 10)

        def ty(v):
            return y0 + panel_h - 6 - (v - lo) / (hi - lo) * (panel_h - 12)
        dr.line([left, ty(0), left + pw, ty(0)], fill=(215, 215, 215))
        for g in range(int(lo // 45) * 45, int(hi) + 1, 45):
            dr.text((left - 34, ty(g) - 7), f"{g:>4}", fill=(140, 140, 140), font=f_s)
        for name, col in series_cols:
            v = data[name]
            pts = [(tx(T[i]), ty(v[i])) for i in range(n)]
            dr.line(pts, fill=col, width=2)
        hits = ch["hit"]
        for i in range(n):
            if hits[i] > 0.5:
                dr.line([tx(T[i]), y0 + panel_h - 4, tx(T[i]), y0 + panel_h], fill=(230, 30, 30), width=3)
        dr.text((6, y0 + 4), d["id"], fill=(30, 30, 30), font=font(14, True))
        lx = left + pw + 10
        for j, (name, col) in enumerate(series_cols):
            dr.line([lx, y0 + 12 + j * 16, lx + 18, y0 + 12 + j * 16], fill=col, width=3)
            dr.text((lx + 22, y0 + 5 + j * 16), name, fill=(50, 50, 50), font=f_s)
        dr.text((lx, y0 + 12 + len(series_cols) * 16), "red ticks: hit", fill=(200, 30, 30), font=f_s)

    if objs:
        y0 = 40 + len(dolls) * (panel_h + pad)
        dr.rectangle([left, y0, left + pw, y0 + panel_h], fill=(255, 255, 255), outline=(200, 200, 200))
        dr.text((6, y0 + 4), "objects", fill=(30, 30, 30), font=font(14, True))
        cols = [(150, 110, 70), (90, 90, 200), (60, 150, 90)]
        top = 0.0
        speeds = []
        for o in objs:
            p = o["ch"]["pos"]
            sp = [0.0] + [math.dist(p[i], p[i - 1]) * fps for i in range(1, n)]
            speeds.append(sp)
            top = max(top, max(sp))
        top = max(top, 0.5)
        for j, o in enumerate(objs):
            sp = speeds[j]
            pts = [(tx(T[i]), y0 + panel_h - 8 - sp[i] / top * (panel_h - 40)) for i in range(n)]
            dr.line(pts, fill=cols[j % 3], width=2)
            acts = o["ch"]["act"]
            prev = None
            for i in range(n):
                if acts[i] != prev:
                    x = tx(T[i])
                    dr.line([x, y0 + 18 + j * 14, x, y0 + 30 + j * 14], fill=cols[j % 3], width=2)
                    dr.text((x + 2, y0 + 17 + j * 14), acts[i] or "-", fill=cols[j % 3], font=f_s)
                    prev = acts[i]
            lx = left + pw + 10
            dr.line([lx, y0 + 12 + j * 16, lx + 18, y0 + 12 + j * 16], fill=cols[j % 3], width=3)
            dr.text((lx + 22, y0 + 5 + j * 16), f"{o['id']} speed (top {top:.2f} u/s)", fill=(50, 50, 50), font=f_s)
        for h in track.get("hits", []):
            x = tx(h["t0"])
            dr.line([x, y0, x, y0 + panel_h], fill=(230, 30, 30), width=1)
    # time axis
    ya = H - 14
    for s in range(0, int(dur) + 1):
        dr.text((tx(s) - 6, ya - 2), f"{s}s", fill=(90, 90, 90), font=f_s)
    img.save(out)


# ----------------------------------------------------------------------------------------------- video
def find_ffmpeg(explicit=None):
    cands = [explicit, os.environ.get("ANIMBENCH_FFMPEG"), shutil.which("ffmpeg")]
    la = os.environ.get("LOCALAPPDATA")
    if la:
        pk = os.path.join(la, "Microsoft", "WinGet", "Packages")
        if os.path.isdir(pk):
            for d in sorted(os.listdir(pk)):
                if d.startswith("Gyan.FFmpeg"):
                    for root, _, files in os.walk(os.path.join(pk, d)):
                        if "ffmpeg.exe" in files:
                            cands.append(os.path.join(root, "ffmpeg.exe"))
    for c in cands:
        if c and os.path.exists(c):
            return c
    return None


def make_video(track, scene, outdir, ffmpeg, vw=480, vh=330):
    fdir = os.path.join(outdir, "frames")
    if os.path.isdir(fdir):
        shutil.rmtree(fdir)
    os.makedirs(fdir)
    sw = int(vw * 0.5)
    main, side = _video_cams(track, scene, vw, sw, vh)
    fps = track["fps"]
    W = vw + sw + 2
    n = track["frames"]
    jobs_env = int(os.environ.get("ANIMBENCH_JOBS", "0") or 0)
    workers = max(1, min(jobs_env or max(1, (os.cpu_count() or 2) - 1), 8, n // 40 + 1))
    chunks = [list(range(k, n, workers)) for k in range(workers)]
    if workers == 1:
        _render_frames((scene, main, side, vw, sw, vh, fps, fdir), chunks[0])
    else:
        import multiprocessing as mp
        with mp.get_context("spawn").Pool(workers, initializer=_init_worker, initargs=(outdir, track.get("camera", {}), vw, sw, vh, fdir)) as pool:
            pool.map(_render_chunk, chunks)
    pattern = os.path.join(fdir, "%05d.bmp")
    gif_vf = "scale={w}:-2:flags=lanczos,split[a][b];[a]palettegen=max_colors=96:stats_mode=diff[p];[b][p]paletteuse=dither=bayer:bayer_scale=4"
    jobs = [
        [ffmpeg, "-y", "-loglevel", "error", "-framerate", f"{fps:g}", "-i", pattern, "-c:v", "libx264", "-preset", "ultrafast", "-crf", "23",
         "-pix_fmt", "yuv420p", "-vf", "pad=ceil(iw/2)*2:ceil(ih/2)*2", os.path.join(outdir, "clip.mp4")],
        [ffmpeg, "-y", "-loglevel", "error", "-framerate", f"{fps / 4:g}", "-i", pattern, "-c:v", "libx264", "-preset", "ultrafast", "-crf", "23",
         "-pix_fmt", "yuv420p", "-vf", "pad=ceil(iw/2)*2:ceil(ih/2)*2", os.path.join(outdir, "clip-0.25x.mp4")],
        [ffmpeg, "-y", "-loglevel", "error", "-framerate", f"{fps:g}", "-i", pattern, "-vf", "fps=15," + gif_vf.format(w=W), os.path.join(outdir, "clip.gif")],
        [ffmpeg, "-y", "-loglevel", "error", "-framerate", f"{fps / 4:g}", "-i", pattern, "-vf", gif_vf.format(w=W), os.path.join(outdir, "clip-0.25x.gif")],
    ]
    procs = [subprocess.Popen(j, stdout=subprocess.DEVNULL, stderr=subprocess.PIPE) for j in jobs]
    errs = []
    for p, j in zip(procs, jobs):
        try:
            _, err = p.communicate(timeout=120)
        except subprocess.TimeoutExpired:
            p.kill()
            errs.append(f"ffmpeg timed out: {j[-1]}")
            continue
        if p.returncode != 0:
            errs.append(f"ffmpeg failed for {os.path.basename(j[-1])}: {err.decode(errors='replace')[-400:]}")
    shutil.rmtree(fdir, ignore_errors=True)
    return errs


_W = None


def _video_cams(track, scene, vw, sw, vh):
    camspec = track.get("camera", {})
    main = Cam(*view_angles(camspec.get("view", "default"), camspec), vw, vh)
    side = Cam(*view_angles("side", camspec), sw, vh)
    pts = scene.fit_points()
    main.fit(pts, focus=camspec.get("focus"), span=camspec.get("span"))
    side.fit(pts, span=camspec.get("span"), focus=camspec.get("focus"))
    return main, side


def _init_worker(outdir, camspec, vw, sw, vh, fdir):
    global _W
    track = json.load(open(os.path.join(outdir, "track.json"), encoding="utf-8"))
    track["camera"] = camspec
    render = json.load(open(os.path.join(outdir, "render.json"), encoding="utf-8"))
    scene = Scene(track, render)
    main, side = _video_cams(track, scene, vw, sw, vh)
    _W = (scene, main, side, vw, sw, vh, track["fps"], fdir)


def _render_chunk(frames):
    _render_frames(_W, frames)
    return len(frames)


def _render_frames(ctx, frames):
    scene, main, side, vw, sw, vh, fps, fdir = ctx
    fnt = font(13)
    W = vw + sw + 2
    for f in frames:
        img = Image.new("RGB", (W, vh), (40, 40, 40))
        a = Image.new("RGB", (vw, vh))
        scene.draw(a, main, f, labels=True)
        img.paste(a, (0, 0))
        b = Image.new("RGB", (sw, vh))
        scene.draw(b, side, f)
        img.paste(b, (vw + 2, 0))
        d = ImageDraw.Draw(img)
        hit = f in scene.hit_frames
        d.rectangle([0, 0, 150, 18], fill=(255, 255, 255))
        d.text((4, 2), f"f{f}  {f / fps:5.2f}s" + ("  HIT" if hit else ""), fill=(220, 30, 30) if hit else (20, 20, 20), font=fnt)
        d.text((vw + 6, 2), "side", fill=(240, 240, 240), font=fnt)
        if hit:
            d.rectangle([0, 0, W - 1, vh - 1], outline=(220, 30, 30), width=3)
        img.save(os.path.join(fdir, f"{f:05d}.bmp"))


# ----------------------------------------------------------------------------------------------- main
def main(argv):
    args = [a for a in argv if not a.startswith("--")]
    flags = [a for a in argv if a.startswith("--")]
    if not args:
        print(__doc__)
        return 2
    outdir = os.path.abspath(args[0])
    no_video = "--no-video" in flags
    ff = None
    for i, a in enumerate(argv):
        if a == "--ffmpeg" and i + 1 < len(argv):
            ff = argv[i + 1]
    t0 = time.time()
    track = json.load(open(os.path.join(outdir, "track.json"), encoding="utf-8"))
    render = json.load(open(os.path.join(outdir, "render.json"), encoding="utf-8"))
    cam = track.setdefault("camera", {})
    if "sideYaw" not in cam:
        sy = action_side_yaw(track)
        if sy is not None:
            cam["sideYaw"] = sy
    scene = Scene(track, render)
    frames = make_sheet(track, scene, os.path.join(outdir, "sheet.png"))
    t1 = time.time()
    make_curves(track, os.path.join(outdir, "curves.png"))
    t2 = time.time()
    msg = f"render: sheet {len(frames)} frames {t1 - t0:.2f}s, curves {t2 - t1:.2f}s"
    if not no_video:
        ffmpeg = find_ffmpeg(ff)
        if ffmpeg is None:
            msg += ", video skipped (no ffmpeg: set ANIMBENCH_FFMPEG)"
        else:
            errs = make_video(track, scene, outdir, ffmpeg)
            msg += f", video {time.time() - t2:.2f}s"
            for e in errs:
                print("render: " + e, file=sys.stderr)
    print(msg)
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
