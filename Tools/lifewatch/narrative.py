"""The narrative lenses of the life report (#993): what a player watching the box is shown and told, and about whom.

Each lens reads what the run has: activities_fixed.csv always; people.csv, said.csv, moments.csv and chronicle.csv when the probe wrote them
(TownLifeWatch from #993 on). A lens with no data says so instead of guessing.

    people.csv     key,name,stage,job,role,notable,partner,friend,rival
    said.csv       t,day,hour,channel,who,text          channel: caption | peek | card (text read) | mark | symbol (wordless, over a head)
                                                         | line (a tagged log line: choices, held moments; not player text)
                   caption rows carry who as "<speaker>|<line kind>", speaker as PersonRef prints it ("notable 12", "crowd 3")
    moments.csv    t,day,hour,event,kind,who,detail     event: start | end
    chronicle.csv  t,month,kind,text
"""
import collections, csv, html, math, os, statistics

DT = 0.25
SPECIAL_SOURCES = ('Scene', 'Reaction')
READ_CHANNELS = ('caption', 'peek', 'card')


def esc(s): return html.escape(str(s), quote=True)


def read_csv(d, name):
    p = os.path.join(d, name)
    if not os.path.exists(p): return None
    with open(p, encoding='utf-8') as f: return list(csv.DictReader(f))


