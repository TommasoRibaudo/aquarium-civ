"""Life-balance report for a TownLifeWatch run (#993).

Reads what the TownLifeWatch probe logged (activities_fixed.csv, scenes_fixed.csv, frames/) and writes one self-contained HTML page:
how the town spends its day, how much of it is walking, how often people switch all at once, where they spend their time, and a strip
of frames. Pass --before <dir> to compare two runs side by side (the same charts, the same scales, and the deltas on the tiles).

    python -I Tools/lifewatch/report.py <run dir> [--before <run dir>] [--label "after"] [--before-label "before"] --out report.html

The run dir is <project>/Temp/agent/townwatch after:
    EXPLICIT=1 PROJ=<project> bash Tools/run-tests.sh "playmode|TownLifeWatch||townwatch"
Copy it somewhere durable before the Editor closes: Unity clears Temp/ on exit.

The targets on the tiles are estimates (#993), not design rules: they say which way is better, not where life is "right".
"""
import argparse, base64, collections, csv, html, io, json, math, os, statistics, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import narrative  # noqa: E402
import lenses  # noqa: E402

DT = 0.25  # the probe logs four times a real second

# ------------------------------------------------------------------ what each activity is
WALK = {'Walk'}
EAT = {'Eat', 'Drink', 'Taste'}
TOGETHER = {'Chat', 'Argue', 'Court', 'SitTogether', 'Listen', 'Sing', 'StoryTell', 'ListenStory', 'Visit', 'Mourn', 'Speech', 'HoldCourt',
            'Meeting', 'Mediate', 'Service', 'Bless', 'SitWithOld', 'Shop', 'WatchWork', 'Dance', 'Cheer', 'Procession', 'Clap', 'Wave',
            'Give', 'Point', 'Bow', 'Haggle'}
PLAY = {'Play', 'Swim', 'Snowball', 'Stomp', 'Splash', 'Explore', 'Toddle', 'RunOver', 'JumpAndPoint', 'CopyPose', 'LopsidedDance', 'Search'}
REST = {'SitOut', 'Nap', 'Stretch', 'LookAtGlass', 'Gaze', 'GazeWary', 'PacePlans', 'Shelter', 'WashHands', 'LookUp', 'LookUpWary', 'Watch',
        'Peek', 'Study'}
HOME = {'Sleep', 'Indoors'}

# Fixed order, never cycled (the categorical slots of the reference palette). "Home / asleep" is the neutral background, not a series.
CATS = [('work', 'Work'), ('walk', 'Walking'), ('together', 'Together'), ('eat', 'Eating'), ('play', 'Play'), ('rest', 'Resting'),
        ('story', 'Stories & moments')]
HOME_CAT = ('home', 'Home / asleep')


def cat_of(kind, source):
    if kind in HOME: return 'home'
    if source in ('Scene', 'Reaction'): return 'story'
    if kind in WALK: return 'walk'
    if kind in EAT: return 'eat'
    if kind in TOGETHER: return 'together'
    if kind in PLAY: return 'play'
    if kind in REST: return 'rest'
    return 'work'  # the trades, carries and role rounds (most kinds not listed above)


def phase(h):
    return 'night' if h < 5 or h >= 20 else 'dawn' if h < 7 else 'morning' if h < 11.5 else 'midday' if h < 13.5 else 'afternoon' if h < 17 else 'evening'


