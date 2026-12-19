"""#1057: draws the town centre plans that Tools/SimTests/CentreGrowthLab.cs dumps (one JSON per seed and stage).

    python -I Tools/centre-plan.py <data dir> <out dir>

Writes <seed>-strip.png (every stage of one box in a row, cropped round the green) and all-seeds.png.
"""
import glob, json, math, os, sys
from PIL import Image, ImageDraw, ImageFont

S = 9          # px per 0.1 u cell
HALF = 1.6     # u shown each side of the green's middle
COL = {'.': None, 'w': (110, 160, 215), 's': (205, 190, 160), 'c': (222, 210, 180), 't': (232, 150, 60), 'f': (214, 200, 120), 'b': (150, 140, 130)}
KIND = {'Church': ((120, 120, 140), 'church'), 'Market': ((150, 95, 70), 'market'), 'Well': ((70, 130, 200), 'well'),
        'Tavern': ((140, 80, 110), 'tavern'), 'Camp': ((200, 90, 50), 'fire'), 'Plaza': (None, 'plaza'), 'ChurchSquare': (None, 'church sq')}


def font(n):
    for f in ('C:/Windows/Fonts/segoeui.ttf', 'C:/Windows/Fonts/arial.ttf'):
        if os.path.exists(f):
            return ImageFont.truetype(f, n)
    return ImageFont.load_default()


F12, F14 = font(13), font(16)


def rect_pts(x, z, yaw, w, d):
    r = math.radians(yaw); c, s = math.cos(r), math.sin(r)
    out = []
    for lx, lz in ((-w / 2, -d / 2), (w / 2, -d / 2), (w / 2, d / 2), (-w / 2, d / 2)):
        out.append((x + lx * c + lz * s, z - lx * s + lz * c))
    return out


def plan(js):
    gx, gz, gr = js['green']; nx, nz, cell = js['nx'], js['nz'], js['cell']; x0, z0 = js['x0'], js['z0']
    size = int(2 * HALF / cell * S)
    im = Image.new('RGB', (size, size + 44), (255, 255, 255)); d = ImageDraw.Draw(im)

    def px(x, z):
        return ((x - (gx - HALF)) / cell * S, 44 + ((gz + HALF) - z) / cell * S)

    hs = js['height']; hmin, hmax = min(hs), max(hs)
    for c, ch in enumerate(js['cells']):
        i, j = c % nx, c // nx
        x, z = x0 + i * cell, z0 + j * cell
        if abs(x - gx) > HALF + cell or abs(z - gz) > HALF + cell:
            continue
        g = (hs[c] - hmin) / max(1e-6, hmax - hmin)
        base = (int(150 + 60 * g), int(190 + 40 * g), int(120 + 40 * g))
        col = COL.get(ch) or base
        gch = js.get('grow', '')[c] if js.get('growing') and js.get('grow') else '.'
        if gch == 'o' and ch in '.sc':
            col = (176, 214, 120)
        elif gch == 'p' and ch in '.sc':
            col = (214, 200, 168)
        a, b = px(x - cell / 2, z + cell / 2); e, f = px(x + cell / 2, z - cell / 2)
        d.rectangle([a, b, e, f], fill=col)
    # the green's rim, the town square's paving radius
    cx, cy = px(gx, gz); r = gr / cell * S
    d.ellipse([cx - r, cy - r, cx + r, cy + r], outline=(60, 120, 50), width=3)
    if js.get('townR', 0) > 0:
        r2 = js['townR'] / cell * S
        d.ellipse([cx - r2, cy - r2, cx + r2, cy + r2], outline=(150, 120, 80), width=2)
    if js.get('growing') and 'middle' in js:
        mx, mz, mr = js['middle']; a, b = px(mx, mz); rr = mr / cell * S
        d.ellipse([a - rr, b - rr, a + rr, b + rr], outline=(40, 40, 40), width=2)
    if 'forecourt' in js and not js.get('growing'):
        fc = js['forecourt']
        d.polygon([px(*p) for p in rect_pts(fc['x'], fc['z'], fc['yaw'], fc['w'], fc['d'])], outline=(120, 60, 160), width=3)
    for l in js['lots']:
        k = l['kind']
        pts = [px(*p) for p in rect_pts(l['x'], l['z'], l['yaw'], l['w'], l['d'])]
        fill, label = KIND.get(k, (None, None))
        if k in ('Plaza', 'ChurchSquare'):
            d.polygon(pts, outline=(120, 90, 40), width=2)
        elif fill:
            d.polygon(pts, fill=fill, outline=(40, 40, 40))
        if label:
            mx, my = px(l['x'], l['z'])
            d.text((mx, my), label, fill=(0, 0, 0), font=F12, anchor='mm', stroke_width=2, stroke_fill=(255, 255, 255))
    d.rectangle([0, 0, size, 43], fill=(255, 255, 255))
    d.text((6, 4), f"{'NEW' if js.get('growing') else 'today'} · seed {js['seed']}: {js['stage']}", fill=(0, 0, 0), font=F14)
    d.text((6, 24), f"year {js['year']:.0f} · {js['era']} · {js['pop']} people", fill=(90, 90, 90), font=F12)
    return im