class Narrative:
    def __init__(self, run):
        self.run = run
        d = run.dir
        self.people = {r['key']: r for r in (read_csv(d, 'people.csv') or [])}
        self.said = read_csv(d, 'said.csv')
        self.marks_over = []
        if self.said is not None:
            all_said = self.said
            for r in all_said:
                r['line_kind'] = ''
                if r['channel'] == 'caption':
                    sp, _, rest = r['who'].partition('|'); lk, _, labels = rest.partition('|')
                    r['line_kind'] = lk; r['labels'] = labels; r['who'] = self.key_of(sp)  # #1014: the line's own labels
            self.marks_over = [r for r in all_said if r['channel'] in ('mark', 'symbol')]
            self.said = [r for r in all_said if r['channel'] in READ_CHANNELS]
        self.moments = read_csv(d, 'moments.csv')
        self.chron = read_csv(d, 'chronicle.csv')
        self.N = {}
        self.ties(); self.lives(); self.attention(); self.text(); self.cast()

    @staticmethod
    def key_of(ref):
        ref = (ref or '').strip()
        if ref.startswith('notable '): return ref[8:]
        if ref.startswith('crowd '):
            try: return str(-(int(ref[6:]) + 1))
            except ValueError: return ''
        return ''

    # ------------------------------------------------------------------ names
    def name(self, key):
        p = self.people.get(str(key))
        if p and p.get('name'): return p['name']
        return f'#{key}' if not str(key).startswith('-') else f'townsfolk {str(key)[1:]}'

    def who_line(self, key):
        p = self.people.get(str(key))
        if not p: return self.name(key)
        bits = [p.get('stage', '').lower(), p.get('job', '').lower() if p.get('job') not in ('', 'None') else '', p.get('role', '').lower() if p.get('role') not in ('', 'None') else '']
        return f"{self.name(key)} ({', '.join(b for b in bits if b)})"

    # ------------------------------------------------------------------ who is with whom
    def ties(self):
        run = self.run; pair = collections.Counter(); alone = collections.Counter(); awake = collections.Counter()
        for t in run.ts:
            h = run.t_hour[t]
            if not (6 <= h < 20): continue
            for r in run.by_t[t]:
                if r['kind'] in ('Sleep', 'Indoors'): continue
                awake[r['person']] += 1
                if r['partner']:
                    a, b = sorted((r['person'], r['partner']), key=lambda s: (len(s), s))
                    pair[(a, b)] += 1
                else: alone[r['person']] += 1
        self.pairs = pair
        with_someone = {p: 1 - alone[p] / awake[p] for p in awake if awake[p]}
        self.N['with_someone'] = statistics.mean(with_someone.values()) if with_someone else 0
        self.N['loners'] = sorted((p for p, v in with_someone.items() if v < 0.05), key=lambda s: (len(s), s))
        self.N['ties'] = len([1 for v in pair.values() if v * DT >= 10])  # pairs together 10 s or more
        self.with_someone = with_someone
        # The named links (people.csv): did friends meet, did couples spend time together, did rivals cross?
        links = []; self.gone_links = []
        days = max(1, len({run.t_day[t] for t in run.ts if 6 <= run.t_hour[t] < 20}))
        seen = set()
        for k, p in self.people.items():
            for rel in ('partner', 'friend', 'rival'):
                o = p.get(rel, '')
                if o in ('', '-1', '0') or o == k: continue
                if o not in self.people: self.gone_links.append((rel, k, o)); continue  # the other one is dead or gone: a tie the box cannot show
                a, b = sorted((k, o), key=lambda s: (len(s), s))
                if (a, b, rel) in seen: continue
                seen.add((a, b, rel))
                links.append((rel, a, b, pair.get((a, b), 0) * DT))
        self.links = links
        for rel in ('partner', 'friend', 'rival'):
            ls = [l for l in links if l[0] == rel]
            self.N[f'{rel}s_met'] = (sum(1 for l in ls if l[3] >= 5) / len(ls)) if ls else None

    # ------------------------------------------------------------------ does each person have a life of their own?
    def lives(self):
        run = self.run; L = {}
        for p in run.people:
            segs = [s for s in run.segs[p] if s['kind'] not in ('Sleep', 'Indoors') and 6 <= s['h0'] < 20]
            if not segs: continue
            tot = sum(s['t1'] - s['t0'] for s in segs)
            kinds = collections.Counter(); places = collections.Counter()
            for s in segs: kinds[s['kind']] += s['t1'] - s['t0']; places[s['place']] += s['t1'] - s['t0']
            main, mt = max(((k, v) for k, v in kinds.items() if k != 'Walk'), key=lambda kv: kv[1], default=('Walk', 0))
            ent = -sum((v / tot) * math.log2(v / tot) for v in kinds.values() if v > 0)
            L[p] = {'main': main, 'main_share': mt / tot, 'kinds': len(kinds), 'places': len(places), 'variety_bits': ent,
                    'story_share': sum(s['t1'] - s['t0'] for s in segs if s['src'] in SPECIAL_SOURCES) / tot}
        # Replay: the same person at the same view hour on two view days, doing the same thing at the same place.
        days = sorted({run.t_day[t] for t in run.ts})
        same = total = 0
        per = collections.defaultdict(lambda: [0, 0])
        if len(days) >= 2:
            at = {}
            for t in run.ts:
                h = run.t_hour[t]
                if not (6 <= h < 20): continue
                hb = round(h * 10) / 10
                for r in run.by_t[t]: at[(run.t_day[t], hb, r['person'])] = (r['kind'], r['place'])
            for (dday, hb, p), v in at.items():
                o = at.get((dday + 1, hb, p))
                if o is None or v[0] in ('Sleep', 'Indoors'): continue
                total += 1; per[p][1] += 1
                if o == v: same += 1; per[p][0] += 1
        self.N['replay'] = same / total if total else None
        for p, (a, b) in per.items():
            if p in L and b: L[p]['replay'] = a / b
        self.lives_ = L
        if L:
            self.N['main_share'] = statistics.mean(v['main_share'] for v in L.values())
            self.N['variety'] = statistics.mean(v['kinds'] for v in L.values())

    # ------------------------------------------------------------------ something worth watching, and the gaps between
    def attention(self):
        run = self.run
        marks = []  # (t, what, label)
        prev_special = set()
        for t in run.ts:
            sp = {r['person'] for r in run.by_t[t] if r['source'] in SPECIAL_SOURCES}
            if sp and not prev_special:
                k = collections.Counter(r['kind'] for r in run.by_t[t] if r['source'] in SPECIAL_SOURCES).most_common(1)[0][0]
                marks.append((t, 'scene', f'{k} ({len(sp)} people)'))
            prev_special = sp
        for s in run.scenes:
            marks.append((float(s['t']), 'use', s['use']))
        if self.moments:
            for m in self.moments:
                if m['event'] == 'start': marks.append((float(m['t']), 'moment', f"{m['kind']} {m.get('detail', '')}".strip()))
        if self.said:
            for s in self.said:
                if s['channel'] in ('caption', 'card'): marks.append((float(s['t']), s['channel'], s['text'][:80]))
        marks.sort()
        self.marks = marks
        # quiet gaps over the daylight of the run
        day_ts = [t for t in run.ts if 6 <= run.t_hour[t] < 20]
        gaps = []
        if day_ts:
            pts = sorted({m[0] for m in marks if day_ts[0] <= m[0] <= day_ts[-1]})
            edges = [day_ts[0]] + pts + [day_ts[-1]]
            for a, b in zip(edges, edges[1:]):
                # a gap over the night does not count: cut it at the daylight samples
                inside = [t for t in day_ts if a <= t <= b]
                if len(inside) >= 2:
                    run_len = 0; start = inside[0]; last = inside[0]
                    for t in inside[1:]:
                        if t - last > 1.0: gaps.append((last - start, start)); start = t
                        last = t
                    gaps.append((last - start, start))
        gaps.sort(reverse=True)
        self.gaps = gaps
        self.N['longest_quiet_s'] = gaps[0][0] if gaps else 0
        on = [t for t in day_ts if any(r['source'] in SPECIAL_SOURCES for r in run.by_t[t])]
        self.N['story_on_screen'] = len(on) / max(1, len(day_ts))
        minutes = len(day_ts) * DT / 60 if day_ts else 1
        self.N['marks_per_min'] = len([m for m in marks if m[1] != 'use']) / minutes
        self.N['uses_per_min'] = len([m for m in marks if m[1] == 'use']) / minutes
        self.minutes = minutes

    # ------------------------------------------------------------------ what the player reads
    def text(self):
        self.top_lines = []; self.by_channel = collections.Counter(); self.mark_kinds = collections.Counter(); self.by_line_kind = collections.Counter()
        if self.said is None:
            self.N['words_per_min'] = None; return
        lines = [s for s in self.said if s['text'].strip()]
        words = sum(len(s['text'].split()) for s in lines)
        mins = max(1e-6, self.run.real / 60)
        self.N['words_per_min'] = words / mins
        self.N['lines_per_min'] = len(lines) / mins
        cnt = collections.Counter(s['text'].strip() for s in lines)
        self.N['distinct_lines'] = len(cnt)
        self.N['repeat_share'] = 1 - len(cnt) / max(1, len(lines))
        self.top_lines = cnt.most_common(12)
        self.by_channel = collections.Counter(s['channel'] for s in lines)
        self.N['marks_per_min_over_heads'] = len(self.marks_over) / mins
        self.mark_kinds = collections.Counter(m['text'] for m in self.marks_over)
        self.by_line_kind = collections.Counter(s['line_kind'] for s in lines if s['channel'] == 'caption')

    # ------------------------------------------------------------------ who the story is about
    def cast(self):
        att = collections.Counter()
        run = self.run
        for t in run.ts:
            for r in run.by_t[t]:
                if r['source'] in SPECIAL_SOURCES: att[r['person']] += DT
        if self.said:
            for s in self.said:
                if s['who'] not in ('', '-1', '0'): att[s['who']] += 2.0  # a line said counts as two seconds in front
        self.attention_by = att
        # #993: who said each caption line, and what they were doing at that moment (the line and the doing should agree)
        self.said_doing = []
        if self.said:
            idx = {}
            for t in run.ts:
                for r in run.by_t[t]: idx[(r['person'], round(t * 4))] = r
            for s in self.said:
                if s['channel'] != 'caption': continue
                a = idx.get((s['who'], round(float(s['t']) * 4)))
                self.said_doing.append((float(s['hour']), s['who'], a['kind'] if a else '', a['place'] if a else '', s['text'], s.get('line_kind', '')))
            n = max(1, len(self.said_doing))
            self.N['said_in_dark'] = sum(1 for h, *_ in self.said_doing if h < 6 or h >= 21) / n
            self.N['said_walking'] = sum(1 for _, _, k, *_ in self.said_doing if k == 'Walk') / n
        vals = sorted(att.values())
        if vals:
            n = len(vals); cum = sum((i + 1) * v for i, v in enumerate(vals))
            self.N['attention_gini'] = (2 * cum) / (n * sum(vals)) - (n + 1) / n
            top = att.most_common(3)
            self.N['top3_share'] = sum(v for _, v in top) / sum(vals)
        else:
            self.N['attention_gini'] = None; self.N['top3_share'] = None