# ------------------------------------------------------------------ reading a run
class Run:
    def __init__(self, d, label):
        self.dir = d.rstrip('/\\'); self.label = label
        rows = list(csv.DictReader(open(os.path.join(self.dir, 'activities_fixed.csv'), encoding='utf-8')))
        if not rows: sys.exit(f'{d}: no rows')
        self.scenes = list(csv.DictReader(open(os.path.join(self.dir, 'scenes_fixed.csv'), encoding='utf-8'))) if os.path.exists(os.path.join(self.dir, 'scenes_fixed.csv')) else []
        # View days: a new one starts when the hour wraps through midnight (the probe's own day column lags the wrap).
        by_t = collections.OrderedDict()
        for r in rows: by_t.setdefault(float(r['t']), []).append(r)
        self.ts = list(by_t)
        day, last_h, self.t_day, self.t_hour = 0, None, {}, {}
        for t, rs in by_t.items():
            h = float(rs[0]['hour'])
            if last_h is not None and h < last_h - 12: day += 1
            last_h = h; self.t_day[t] = day; self.t_hour[t] = h
        self.by_t = by_t
        self.people = sorted({r['person'] for r in rows}, key=lambda s: (len(s), s))
        self.real = self.ts[-1]
        self.compute()

    def compute(self):
        S = self.stats = {}
        prev, segs, cur = {}, collections.defaultdict(list), {}
        cat_hour = collections.defaultdict(collections.Counter)  # (day, hour bucket) -> cat -> person-samples
        walk_hour = collections.defaultdict(lambda: [0, 0])     # hour bucket -> [moving, awake]
        pos = []                                                # (x, z, cat) of awake daylight samples
        switches = []                                           # (t, n changes, n changes outside held moments)
        moves = []                                              # (t, h, day, 'from kind -> to kind') outside held moments
        visible = moving = 0; cat_t = collections.Counter(); kind_t = collections.Counter(); src_t = collections.Counter()
        walks_ended = walks_elsewhere = 0
        for t in self.ts:
            h = self.t_hour[t]; day = self.t_day[t]; n = n_free = 0
            for r in self.by_t[t]:
                p = r['person']; c = cat_of(r['kind'], r['source']); key = (r['kind'], r['place'], r['source'])
                daylight = 6 <= h < 20
                if c != 'home' and daylight:
                    visible += 1; cat_t[c] += 1; kind_t[r['kind']] += 1; src_t[r['source']] += 1
                    if r['moving'] == '1': moving += 1
                    b = int(h)
                    walk_hour[b][1] += 1
                    if r['moving'] == '1': walk_hour[b][0] += 1
                    if r['x']: pos.append((float(r['x']), float(r['z']), c))
                if 5 <= h < 21: cat_hour[(day, round(h * 4) / 4)][c] += 1
                q = prev.get(p)
                if q is None or q[0] != key:
                    if q is not None:
                        n += 1
                        if q[0][2] not in ('Scene', 'Reaction') and r['source'] not in ('Scene', 'Reaction'):
                            n_free += 1
                            if 6 <= h < 20: moves.append((t, h, day, f"{q[0][0]} -> {r['kind']}"))
                        if q[0][0] == 'Walk':
                            walks_ended += 1
                            if r['place'] != q[0][1]: walks_elsewhere += 1
                    seg = {'p': p, 't0': t, 't1': t + DT, 'h0': h, 'h1': h, 'day': day, 'kind': r['kind'], 'place': r['place'], 'src': r['source'], 'cat': c}
                    segs[p].append(seg); cur[p] = seg
                else:
                    cur[p]['t1'] = t + DT; cur[p]['h1'] = h
                prev[p] = (key, r)
            if 6 <= h < 20: switches.append((t, n, n_free, h, day))
        npeople = len(self.people)
        S['people'] = npeople
        S['real_s'] = self.real
        S['view_days'] = round(sum(1 for t in self.ts if 6 <= self.t_hour[t] < 20) * DT / max(1, len({self.t_day[t] for t in self.ts})) and len({self.t_day[t] for t in self.ts if 6 <= self.t_hour[t] < 20}), 1)
        S['moving'] = moving / max(1, visible)
        S['walk_kind'] = cat_t['walk'] / max(1, visible)
        S['cats'] = {c: cat_t[c] / max(1, visible) for c, _ in CATS}
        S['sources'] = {k: v / max(1, visible) for k, v in src_t.most_common()}
        S['kinds'] = [(k, v / max(1, visible)) for k, v in kind_t.most_common(20)]
        S['walk_by_hour'] = {h: (m / a if a else 0) for h, (m, a) in sorted(walk_hour.items())}
        # Lockstep: people who change activity within the same real second (4 samples), daylight only, held moments left out.
        win = collections.deque(); bursts = []
        for t, n, nf, h, day in switches:
            win.append((t, nf, h, day))
            while win and win[0][0] <= t - 1.0 + 1e-6: win.popleft()
            bursts.append((t, sum(x[1] for x in win), h, day))
        peaks = []
        for i, (t, c, h, day) in enumerate(bursts):  # local maxima, one per second
            if c and all(c >= bursts[j][1] for j in range(max(0, i - 4), min(len(bursts), i + 5))) and not (peaks and t - peaks[-1][0] < 1.0):
                peaks.append((t, c, h, day))
        S['switch_series'] = [(round(t, 2), n_free, round(h, 2)) for t, _, n_free, h, _ in switches]
        S['lockstep_max'] = max((c for _, c, _, _ in peaks), default=0)
        S['lockstep_max_share'] = S['lockstep_max'] / max(1, npeople)
        days = max(1, len({d for _, _, _, d in bursts}))
        big = [p for p in peaks if p[1] >= 0.2 * npeople]
        S['lockstep_events'] = len(big)
        S['lockstep_per_day'] = len(big) / days
        S['lockstep_top'] = sorted(peaks, key=lambda p: -p[1])[:8]
        # The same move together: people making the same change (sitting -> listening, ...) in the same real second. This is what reads
        # as a driven town; a mix of unrelated changes in one second does not.
        same, i0 = [], 0
        for i, (t, h, day, mv) in enumerate(moves):
            while moves[i0][0] <= t - 1.0 + 1e-6: i0 += 1
            n = sum(1 for j in range(i0, i + 1) if moves[j][3] == mv)
            same.append((n, t, h, day, mv))
        best = {}
        for n, t, h, day, mv in same:  # one entry per (move, second)
            k = (mv, int(t))
            if n > best.get(k, (0,))[0]: best[k] = (n, t, h, day, mv)
        tops = sorted(best.values(), key=lambda x: -x[0])
        S['same_max'] = tops[0][0] if tops else 0
        S['same_events_per_day'] = len([x for x in tops if x[0] >= 5]) / days
        S['same_top'] = [x for x in tops if x[0] >= 3][:10]
        all_segs = [s for p in segs for s in segs[p] if s['cat'] != 'home' and 6 <= s['h0'] < 20]
        S['changes_every_s'] = (sum(1 for t in self.ts if 6 <= self.t_hour[t] < 20) * DT * npeople) / max(1, len(all_segs))
        durs = [s['t1'] - s['t0'] for s in all_segs]
        S['median_stay_s'] = statistics.median(durs) if durs else 0
        S['blink_share'] = sum(1 for x in durs if x <= 3) / max(1, len(durs))
        S['walks_elsewhere'] = walks_elsewhere / max(1, walks_ended)
        S['walks_ended'] = walks_ended
        self.segs = segs; self.cat_hour = cat_hour; self.pos = pos
        # Held moments and scene uses (the scenes log counts CampUse starts).
        final = {}
        for s in self.scenes: final[s['use']] = int(s['count'])
        S['scene_uses'] = sorted(final.items(), key=lambda kv: -kv[1])
        # The day picked for the timeline: the first view day with most of 7-19 h logged.
        cover = collections.Counter(self.t_day[t] for t in self.ts if 7 <= self.t_hour[t] < 19)
        S['timeline_day'] = max(cover, key=lambda d: (cover[d], -d)) if cover else 0