def legend(w):
    im = Image.new('RGB', (w, 34), (255, 255, 255)); d = ImageDraw.Draw(im); x = 8
    for col, name, kind in (((60, 120, 50), "the green's rim", 'ring'), ((150, 120, 80), 'town square paving', 'ring'),
                            (COL['c'], 'joined centre paving', 'box'), (COL['s'], "a square's own lot", 'box'), ((120, 60, 160), 'church forecourt', 'ring'),
                            ((176, 214, 120), 'NEW: the green (open centre)', 'box'), ((214, 200, 168), 'NEW: cobbles', 'box'), ((40, 40, 40), 'NEW: free middle', 'ring'),
                            (COL['t'], 'stall', 'box'), (COL['b'], 'other buildings', 'box'), (COL['f'], 'fields', 'box'), (COL['w'], 'water', 'box')):
        if kind == 'box':
            d.rectangle([x, 10, x + 14, 24], fill=col, outline=(80, 80, 80))
        else:
            d.rectangle([x, 10, x + 14, 24], outline=col, width=3)
        d.text((x + 20, 17), name, fill=(0, 0, 0), font=F12, anchor='lm'); x += 30 + int(d.textlength(name, font=F12))
    return im


def strip(src, seed):
    files = sorted(glob.glob(os.path.join(src, f'{seed}-*.json')), key=lambda p: int(p.rsplit('-', 1)[1].split('.')[0]))
    ims = [plan(json.load(open(p))) for p in files]
    w = sum(i.width for i in ims) + 8 * (len(ims) - 1); h = ims[0].height
    im = Image.new('RGB', (w, h), (255, 255, 255)); x = 0
    for i in ims:
        im.paste(i, (x, 0)); x += i.width + 8
    return im


def main(src, out):
    """src holds before/ and after/ (each one JSON per seed and stage); one image per seed, today above, the new centre below."""
    os.makedirs(out, exist_ok=True)
    for seed in sorted({os.path.basename(p).split('-')[0] for p in glob.glob(os.path.join(src, 'before', '*.json'))}, key=int):
        a, b = strip(os.path.join(src, 'before'), seed), strip(os.path.join(src, 'after'), seed)
        lg = legend(a.width)
        full = Image.new('RGB', (a.width, a.height + b.height + 12 + lg.height), (255, 255, 255))
        full.paste(a, (0, 0)); full.paste(b, (0, a.height + 12)); full.paste(lg, (0, a.height + b.height + 12))
        path = os.path.join(out, f'{seed}-before-after.png'); full.save(path); print(path, full.size)


if __name__ == '__main__':
    main(sys.argv[1], sys.argv[2])