# ====================================================================== rendering
def ties_svg(nv, W=420):
    run = nv.run
    pairs = [(k, v) for k, v in nv.pairs.items() if v * DT >= 5]
    if not pairs: return '<p class="note">Nobody spent 5 s or more doing something with someone else.</p>'
    people = run.people
    n = len(people); R = W / 2 - 46; cx = cy = W / 2
    pos = {p: (cx + R * math.cos(2 * math.pi * i / n - math.pi / 2), cy + R * math.sin(2 * math.pi * i / n - math.pi / 2)) for i, p in enumerate(people)}
    top = max(v for _, v in pairs)
    out = [f'<svg viewBox="0 0 {W} {W}" class="chart map" role="img" aria-label="Who spends time with whom">']
    for (a, b), v in sorted(pairs, key=lambda kv: kv[1]):
        if a not in pos or b not in pos: continue
        w = 0.8 + 4.2 * v / top
        (x1, y1), (x2, y2) = pos[a], pos[b]
        out.append(f'<path d="M{x1:.1f},{y1:.1f} Q{cx:.1f},{cy:.1f} {x2:.1f},{y2:.1f}" fill="none" stroke="var(--s-together)" stroke-opacity="{0.25 + 0.6 * v / top:.2f}" stroke-width="{w:.1f}" data-tip="{esc(nv.name(a))} & {esc(nv.name(b))}: {v * DT:.0f} s together"/>')
    for p, (x, y) in pos.items():
        ws = nv.with_someone.get(p, 0)
        notable = not p.startswith('-')
        out.append(f'<circle cx="{x:.1f}" cy="{y:.1f}" r="{5 if notable else 3.5}" fill="{"var(--s-work)" if notable else "var(--axis)"}" stroke="var(--surface-1)" stroke-width="2" data-tip="{esc(nv.who_line(p))}: with someone {ws * 100:.0f}% of the day"/>')
        if notable:
            ang = math.atan2(y - cy, x - cx)
            lx, ly = cx + (R + 12) * math.cos(ang), cy + (R + 12) * math.sin(ang)
            out.append(f'<text x="{lx:.1f}" y="{ly + 3:.1f}" class="tick" text-anchor="{"start" if math.cos(ang) > 0.2 else "end" if math.cos(ang) < -0.2 else "middle"}">{esc(nv.name(p))[:14]}</text>')
    out.append('</svg>')
    return ''.join(out)