# ------------------------------------------------------------------ verdicts (targets are [est], #993)
TARGETS = [
    # key, title, format, good-if, warn-if, explanation
    ('moving', 'Time on the move', 'pct', lambda v: v <= 0.15, lambda v: v <= 0.22, 'share of awake daylight time spent walking or carrying'),
    ('same_max', 'Most people making the same move at once', 'int', lambda v: v <= 4, lambda v: v <= 7, 'the same change (sitting to listening, play to walking ...) in the same real second, held moments left out'),
    ('same_events_per_day', 'Same-move crowds a day', 'num1', lambda v: v <= 2, lambda v: v <= 5, 'times a view day that 5 or more make the same change in the same second'),
    ('lockstep_max_share', 'Biggest all-at-once switch', 'pct', lambda v: v <= 0.20, lambda v: v <= 0.35, 'most of the town changing anything in the same second (mixed changes count too)'),
    ('changes_every_s', 'Time doing one thing', 'sec', lambda v: v >= 20, lambda v: v >= 12, 'real seconds a person keeps doing one thing, on average, before the next'),
    ('walks_elsewhere', 'Walks that change their mind', 'pct', lambda v: v <= 0.02, lambda v: v <= 0.05, 'walks that end somewhere other than where they were going'),
]


def fmt(v, f):
    if f == 'pct': return f'{v * 100:.0f}%'
    if f == 'sec': return f'{v:.0f} s'
    if f == 'num1': return f'{v:.1f}'
    if f == 'int': return f'{v:d}'
    return str(v)


def verdict(key, v):
    for k, _, _, good, warn, _ in TARGETS:
        if k == key: return 'good' if good(v) else 'warning' if warn(v) else 'serious'
    return 'neutral'


ICON = {'good': '&#10003;', 'warning': '!', 'serious': '&#10005;', 'neutral': ''}
WORD = {'good': 'On target', 'warning': 'Close', 'serious': 'Off target', 'neutral': ''}


# ------------------------------------------------------------------ svg helpers
def esc(s): return html.escape(str(s), quote=True)


def stacked_area(run, W=640, H=240):
    """Share of the awake town in each kind of thing, over the view hours of the timeline day (5-21 h)."""
    day = run.stats['timeline_day']
    keys = sorted(k for k in run.cat_hour if k[0] == day)
    if not keys: return '<p class="note">No daytime logged.</p>'
    pad_l, pad_r, pad_t, pad_b = 36, 118, 8, 26
    x0, x1 = 5.0, 21.0
    X = lambda h: pad_l + (h - x0) / (x1 - x0) * (W - pad_l - pad_r)
    Y = lambda f: pad_t + (1 - f) * (H - pad_t - pad_b)
    order = [c for c, _ in CATS]
    shares = []
    for k in keys:
        cnt = run.cat_hour[k]; awake = sum(v for c, v in cnt.items() if c != 'home')
        shares.append((k[1], [cnt[c] / awake if awake else 0 for c in order], awake))
    out = [f'<svg viewBox="0 0 {W} {H}" class="chart" role="img" aria-label="Share of the awake town by activity over the day">']
    for f in (0, .25, .5, .75, 1):
        out.append(f'<line x1="{pad_l}" x2="{W - pad_r}" y1="{Y(f):.1f}" y2="{Y(f):.1f}" class="grid"/><text x="{pad_l - 6}" y="{Y(f) + 4:.1f}" class="tick" text-anchor="end">{int(f * 100)}%</text>')
    for h in range(6, 21, 2):
        out.append(f'<text x="{X(h):.1f}" y="{H - 8}" class="tick" text-anchor="middle">{h}h</text>')
    base = [0.0] * len(shares)
    label_y = []
    for i, c in enumerate(order):
        top = [base[j] + shares[j][1][i] for j in range(len(shares))]
        pts = [f'{X(shares[j][0]):.1f},{Y(top[j]):.1f}' for j in range(len(shares))] + [f'{X(shares[j][0]):.1f},{Y(base[j]):.1f}' for j in reversed(range(len(shares)))]
        out.append(f'<polygon points="{" ".join(pts)}" class="s-{c} area"/>')
        # direct label at the right edge where the band is thick enough
        mids = [(top[j] + base[j]) / 2 for j in range(len(shares))]
        thick = [top[j] - base[j] for j in range(len(shares))]
        j = len(shares) - 1
        while j > 0 and shares[j][0] > 19.5: j -= 1
        label_y.append((Y(mids[j]), c, sum(thick) / len(thick)))
        base = top
    # labels in the right margin, nudged apart
    placed = []
    for y, c, th in sorted(label_y):
        if th < 0.01: continue
        if placed and y - placed[-1][0] < 12: y = placed[-1][0] + 12
        placed.append((y, c))
    for y, c in placed:
        out.append(f'<rect x="{W - pad_r + 8}" y="{y - 5:.1f}" width="8" height="8" rx="2" class="s-{c}"/><text x="{W - pad_r + 20}" y="{y + 3:.1f}" class="lbl">{esc(dict(CATS)[c])}</text>')
    # hover columns
    for j, (h, sh, awake) in enumerate(shares):
        w = (W - pad_l - pad_r) / max(1, len(shares))
        tip = f'{int(h):02d}:{int(round((h % 1) * 60)):02d} · ' + ' · '.join(f'{dict(CATS)[c]} {sh[i] * 100:.0f}%' for i, c in enumerate(order) if sh[i] >= 0.005)
        out.append(f'<rect x="{X(h) - w / 2:.1f}" y="{pad_t}" width="{w:.1f}" height="{H - pad_t - pad_b}" class="hit" data-tip="{esc(tip)}"/>')
    out.append('</svg>')
    return ''.join(out)


def timeline(run, W=640, row=9):
    """Everyone's day: one row a person, coloured by what they do, over the timeline day's view hours."""
    day = run.stats['timeline_day']
    rows = []
    for p in run.people:
        ss = [s for s in run.segs[p] if s['day'] == day]
        if ss: rows.append((p, ss))
    pad_l, pad_r, pad_t, pad_b = 36, 12, 6, 24
    H = pad_t + pad_b + row * len(rows)
    x0, x1 = 5.0, 21.0
    X = lambda h: pad_l + (max(x0, min(x1, h)) - x0) / (x1 - x0) * (W - pad_l - pad_r)
    out = [f'<svg viewBox="0 0 {W} {H}" class="chart" role="img" aria-label="Every person\'s day as a row of coloured blocks">']
    for h in range(6, 21, 2):
        out.append(f'<line x1="{X(h):.1f}" x2="{X(h):.1f}" y1="{pad_t}" y2="{H - pad_b}" class="grid"/><text x="{X(h):.1f}" y="{H - 8}" class="tick" text-anchor="middle">{h}h</text>')
    for i, (p, ss) in enumerate(rows):
        y = pad_t + i * row
        for s in ss:
            if s['h1'] < x0 or s['h0'] > x1: continue
            xa, xb = X(s['h0']), X(s['h1'] + 0.01)
            if xb - xa < 0.4: continue
            tip = f"person {p} · {int(s['h0']):02d}:{int((s['h0'] % 1) * 60):02d}–{int(s['h1']):02d}:{int((s['h1'] % 1) * 60):02d} · {s['kind']} at {s['place']} ({s['src']}) · {s['t1'] - s['t0']:.0f} s"
            out.append(f'<rect x="{xa:.1f}" y="{y + 1}" width="{max(0.4, xb - xa - 0.5):.1f}" height="{row - 2}" class="s-{s["cat"]}" data-tip="{esc(tip)}"/>')
    out.append('</svg>')
    return ''.join(out)