def attention_svg(nv, W=640, H=110):
    run = nv.run
    t0, t1 = run.ts[0], run.ts[-1]
    pad_l, pad_r = 36, 12
    X = lambda t: pad_l + (t - t0) / max(1e-6, t1 - t0) * (W - pad_l - pad_r)
    lanes = [('moment', 'Held moments', 'var(--s-story)'), ('scene', 'Stories on screen', 'var(--s-story)'), ('use', 'Small life uses', 'var(--s-together)'),
             ('caption', 'Captions', 'var(--s-eat)'), ('card', 'Cards', 'var(--s-walk)')]
    lanes = [l for l in lanes if any(m[1] == l[0] for m in nv.marks)] or lanes[1:3]
    lh = 18
    H = 26 + lh * len(lanes)
    out = [f'<svg viewBox="0 0 {W} {H}" class="chart" role="img" aria-label="What there is to watch, over the run">']
    # night shading
    nights = []
    cur = None
    for t in run.ts:
        dark = not (6 <= run.t_hour[t] < 20)
        if dark and cur is None: cur = t
        if not dark and cur is not None: nights.append((cur, t)); cur = None
    if cur is not None: nights.append((cur, t1))
    for a, b in nights:
        out.append(f'<rect x="{X(a):.1f}" y="0" width="{X(b) - X(a):.1f}" height="{H - 22}" fill="var(--s-home)" opacity=".35"><title>night</title></rect>')
    for i, (key, label, col) in enumerate(lanes):
        y = 4 + i * lh
        out.append(f'<text x="{pad_l - 6}" y="{y + 10}" class="tick" text-anchor="end"></text><line x1="{pad_l}" x2="{W - pad_r}" y1="{y + lh / 2:.1f}" y2="{y + lh / 2:.1f}" class="grid"/>')
        out.append(f'<text x="{pad_l + 2}" y="{y + 8}" class="tick">{esc(label)}</text>')
        for t, what, lab in nv.marks:
            if what != key: continue
            out.append(f'<rect x="{X(t) - 1.5:.1f}" y="{y + 7}" width="3" height="{lh - 8}" rx="1" fill="{col}" data-tip="{esc(f"{run.t_hour.get(min(run.ts, key=lambda s: abs(s - t)), 0):.1f} h · {lab}")}"/>')
    # minute ticks
    for m in range(0, int((t1 - t0) / 60) + 1):
        tt = t0 + m * 60
        out.append(f'<text x="{X(tt):.1f}" y="{H - 6}" class="tick" text-anchor="middle">{m}′</text>')
    out.append('</svg>')
    return ''.join(out)