def switch_chart(run, ymax, W=640, H=170):
    """People changing what they do in each quarter second (held moments left out), over the run's daylight."""
    ser = run.stats['switch_series']
    if not ser: return ''
    pad_l, pad_r, pad_t, pad_b = 36, 12, 8, 26
    t0, t1 = ser[0][0], ser[-1][0]
    X = lambda t: pad_l + (t - t0) / max(1e-6, t1 - t0) * (W - pad_l - pad_r)
    Y = lambda v: pad_t + (1 - v / ymax) * (H - pad_t - pad_b)
    n = run.stats['people']
    out = [f'<svg viewBox="0 0 {W} {H}" class="chart" role="img" aria-label="How many people switch activity at the same moment">']
    for v in range(0, int(ymax) + 1, max(1, int(ymax // 4))):
        out.append(f'<line x1="{pad_l}" x2="{W - pad_r}" y1="{Y(v):.1f}" y2="{Y(v):.1f}" class="grid"/><text x="{pad_l - 6}" y="{Y(v) + 4:.1f}" class="tick" text-anchor="end">{v}</text>')
    thr = 0.2 * n
    out.append(f'<line x1="{pad_l}" x2="{W - pad_r}" y1="{Y(thr):.1f}" y2="{Y(thr):.1f}" class="thr"/><text x="{W - pad_r}" y="{Y(thr) - 4:.1f}" class="lbl" text-anchor="end">a fifth of the town</text>')
    # hour ticks: first sample of each even hour
    seen = set()
    for t, _, h in ser:
        if int(h) % 2 == 0 and (int(h), run.t_day.get(t, 0)) not in seen and abs(h - int(h)) < 0.05:
            seen.add((int(h), run.t_day.get(t, 0)))
            out.append(f'<text x="{X(t):.1f}" y="{H - 8}" class="tick" text-anchor="middle">{int(h)}h</text>')
    # Sum per real second so the bars are readable at this width.
    per = collections.OrderedDict()
    for t, v, h in ser: per.setdefault(int(t), [0, h])[0] += v
    bw = max(1.0, (W - pad_l - pad_r) / max(1, len(per)) - 0.5)
    for s, (v, h) in per.items():
        if not v: continue
        tip = f'{int(h):02d}:{int((h % 1) * 60):02d} view time · {v} people switched in this second'
        out.append(f'<rect x="{X(s):.1f}" y="{Y(min(v, ymax)):.1f}" width="{bw:.1f}" height="{Y(0) - Y(min(v, ymax)):.1f}" rx="1" class="s-walk" data-tip="{esc(tip)}"/>')
    out.append('</svg>')
    return ''.join(out)


def walk_hours(run, W=640, H=170):
    wh = {h: v for h, v in run.stats['walk_by_hour'].items() if 6 <= h < 20}
    if not wh: return ''
    pad_l, pad_r, pad_t, pad_b = 36, 12, 8, 26
    ymax = 0.6
    hs = list(range(6, 20))
    bw = (W - pad_l - pad_r) / len(hs)
    Y = lambda v: pad_t + (1 - min(v, ymax) / ymax) * (H - pad_t - pad_b)
    out = [f'<svg viewBox="0 0 {W} {H}" class="chart" role="img" aria-label="Share of the awake town on the move, by hour">']
    for v in (0, .2, .4, .6):
        out.append(f'<line x1="{pad_l}" x2="{W - pad_r}" y1="{Y(v):.1f}" y2="{Y(v):.1f}" class="grid"/><text x="{pad_l - 6}" y="{Y(v) + 4:.1f}" class="tick" text-anchor="end">{int(v * 100)}%</text>')
    out.append(f'<line x1="{pad_l}" x2="{W - pad_r}" y1="{Y(0.15):.1f}" y2="{Y(0.15):.1f}" class="thr"/><text x="{pad_l + 4}" y="{Y(0.15) - 4:.1f}" class="lbl">target 15%</text>')
    for i, h in enumerate(hs):
        v = wh.get(h, 0); x = pad_l + i * bw + 3
        out.append(f'<path d="M{x:.1f},{Y(0):.1f} V{Y(v) + 4:.1f} q0,-4 4,-4 H{x + bw - 10:.1f} q4,0 4,4 V{Y(0):.1f} Z" class="s-walk" data-tip="{h}–{h + 1}h · {v * 100:.0f}% on the move"/>' if v > 0.02 else
                   f'<rect x="{x:.1f}" y="{Y(v):.1f}" width="{bw - 6:.1f}" height="{Y(0) - Y(v):.1f}" class="s-walk" data-tip="{h}–{h + 1}h · {v * 100:.0f}% on the move"/>')
        if v >= 0.25: out.append(f'<text x="{x + (bw - 6) / 2:.1f}" y="{Y(v) - 4:.1f}" class="lbl" text-anchor="middle">{v * 100:.0f}%</text>')
        out.append(f'<text x="{x + (bw - 6) / 2:.1f}" y="{H - 8}" class="tick" text-anchor="middle">{h}</text>')
    out.append('</svg>')
    return ''.join(out)


def heatmap(run, bounds, W=420, cells=44):
    """Where the awake town spends its daylight time (box coordinates seen from above; darker = more person-time)."""
    (xa, xb, za, zb) = bounds
    H = int(W * (zb - za) / max(1e-6, xb - xa))
    grid = collections.Counter()
    for x, z, c in run.pos:
        i = int((x - xa) / (xb - xa) * cells); j = int((z - za) / (zb - za) * cells * H / W)
        grid[(i, j)] += 1
    if not grid: return ''
    top = max(grid.values())
    ramp = ['#cce3fd', '#9dc8f7', '#6aabf1', '#338ced', '#2370cd', '#1757ac', '#0e3d7e']
    cw = W / cells
    out = [f'<svg viewBox="0 0 {W} {H}" class="chart map" role="img" aria-label="Map of where people spend their day">']
    for (i, j), v in grid.items():
        f = math.log1p(v) / math.log1p(top)
        col = ramp[min(len(ramp) - 1, int(f * len(ramp)))]
        out.append(f'<rect x="{i * cw:.1f}" y="{H - (j + 1) * cw:.1f}" width="{cw - 0.5:.1f}" height="{cw - 0.5:.1f}" fill="{col}" data-tip="{v * DT:.0f} person-seconds here"/>')
    out.append('</svg>')
    return ''.join(out)


def frames_strip(run, hours=(7, 9.5, 12, 15, 17.6, 18.3, 19)):
    """A few frames of the timeline day, at the hours worth looking at. The probe names frames by count; its timing is fixed (2 fps,
    10 fps from 60 to 120 s), so each frame's real time is known."""
    fd = os.path.join(run.dir, 'frames')
    if not os.path.isdir(fd): return ''
    names = sorted(os.listdir(fd))
    times, t = [], 0.0
    for n in names:
        times.append(t)
        t += 0.1 if 60.0 <= t < 120.0 else 0.5
    try:
        from PIL import Image
    except ImportError:
        return ''
    day = run.stats['timeline_day']
    cells = []
    for want in hours:
        best = None
        for ts in run.ts:
            if run.t_day[ts] == day and run.t_hour[ts] >= want: best = ts; break
        if best is None: continue
        k = min(range(len(times)), key=lambda i: abs(times[i] - best))
        im = Image.open(os.path.join(fd, names[k])).convert('RGB')
        w, h = im.size
        im = im.crop((0, int(h * 0.36), w, int(h * 0.74)))  # the box, not the phone's whole screen
        im.thumbnail((240, 240))
        buf = io.BytesIO(); im.save(buf, 'JPEG', quality=70)
        cells.append(f'<figure><img alt="the town at {want}h" src="data:image/jpeg;base64,{base64.b64encode(buf.getvalue()).decode()}"/><figcaption>{int(want):02d}:{int(round((want % 1) * 60)):02d}</figcaption></figure>')
    return '<div class="strip">' + ''.join(cells) + '</div>' if cells else ''


# ------------------------------------------------------------------ the page
CSS = """
.viz-root{color-scheme:light;--surface-1:#fff;--page:#f9f9f9;--text-primary:#191919;--text-secondary:#666;--grid:#e7e7e7;--axis:#c2c2c2;
--s-work:#257de0;--s-walk:#f47230;--s-together:#00b894;--s-eat:#f2a600;--s-play:#ee7fac;--s-rest:#008a17;--s-story:#6a4ce2;--s-home:#d9d9d9;
--good:#0aac23;--warning:#fbb315;--serious:#f18a59;--ring:rgba(11,11,11,.10)}
@media (prefers-color-scheme:dark){:root:where(:not([data-theme="light"])) .viz-root{color-scheme:dark;--surface-1:#191919;--page:#0b0b0b;
--text-primary:#efefef;--text-secondary:#9c9c9c;--grid:#303030;--axis:#474747;--s-work:#338ced;--s-walk:#e76624;--s-together:#00a888;
--s-eat:#d28e05;--s-play:#e24d8b;--s-rest:#0aac23;--s-story:#9887ef;--s-home:#383838;--ring:rgba(255,255,255,.10)}}
:root[data-theme="dark"] .viz-root{color-scheme:dark;--surface-1:#191919;--page:#0b0b0b;--text-primary:#efefef;--text-secondary:#9c9c9c;
--grid:#303030;--axis:#474747;--s-work:#338ced;--s-walk:#e76624;--s-together:#00a888;--s-eat:#d28e05;--s-play:#e24d8b;--s-rest:#0aac23;
--s-story:#9887ef;--s-home:#383838;--ring:rgba(255,255,255,.10)}
body{margin:0}
.viz-root{font-family:system-ui,-apple-system,"Segoe UI",sans-serif;background:var(--page);color:var(--text-primary);padding:24px;min-height:100vh;box-sizing:border-box}
h1{font-size:22px;margin:0 0 4px}h2{font-size:16px;margin:28px 0 4px}p{max-width:72ch;line-height:1.45}
.sub,.note{color:var(--text-secondary);font-size:13px}
.cols{display:grid;grid-template-columns:repeat(var(--n),minmax(0,1fr));gap:16px}
.card{background:var(--surface-1);border:1px solid var(--ring);border-radius:10px;padding:12px 14px}
.card h3{font-size:13px;margin:0 0 6px;color:var(--text-secondary);font-weight:600}
.tiles{display:grid;grid-template-columns:repeat(auto-fit,minmax(190px,1fr));gap:12px;margin-top:12px}
.tile{background:var(--surface-1);border:1px solid var(--ring);border-radius:10px;padding:12px 14px}
.tile .t{font-size:13px;color:var(--text-secondary)}.tile .v{font-size:26px;font-weight:600;margin:4px 0}
.tile .v small{font-size:13px;font-weight:400;color:var(--text-secondary);margin-left:6px}
.tile .why{font-size:12px;color:var(--text-secondary)}
.badge{display:inline-flex;align-items:center;gap:5px;font-size:12px;font-weight:600}
.badge i{display:inline-grid;place-items:center;width:16px;height:16px;border-radius:50%;font-style:normal;font-size:11px;color:#0b0b0b}
.badge.good i{background:var(--good);color:#fff}.badge.warning i{background:var(--warning)}.badge.serious i{background:var(--serious)}
.chart{width:100%;height:auto;display:block}.chart text{font-size:10px}
.tick{fill:var(--text-secondary);font-variant-numeric:tabular-nums}.lbl{fill:var(--text-primary)}
.grid{stroke:var(--grid);stroke-width:1}.thr{stroke:var(--text-secondary);stroke-dasharray:4 3;stroke-width:1}
.area{stroke:var(--surface-1);stroke-width:1}.hit{fill:transparent}.hit:hover{fill:var(--text-primary);fill-opacity:.06}
.s-work{fill:var(--s-work)}.s-walk{fill:var(--s-walk)}.s-together{fill:var(--s-together)}.s-eat{fill:var(--s-eat)}.s-play{fill:var(--s-play)}
.s-rest{fill:var(--s-rest)}.s-story{fill:var(--s-story)}.s-home{fill:var(--s-home)}
.legend{display:flex;flex-wrap:wrap;gap:12px;font-size:12px;color:var(--text-secondary);margin:6px 0}
.legend span{display:inline-flex;align-items:center;gap:5px}.legend b{width:10px;height:10px;border-radius:2px;display:inline-block}
table{border-collapse:collapse;font-size:12px;width:100%}td,th{padding:3px 6px;text-align:left;border-bottom:1px solid var(--grid)}
td.n,th.n{text-align:right;font-variant-numeric:tabular-nums}
.strip{display:flex;gap:8px;overflow-x:auto}.strip figure{margin:0}.strip img{border-radius:6px;display:block}
.strip figcaption{font-size:11px;color:var(--text-secondary);text-align:center}
details{margin-top:8px}summary{cursor:pointer;color:var(--text-secondary);font-size:13px}
#tip{position:fixed;pointer-events:none;background:var(--surface-1);color:var(--text-primary);border:1px solid var(--ring);border-radius:6px;
padding:6px 8px;font-size:12px;box-shadow:0 2px 8px rgba(0,0,0,.15);display:none;max-width:340px;z-index:10}
.map{max-width:420px}
.read{margin-top:14px;line-height:1.5}.read h3{color:var(--text-primary);font-size:15px}.read p,.read li{max-width:90ch}
.chron{font-size:12px;columns:2;padding-left:18px}
"""

JS = """
const tip=document.getElementById('tip');
document.addEventListener('mousemove',e=>{const t=e.target.closest('[data-tip]');if(!t){tip.style.display='none';return}
tip.textContent=t.dataset.tip;tip.style.display='block';const x=Math.min(e.clientX+14,innerWidth-tip.offsetWidth-8);tip.style.left=x+'px';tip.style.top=(e.clientY+14)+'px'});
"""


def legend():
    return '<div class="legend">' + ''.join(f'<span><b style="background:var(--s-{c})"></b>{esc(n)}</span>' for c, n in CATS + [HOME_CAT]) + '</div>'


def tiles(run, before):
    out = ['<div class="tiles">']
    for key, title, f, _, _, why in TARGETS:
        v = run.stats[key]; vd = verdict(key, v)
        delta = ''
        if before is not None:
            b = before.stats[key]
            delta = f'<small>was {fmt(b, f)}</small>'
        out.append(f'<div class="tile"><div class="t">{esc(title)}</div><div class="v">{fmt(v, f)}{delta}</div>'
                   f'<div class="badge {vd}"><i aria-hidden="true">{ICON[vd]}</i>{WORD[vd]}</div><div class="why">{esc(why)}</div></div>')
    out.append('</div>')
    return ''.join(out)


def table(run):
    S = run.stats
    rows = ''.join(f'<tr><td>{esc(dict(CATS)[c])}</td><td class="n">{S["cats"][c] * 100:.1f}%</td></tr>' for c, _ in CATS)
    kinds = ''.join(f'<tr><td>{esc(k)}</td><td class="n">{v * 100:.1f}%</td></tr>' for k, v in S['kinds'])
    top = ''.join(f'<tr><td>{int(h):02d}:{int((h % 1) * 60):02d} (day {d + 1})</td><td class="n">{c}</td><td class="n">{c / S["people"] * 100:.0f}%</td></tr>' for t, c, h, d in S['lockstep_top'])
    src = ', '.join(f'{k} {v * 100:.0f}%' for k, v in S['sources'].items())
    return (f'<div class="cols" style="--n:3"><div><h3>By kind of thing</h3><table><tr><th>Kind</th><th class="n">Share of awake time</th></tr>{rows}</table>'
            f'<p class="note">Who drives it: {esc(src)}. Schedule = the daily routine; Scene = stories and held moments; RoleBeat = a role holder\'s rounds.</p></div>'
            f'<div><h3>Top activities</h3><table><tr><th>Activity</th><th class="n">Share</th></tr>{kinds}</table></div>'
            f'<div><h3>Biggest all-at-once switches</h3><table><tr><th>When (view time)</th><th class="n">People</th><th class="n">Town</th></tr>{top}</table>'
            f'<h3 style="margin-top:10px">Same move together</h3><table><tr><th>When</th><th>Move</th><th class="n">People</th></tr>'
            + ''.join(f'<tr><td>{int(h):02d}:{int((h % 1) * 60):02d} (day {d + 1})</td><td>{esc(mv)}</td><td class="n">{n}</td></tr>' for n, t, h, d, mv in S['same_top'])
            + '</table>'
            f'<p class="note">Median stay {S["median_stay_s"]:.1f} s; {S["blink_share"] * 100:.0f}% of stays last 3 s or less; {S["walks_ended"]} walks ended.</p></div></div>')


def page(runs, title, read_html=''):
    before = runs[0] if len(runs) == 2 else None
    after = runs[-1]
    n = len(runs)
    ymax = max(max((v for _, v, _ in r.stats['switch_series']), default=1) for r in runs)
    ymax = max(ymax, 0.25 * max(r.stats['people'] for r in runs))
    # One map frame for both runs: the same box.
    xs = [p[0] for r in runs for p in r.pos] or [0, 1]; zs = [p[1] for r in runs for p in r.pos] or [0, 1]
    bounds = (min(xs) - 0.05, max(xs) + 0.05, min(zs) - 0.05, max(zs) + 0.05)

    nvs = [narrative.Narrative(r) for r in runs]

    def each(fn, head):
        return f'<div class="cols" style="--n:{n}">' + ''.join(f'<div class="card"><h3>{esc(r.label)}{head(r)}</h3>{fn(r)}</div>' for r in runs) + '</div>'

    S = after.stats
    body = [f'<h1>{esc(title)}</h1>',
            f'<p class="sub">{S["people"]} people watched for {S["real_s"] / 60:.0f} real minutes at the normal clock, no cheats (TownLifeWatch). '
            f'Daylight (6–20 h) only; sleep and time indoors left out of the shares.' + (f' Comparing <b>{esc(before.label)}</b> with <b>{esc(after.label)}</b>.' if before else '') + '</p>',
            tiles(after, before),
            '<p class="note">Targets are estimates for #993 (which way is better), not design rules.</p>',
            '<h2>What the town does over a day</h2><p class="sub">Share of the awake town in each kind of thing, by view hour.</p>', legend(),
            each(stacked_area, lambda r: f' · day {r.stats["timeline_day"] + 1}'),
            '<h2>Everyone\'s day</h2><p class="sub">One row a person. Long calm blocks read as a life; confetti reads as driven. Hover a block for what it is.</p>', legend(),
            each(timeline, lambda r: ''),
            '<h2>Switching all at once</h2><p class="sub">People who change what they do in each second (held moments left out). Spikes over the line are the town moving in lockstep.</p>',
            each(lambda r: switch_chart(r, ymax), lambda r: ''),
            '<h2>Walking, hour by hour</h2><p class="sub">Share of the awake town walking or carrying.</p>',
            each(walk_hours, lambda r: f' · {r.stats["moving"] * 100:.0f}% overall'),
            '<h2>Where the day is spent</h2><p class="sub">The box seen from above; darker = more person-time (log scale).</p>',
            each(lambda r: heatmap(r, bounds), lambda r: ''),
            '<h2>Frames</h2>', each(frames_strip, lambda r: ''),
            narrative.section(runs, nvs, each),
            lenses.section(runs, [lenses.Lenses(r, cat_of, nv.said) for r, nv in zip(runs, nvs)], each, esc),
            '<h2>Numbers</h2>', each(table, lambda r: ''),
            ]
    if read_html: body.insert(2, f'<div class="card read">{read_html}</div>')
    return (f'<!DOCTYPE html><html lang="en"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">'
            f'<title>{esc(title)}</title><meta name="claude:search" content="A report on a watched day of a small simulated town in a glass box: how its people spread their time, how often they move in step, who spends time with whom, what lines they say while doing what. Stat tiles with targets, stacked area and swimlane charts, a heatmap, a relationship circle and frames from the run."><style>{CSS}</style></head><body><div class="viz-root">{"".join(body)}<div id="tip" role="tooltip"></div></div>'
            f'<script>{JS}</script></body></html>')


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument('run'); ap.add_argument('--before'); ap.add_argument('--label', default='after'); ap.add_argument('--before-label', default='before')
    ap.add_argument('--title', default='How the town lives'); ap.add_argument('--out', required=True)
    ap.add_argument('--read', help='an HTML fragment with the written read, shown under the intro')
    a = ap.parse_args()
    runs = ([Run(a.before, a.before_label)] if a.before else []) + [Run(a.run, a.label)]
    read_html = open(a.read, encoding='utf-8').read() if a.read else ''
    open(a.out, 'w', encoding='utf-8').write(page(runs, a.title, read_html))
    for r in runs:
        nv = narrative.Narrative(r)
        lv = lenses.Lenses(r, cat_of, nv.said)
        print(f"[{r.label}] eye: " + '; '.join(f'{k} {v:.2f}' if isinstance(v, float) else f'{k} {v}' for k, v in lv.N.items()))
        print(f"[{r.label}] story: " + '; '.join(f'{k} {v:.2f}' if isinstance(v, float) else f'{k} {v}' for k, v in nv.N.items() if not isinstance(v, list)))
    summary = {r.label: {k: v for k, v in r.stats.items() if k not in ('switch_series', 'kinds', 'scene_uses', 'lockstep_top', 'same_top')} for r in runs}
    open(os.path.splitext(a.out)[0] + '.json', 'w', encoding='utf-8').write(json.dumps(summary, indent=1, default=str))
    for r in runs:
        S = r.stats
        print(f"[{r.label}] people {S['people']}; on the move {S['moving']:.0%}; biggest switch {S['lockstep_max']} ({S['lockstep_max_share']:.0%}); "
              f"lockstep/day {S['lockstep_per_day']:.1f}; same move max {S['same_max']}, crowds/day {S['same_events_per_day']:.1f}; one thing for {S['changes_every_s']:.0f} s; walks elsewhere {S['walks_elsewhere']:.0%}; "
              f"sources {', '.join(f'{k} {v:.0%}' for k, v in S['sources'].items())}")
    print('wrote', a.out)


if __name__ == '__main__':
    main()