def pct(v): return '' if v is None else f'{v * 100:.0f}%'


def links_table(nv):
    if not nv.people: return '<p class="note">No people log (people.csv) in this run: names, families, friends and rivals are not known.</p>'
    if not nv.links: return '<p class="note">No named couples, friends or rivals in this town.</p>'
    body = ''.join(f'<tr><td>{rel}</td><td>{esc(nv.name(a))} &amp; {esc(nv.name(b))}</td><td class="n">{s:.0f} s</td></tr>' for rel, a, b, s in sorted(nv.links, key=lambda l: (l[0], -l[3])))
    return f'<table><tr><th>Link</th><th>Who</th><th class="n">Together</th></tr>{body}</table>'


def lives_table(nv, limit=40):
    rows = sorted(nv.lives_.items(), key=lambda kv: (kv[0].startswith('-'), -kv[1]['main_share']))
    body = ''.join(
        f'<tr><td>{esc(nv.who_line(p))}</td><td>{esc(v["main"])}</td><td class="n">{v["main_share"] * 100:.0f}%</td><td class="n">{v["kinds"]}</td>'
        f'<td class="n">{v["places"]}</td><td class="n">{v["story_share"] * 100:.0f}%</td><td class="n">{pct(v.get("replay"))}</td></tr>'
        for p, v in rows[:limit])
    return ('<table><tr><th>Person</th><th>Mostly</th><th class="n">of the day</th><th class="n">Things done</th><th class="n">Places</th>'
            '<th class="n">In stories</th><th class="n">Same as yesterday</th></tr>' + body + '</table>')


def lines_table(nv):
    if nv.said is None: return '<p class="note">This run has no text log (said.csv): the probe before #993 did not record bubbles, captions and cards.</p>'
    mk = ', '.join(f'{k} {v}' for k, v in nv.mark_kinds.most_common())
    marks = f'<p class="note">Wordless marks over heads: {len(nv.marks_over)} ({nv.N["marks_per_min_over_heads"]:.1f} a minute){": " + esc(mk) if mk else ""}.</p>'
    if not nv.top_lines: return marks + '<p class="note">No text was shown.</p>'
    body = ''.join(f'<tr><td>{esc(t)}</td><td class="n">{n}</td></tr>' for t, n in nv.top_lines)
    ch = ', '.join(f'{k} {v}' for k, v in nv.by_channel.most_common())
    lk = ', '.join(f'{k or "plain"} {v}' for k, v in nv.by_line_kind.most_common())
    return marks + f'<p class="note">By channel: {esc(ch)}. Caption lines by kind: {esc(lk)}.</p><table><tr><th>Most shown lines</th><th class="n">Times</th></tr>{body}</table>'


def said_doing_table(nv, limit=40):
    if not nv.said_doing: return ''
    body = ''.join(f'<tr><td class="n">{h:05.2f}</td><td>{esc(nv.name(w) if w else "?")}</td><td>{esc(k.lower() or "-")} {("at " + esc(pl.lower())) if pl else ""}</td><td>{esc(t)}</td></tr>'
                   for h, w, k, pl, t, lk in nv.said_doing[:limit])
    return f'<table><tr><th class="n">Hour</th><th>Who said it</th><th>Doing</th><th>The line on the caption</th></tr>{body}</table>'


def cast_table(nv):
    if not nv.attention_by: return '<p class="note">Nobody was the subject of a story in this run.</p>'
    tot = sum(nv.attention_by.values())
    body = ''.join(f'<tr><td>{esc(nv.who_line(p))}</td><td class="n">{v:.0f} s</td><td class="n">{v / tot * 100:.0f}%</td></tr>' for p, v in nv.attention_by.most_common(10))
    return f'<table><tr><th>Who the stories are about</th><th class="n">In front</th><th class="n">Share</th></tr>{body}</table>'


def chronicle_list(nv):
    if not nv.chron: return '<p class="note">No chronicle log in this run.</p>'
    if not nv.chron: return ''
    return '<ul class="chron">' + ''.join(f'<li><b>{esc(c["kind"])}</b> {esc(c["text"])}</li>' for c in nv.chron[:30]) + '</ul>'


NTARGETS = [
    # key, title, fmt, good, warn, why
    ('longest_quiet_s', 'Longest stretch with nothing to notice', 'sec', lambda v: v <= 60, lambda v: v <= 120, 'daylight real seconds with no story, held moment, small life use, caption or card'),
    ('story_on_screen', 'A story in progress on screen', 'pct', lambda v: v >= 0.6, lambda v: v >= 0.3, 'share of daylight with a story, held moment or reaction playing somewhere in the box (visit-loop §6: "always a story in progress")'),
    ('friends_met', 'Friends who met', 'pct', lambda v: v >= 0.8, lambda v: v >= 0.5, 'named friend pairs who did something together in the run (life-in-the-box §6: at least once a day)'),
    ('rivals_met', 'Rivals who crossed', 'pct', lambda v: 0.2 <= v <= 0.8, lambda v: v > 0, 'named rival pairs seen at odds in the run (not every day)'),
    ('said_in_dark', 'Lines said in the dark', 'pct', lambda v: v <= 0.05, lambda v: v <= 0.15, 'caption lines between 21:00 and 6:00, when the town is asleep or going to bed'),
    ('with_someone', 'Time spent with someone', 'pct', lambda v: 0.2 <= v <= 0.6, lambda v: 0.1 <= v <= 0.75, 'share of a person\'s awake day doing something with another person'),
    ('replay', 'Same as yesterday', 'pct', lambda v: v <= 0.25, lambda v: v <= 0.5, 'a person doing the same thing at the same place at the same hour on the next view day'),
    ('top3_share', 'The three most-watched people', 'pct', lambda v: 0.25 <= v <= 0.6, lambda v: 0.15 <= v <= 0.8, 'their share of the time stories and lines are about someone (a cast, not a crowd, not one hero)'),
    ('words_per_min', 'Words to read a minute', 'num0', lambda v: v <= 40, lambda v: v <= 80, 'bubbles, captions and cards (seen, not read: 2026-11-06)'),
    ('repeat_share', 'Lines shown again', 'pct', lambda v: v <= 0.2, lambda v: v <= 0.4, 'shown lines that were shown before in the run'),
]


def nfmt(v, f):
    if v is None: return '–'
    if f == 'pct': return f'{v * 100:.0f}%'
    if f == 'sec': return f'{v:.0f} s'
    if f == 'num0': return f'{v:.0f}'
    return str(v)


def ntiles(nv, before):
    out = ['<div class="tiles">']
    for key, title, f, good, warn, why in NTARGETS:
        v = nv.N.get(key)
        if v is None: vd = 'neutral'
        else: vd = 'good' if good(v) else 'warning' if warn(v) else 'serious'
        delta = ''
        if before is not None and before.N.get(key) is not None: delta = f'<small>was {nfmt(before.N[key], f)}</small>'
        icon = {'good': '&#10003;', 'warning': '!', 'serious': '&#10005;'}.get(vd, ''); word = {'good': 'On target', 'warning': 'Close', 'serious': 'Off target'}.get(vd, '')
        badge = '' if vd == 'neutral' else f'<div class="badge {vd}"><i aria-hidden="true">{icon}</i>{word}</div>'
        note = '' if v is not None else '<div class="why">not logged in this run</div>'
        out.append(f'<div class="tile"><div class="t">{esc(title)}</div><div class="v">{nfmt(v, f)}{delta}</div>{badge}<div class="why">{esc(why)}</div>{note}</div>')
    out.append('</div>')
    return ''.join(out)


def section(runs, narratives, each):
    before = narratives[0] if len(narratives) == 2 else None
    after = narratives[-1]
    return ''.join([
        '<h2 id="story">The story the box tells</h2>',
        '<p class="sub">What a player watching with no input is shown and told, and about whom. Targets are estimates, read with docs/game-design-practices.md and the 2026-11-06 direction (seen, not read; one choice a visit; fewer stories).</p>',
        ntiles(after, before),
        '<h2>What there is to watch</h2><p class="sub">Each mark is something a player might notice: a held moment, a story on screen, a small life use, a caption, a card. Grey = night.</p>',
        each(lambda r: attention_svg(narratives[runs.index(r)]), lambda r: ''),
        '<h2>Who spends time with whom</h2><p class="sub">A line for each pair who did something together (chatting, eating, working side by side); thicker = longer. Blue dots are named people, grey the townsfolk.</p>',
        each(lambda r: ties_svg(narratives[runs.index(r)]) + links_table(narratives[runs.index(r)]), lambda r: f' · with someone {narratives[runs.index(r)].N["with_someone"] * 100:.0f}% of the day'),
        '<h2>Lives</h2><p class="sub">Does each person have a life of their own? What they mostly do, how many things and places their day holds, how much of it is in stories, and how much of today was the same as yesterday.</p>',
        each(lambda r: lives_table(narratives[runs.index(r)]), lambda r: ''),
        '<h2>The cast and the lines</h2>',
        each(lambda r: cast_table(narratives[runs.index(r)]) + lines_table(narratives[runs.index(r)]), lambda r: ''),
        '<h2>Who said it, while doing what</h2><p class="sub">Every caption line in the run, with what its speaker was doing at that moment. A line should fit the doing: the festival lines from the people at the festival, the evening talk in the evening.</p>',
        each(lambda r: said_doing_table(narratives[runs.index(r)]) or '<p class="note">No caption log in this run.</p>', lambda r: f' · said in the dark {pct(narratives[runs.index(r)].N.get("said_in_dark"))}, while walking {pct(narratives[runs.index(r)].N.get("said_walking"))}' if narratives[runs.index(r)].said_doing else ''),
        '<h2>The chronicle while watching</h2>',
        each(lambda r: chronicle_list(narratives[runs.index(r)]), lambda r: ''),
    ])
