"""The measuring lenses of the life report (#1007, spec docs/design/people-and-narrator.md §B9): what the eye sees, not what the plan says.

They read the columns TownLifeWatch writes from #1007 on (activities_fixed.csv: walking, drawn, inframe, and a moment flag that works;
sim.csv; people_start.csv / people_end.csv). On an older run a lens falls back to the plan (moving) and says so, or says it has no data.

    activities_fixed.csv  ...,moment,walking,drawn,inframe   walking/drawn/inframe: the doll as drawn ('' when it isn't out in the box)
    sim.csv               t,day,hour,month,population,housing,food,foodcap,wood,mood,foodlow,crowded,want,stop,homes,fullest  (one row a sim month)
    people_start.csv      key,name,notable,partner,friend,rival,home     (and people_end.csv, the same at the end)

Every lens is a number a build in the people-and-narrator milestone (#997) moves; the spec says which way.
"""
import collections, math, os, random, statistics
import csv

DT = 0.25
NEAR = 0.4          # box units: "within reach" (two dolls side by side, a table, a ring)
DAY = (6.0, 20.0)   # daylight hours the shares count
CROWD = 5           # a cluster this big is a crowd, smaller is a pair or a small group
AUDIENCE = 1.0      # #1011: a listener's named partner is the teller across the ring (the green's ring is 0.36 u round, more with more people)
AUDIENCE_KINDS = ('Listen', 'ListenStory')


def read_csv(d, name):
    p = os.path.join(d, name)
    if not os.path.exists(p): return None
    with open(p, encoding='utf-8') as f: return list(csv.DictReader(f))


def pct(v): return '–' if v is None else f'{v * 100:.0f}%'


class Lenses:
    def __init__(self, run, cat_of, said=None):
        self.run, self.cat_of = run, cat_of
        rows0 = run.by_t[run.ts[0]][0]
        self.body = 'walking' in rows0 and any(r.get('walking') for t in run.ts[:40] for r in run.by_t[t])
        self.has_frame = 'inframe' in rows0
        self.sim = read_csv(run.dir, 'sim.csv')
        self.p0 = {r['key']: r for r in (read_csv(run.dir, 'people_start.csv') or [])}
        self.p1 = {r['key']: r for r in (read_csv(run.dir, 'people_end.csv') or [])}
        self.said = said  # narrative's caption rows (who = person key), or None
        self.N = {}
        self.smooth()
        self.together(); self.tasks(); self.switches(); self.breakups(); self.ties(); self.mouth(); self.troubles(); self.replays(); self.frame()

    # ------------------------------------------------------------------ helpers
    SETTLE = 4  # samples (1 s): the drawn walk flag flickers on the small steps of a row or a stall; a change counts once it holds 1 s

    def smooth(self):
        run = self.run; state = {}; pend = {}
        for t in run.ts:
            for r in run.by_t[t]:
                p = r['person']
                raw = (r.get('walking') == '1') if (self.body and r.get('walking', '') != '') else (r['moving'] == '1')
                cur = state.get(p, raw)
                if raw != cur:
                    n = pend.get(p, 0) + 1; pend[p] = n
                    if n >= self.SETTLE: cur = raw; pend[p] = 0
                else: pend[p] = 0
                state[p] = cur; r['_w'] = cur

    def walking(self, r):
        return r['_w']

    def out(self, r):  # out in the box (not asleep, not indoors, placed)
        return r['kind'] not in ('Sleep', 'Indoors') and r['x'] != ''

    def body_key(self, r):
        # What the eye reads: a body walking somewhere is "walking", whatever the plan says, unless the walking is the work itself (a carry,
        # a round, stepping along a row): then it is still that work.
        if self.walking(r) and (r['kind'] == 'Walk' or self.cat_of(r['kind'], r['source']) != 'work'): return ('Walk', '')
        return (r['kind'], r['place'])

    # ------------------------------------------------------------------ together, by where bodies are
    def together(self):
        run = self.run
        awake = pair = crowd = named = named_far = named_rows = 0
        by_cat = collections.Counter(); cat_t = collections.Counter()
        for t in run.ts:
            h = run.t_hour[t]
            if not (DAY[0] <= h < DAY[1]): continue
            rs = [r for r in run.by_t[t] if self.out(r)]
            pos = {r['person']: (float(r['x']), float(r['z'])) for r in rs}
            still = [r for r in rs if not self.walking(r)]
            # clusters of still people within reach of each other (single link)
            keys = [r['person'] for r in still]; parent = {k: k for k in keys}
            def f(k):
                while parent[k] != k: parent[k] = parent[parent[k]]; k = parent[k]
                return k
            for i in range(len(keys)):
                xi, zi = pos[keys[i]]
                for j in range(i + 1, len(keys)):
                    xj, zj = pos[keys[j]]
                    if abs(xi - xj) < NEAR and abs(zi - zj) < NEAR and math.hypot(xi - xj, zi - zj) < NEAR: parent[f(keys[i])] = f(keys[j])
            size = collections.Counter(f(k) for k in keys)
            for r in rs:
                awake += 1; c = self.cat_of(r['kind'], r['source']); cat_t[c] += 1
                if not self.walking(r):
                    n = size[f(r['person'])]
                    if 2 <= n < CROWD: pair += 1; by_cat[c] += 1
                    elif n >= CROWD: crowd += 1
                if r['partner']:
                    named_rows += 1
                    q = pos.get(r['partner'])
                    reach = AUDIENCE if r['kind'] in AUDIENCE_KINDS else NEAR
                    near = q is not None and math.hypot(q[0] - pos[r['person']][0], q[1] - pos[r['person']][1]) < reach
                    if near and not self.walking(r): named += 1
                    if not near: named_far += 1
        self.N['together_small'] = pair / awake if awake else None
        self.N['together_crowd'] = crowd / awake if awake else None
        self.N['with_named_near'] = named / awake if awake else None
        self.N['named_partner_far'] = named_far / named_rows if named_rows else None
        self.together_by_cat = {c: by_cat[c] / cat_t[c] for c in cat_t if cat_t[c] * DT >= 30}

    # ------------------------------------------------------------------ tasks, as a viewer reads them
    def tasks(self):
        run = self.run; segs = collections.defaultdict(list); prev = {}
        for t in run.ts:
            for r in run.by_t[t]:
                p = r['person']; k = self.body_key(r) + (r['source'] == 'Scene',)
                if prev.get(p) == k: segs[p][-1]['t1'] = t + DT; continue
                prev[p] = k
                segs[p].append({'t0': t, 't1': t + DT, 'h': run.t_hour[t], 'kind': 'Walk' if k[0] == 'Walk' else r['kind'], 'src': r['source'],
                                'cat': 'walk' if k[0] == 'Walk' else self.cat_of(r['kind'], r['source']), 'out': self.out(r)})
        # A task: a walk joins what it leads to; the same category (or one scene) joins; home time is not a task.
        tasks = []; blinks = 0; steps = 0
        for p, ss in segs.items():
            cur = None; mine = []
            for s in ss:
                if s['cat'] == 'home' or not s['out']:
                    if cur: cur['next'] = 'home or indoors'; cur['next_src'] = s['src']; mine.append(cur); cur = None
                    continue
                steps += 1
                if s['kind'] != 'Walk' and s['t1'] - s['t0'] <= 3.0 and s['src'] != 'Scene': blinks += 1
                if cur and (cur['cat'] == 'walk' or s['cat'] == cur['cat']):  # a walk joins what it leads to; the same kind joins
                    if cur['cat'] == 'walk': cur['cat'] = s['cat']; cur['kind'] = s['kind']; cur['src'] = s['src']
                    cur['t1'] = s['t1']; cur['n'] += 1
                    continue
                if cur: mine.append(cur)
                cur = dict(s, n=1)
            if cur: cur['next'] = 'the watch ended'; cur['next_src'] = ''; mine.append(cur)
            for a, b in zip(mine, mine[1:]):  # what came next: the next task (its walk already joined to it), not the walk itself
                if 'next' not in a: a['next'] = b['cat']; a['next_src'] = b['src']
            tasks += mine
        tasks = [x for x in tasks if DAY[0] <= x['h'] < DAY[1]]
        self.task_list = tasks
        L = [x['t1'] - x['t0'] for x in tasks]
        self.N['task_median_s'] = statistics.median(L) if L else None
        self.N['task_mean_s'] = statistics.mean(L) if L else None
        W = [x['t1'] - x['t0'] for x in tasks if x['cat'] == 'work']
        self.N['work_task_median_s'] = statistics.median(W) if W else None
        E = [x['t1'] - x['t0'] for x in tasks if x['kind'] in ('Eat',)]
        self.N['meal_median_s'] = statistics.median(E) if E else None
        self.N['blinks_share'] = blinks / steps if steps else None
        edges = (5, 15, 30, 60, 90, 1e9)
        self.task_hist = collections.Counter(next(i for i, e in enumerate(edges) if l <= e) for l in L)
        self.task_by_cat = {c: statistics.median([x['t1'] - x['t0'] for x in tasks if x['cat'] == c]) for c in {x['cat'] for x in tasks}}
        self.task_ends = collections.Counter(x.get('next', '?') + (f" ({x['next_src']})" if x.get('next_src') else '') for x in tasks)

    # ------------------------------------------------------------------ switches by the body, and the chance floor
    def switches(self):
        run = self.run; prev = {}; ch = []  # (t, hour, person, from, to)
        for t in run.ts:
            for r in run.by_t[t]:
                if r.get('moment') == '1' or r['source'] == 'Scene' or not self.out(r): prev.pop(r['person'], None); continue
                k = self.body_key(r)
                q = prev.get(r['person'])
                if q is not None and q != k: ch.append((t, run.t_hour[t], r['person'], q[0], k[0]))
                prev[r['person']] = k
        n_people = len(run.people)
        sec = collections.Counter(int(c[0]) for c in ch)
        peak = max(sec.values(), default=0)
        # the floor: each change moved to a random moment within its own view hour (same hours, no shared cause)
        span = collections.defaultdict(list)
        for t in run.ts: span[(run.t_day[t], int(run.t_hour[t]))].append(t)
        rnd = random.Random(1007); peaks = []
        for _ in range(40):
            c2 = collections.Counter()
            for c in ch:
                ts = span[(run.t_day[c[0]], int(c[1]))]
                c2[int(rnd.choice(ts))] += 1
            peaks.append(max(c2.values(), default=0))
        floor = statistics.median(peaks) if peaks else 0
        self.N['switch_peak'] = peak; self.N['switch_peak_share'] = peak / n_people if n_people else None
        self.N['switch_floor'] = floor; self.N['switch_above_chance'] = peak - floor
        top = []
        for s, n in sec.most_common(6):
            moves = collections.Counter(f'{c[3]} → {c[4]}' for c in ch if int(c[0]) == s)
            h = next(c[1] for c in ch if int(c[0]) == s)
            top.append((s, h, n, n - floor, ', '.join(f'{k} ×{v}' for k, v in moves.most_common(3))))
        self.switch_top = top

    # ------------------------------------------------------------------ how a crowd breaks up when a big moment ends
    def breakups(self):
        run = self.run; out = []; prev_on = False; members = set()
        rows = [(t, run.by_t[t]) for t in run.ts]
        if not any(r.get('moment') == '1' for _, rs in rows[:: 8] for r in rs): self.N['breakup_s'] = None; self.breakup_list = []; return
        for i, (t, rs) in enumerate(rows):
            on = any(r.get('moment') == '1' for r in rs)
            if on: members = {r['person'] for r in rs if r['source'] == 'Scene'} or members
            if prev_on and not on and members:
                # seconds from the end until each member has left the spot they stood on
                start = {r['person']: (r['x'], r['z']) for r in rows[i - 1][1] if r['person'] in members}
                left = {}
                for t2, rs2 in rows[i:i + 400]:
                    for r in rs2:
                        p = r['person']
                        if p in start and p not in left and (self.walking(r) or (r['x'], r['z']) != start[p]): left[p] = t2 - t
                if left: out.append((run.t_hour[t], len(members), min(left.values()), max(left.values())))
                members = set()
            prev_on = on
        self.breakup_list = out
        self.N['breakup_s'] = statistics.median([o[3] - o[2] for o in out]) if out else None

    # ------------------------------------------------------------------ ties, and whether they are ever seen
    def ties(self):
        if not self.p0: self.N['ties'] = None; self.tie_rows = []; return
        keys = set(self.p0)
        pairs = {}
        for k, p in self.p0.items():
            for kind in ('partner', 'friend', 'rival'):
                o = p.get(kind)
                if o: pairs[tuple(sorted((k, o), key=lambda s: (len(s), s))) + (kind,)] = 0
        dead = sum(1 for (a, b, _) in pairs if a not in keys or b not in keys)
        run = self.run
        for t in run.ts:
            if not (DAY[0] <= run.t_hour[t] < DAY[1]): continue
            pos = {r['person']: r for r in run.by_t[t] if self.out(r) and not self.walking(r)}
            for pr in pairs:
                a, b = pos.get(pr[0]), pos.get(pr[1])
                if a and b and math.hypot(float(a['x']) - float(b['x']), float(a['z']) - float(b['z'])) < NEAR: pairs[pr] += DT
        changed = sum(1 for k in self.p0 if k in self.p1 and any(self.p0[k].get(c) != self.p1[k].get(c) for c in ('partner', 'friend', 'rival')))
        self.N['ties'] = len(pairs); self.N['ties_at_the_dead'] = dead; self.N['ties_changed'] = changed
        self.N['ties_seen'] = sum(1 for v in pairs.values() if v >= 10)
        self.tie_rows = sorted(pairs.items(), key=lambda kv: -kv[1])

    # ------------------------------------------------------------------ the right mouth
    SUBJECTS = (  # (words in the line, what fits the speaker, label). A placeholder until the lines carry their own labels (#1014).
        (('dance', 'round again'), lambda r: r['kind'] in ('Dance',) or r['source'] == 'Scene', 'dancing'),
        (('eat up', 'bread', 'stew', 'loaves', 'soup', 'lean week'), lambda r: r['kind'] in ('Eat', 'Cook', 'Serve', 'Knead'), 'food'),
        (('house', 'elbow', 'feet'), lambda r: r['place'] in ('Home',) and r['kind'] != 'Walk', 'home'),
        (('market', 'stall'), lambda r: r['place'] in ('Market', 'Plaza'), 'the market'),
        (('night watch', 'lantern'), lambda r: r['kind'] in ('NightRound', 'LightLanterns'), 'the watch'),
        (('chair',), lambda r: r['kind'] in ('SitOut', 'Nap', 'Drink', 'SitTogether'), 'resting'),
        (('thank you for the fire',), lambda r: r['source'] == 'Scene', 'the fire'),
    )

    PHASES = ((5, 'Night'), (7, 'Dawn'), (12, 'Morning'), (13, 'Midday'), (17, 'Afternoon'), (20, 'Evening'), (24, 'Night'))

    @classmethod
    def phase(cls, h):
        return next(name for end, name in cls.PHASES if h < end)

    def label_fit(self, labels, r, h):
        """#1014: the line's own labels the log can check (what they do or the moment's step, where, the moment, the time of day,
        the trouble), true of the speaker as logged; None when it has none of them."""
        doing = r.get('step') or r['kind']
        checks = []
        for part in (labels or '').split():
            key, _, val = part.partition(':')
            vals = val.split('|')
            if key == 'doing': checks.append(doing in vals)
            elif key == 'at': checks.append(r['place'] in vals)
            elif key == 'scene': checks.append(bool(r.get('step')) or r['source'] == 'Scene')
            elif key == 'when': checks.append(self.phase(h) in vals)
            elif key == 'trouble' and val == 'FoodLow': checks.append(r['kind'] in ('Gather', 'Shop', 'Eat', 'Carry'))
            elif key == 'trouble' and val == 'Crowded': checks.append(r['place'] == 'Home')
        return all(checks) if checks else None

    def mouth(self):
        if not self.said: self.N['mouth_fit'] = None; self.mouth_rows = []; return
        run = self.run; idx = {}
        for t in run.ts:
            for r in run.by_t[t]: idx[(r['person'], t)] = r
        rows = []
        for s in self.said:
            if s['channel'] != 'caption' or not s['who']: continue
            t = min(run.ts, key=lambda x: abs(x - float(s['t'])))
            r = idx.get((s['who'], t))
            if r is None: continue
            h = float(s['hour']); txt = s['text'].lower()
            subj = next(((lab, fit) for words, fit, lab in self.SUBJECTS if any(w in txt for w in words)), None)
            # #1014: strict fit: the keyword subject (the independent check) and the line's own labels must both hold where they exist
            kw = subj[1](r) if subj else None
            lab = self.label_fit(s.get('labels', ''), r, h)
            fits = None if kw is None and lab is None else (kw is not False) and (lab is not False)
            rows.append({'text': s['text'], 'kind': s.get('line_kind', ''), 'doing': r.get('step') or r['kind'], 'place': r['place'], 'dark': h < 6 or h >= 21,
                         'walking': self.walking(r) and not r.get('step'), 'subject': subj[0] if subj else (s.get('labels') or ''), 'fits': fits,
                         'dance': 'doing:Dance' in (s.get('labels') or '') or 'dance' in txt or 'round again' in txt,
                         'named': not s['who'].startswith('-')})
        self.mouth_rows = rows
        sub = [r for r in rows if r['fits'] is not None]
        self.N['mouth_fit'] = sum(r['fits'] for r in sub) / len(sub) if sub else None
        dance = [r for r in rows if r['dance']]
        self.N['festival_from_dancers'] = sum(r['doing'] == 'Dance' for r in dance) / len(dance) if dance else None
        caps = sorted(float(s['t']) for s in self.said if s['channel'] == 'caption')
        if run.ts:
            mins = int((run.ts[-1] - run.ts[0]) // 60)
            self.N['minutes_without_a_line'] = sum(1 for m in range(mins) if not any(run.ts[0] + 60 * m <= c < run.ts[0] + 60 * (m + 1) for c in caps))
        self.N['said_in_dark'] = sum(r['dark'] for r in rows) / len(rows) if rows else None
        self.N['said_walking'] = sum(r['walking'] for r in rows) / len(rows) if rows else None
        self.N['speakers'] = len({s['who'] for s in self.said if s['channel'] == 'caption' and s['who']})
        self.N['named_speakers'] = len({s['who'] for s in self.said if s['channel'] == 'caption' and s['who'] and not s['who'].startswith('-')})

    # ------------------------------------------------------------------ troubles: true, said, shown
    SOLVED = ('full bowls again', "so quiet i can't sleep", 'reaching for an elbow')

    def troubles(self):
        if self.sim is None: self.N['trouble_months'] = None; self.trouble_rows = []; return
        lean = [r for r in self.sim if r['foodlow'] == '1']; crowded = [r for r in self.sim if r['crowded'] == '1']
        want = [s for s in (self.said or []) if s.get('line_kind') == 'Want']
        texts = collections.Counter(s['text'] for s in want)
        self.N['trouble_months'] = len(self.sim); self.N['months_food_low'] = len(lean); self.N['months_crowded'] = len(crowded)
        self.N['trouble_lines'] = len(want); self.N['trouble_line_repeats'] = sum(v - 1 for v in texts.values())
        # shown: the share of daylight people-time gathering, in lean months and the rest (a first cut; #1013 adds what each trouble changes)
        run = self.run; month_at = []
        for r in self.sim: month_at.append((float(r['t']), r['foodlow'] == '1'))
        def lean_at(t):
            v = False
            for t0, f in month_at:
                if t0 <= t: v = f
            return v
        g = collections.Counter(); n = collections.Counter()
        for t in run.ts:
            if not (DAY[0] <= run.t_hour[t] < DAY[1]): continue
            l = lean_at(t)
            for r in run.by_t[t]:
                if not self.out(r): continue
                n[l] += 1
                if r['kind'] in ('Gather', 'Fish', 'Harvest', 'Stalk'): g[l] += 1
        self.N['gathering_lean'] = g[True] / n[True] if n[True] else None
        self.N['gathering_not_lean'] = g[False] / n[False] if n[False] else None
        # #1013 (B7): said vs shown, lag, contradictions, repeats a visit. A line's trouble by its words; the solved lines are their own.
        crowded_at = []
        for r in self.sim: crowded_at.append((float(r['t']), r['crowded'] == '1' and r['stop'] != 'Full'))
        def state_at(rows, t):
            v = False
            for t0, f in rows:
                if t0 <= t: v = f
            return v
        def case(txt):
            x = txt.lower()
            if any(w in x for w in self.SOLVED): return 'solved'
            if any(w in x for w in ('loaves', 'grain', 'berries', 'lean week', 'soup')): return 'lean'
            if any(w in x for w in ('another hut', 'another house', 'another tent', 'new hut', 'new house', 'new tent', 'elbow', 'feet by now')): return 'crowded'
            return ''
        said_cases = [(float(s['t']), case(s['text']), float(s['hour'])) for s in want]
        self.N['trouble_lines_lean'] = sum(c == 'lean' for _, c, _ in said_cases)
        self.N['trouble_lines_crowded'] = sum(c == 'crowded' for _, c, _ in said_cases)
        self.N['trouble_lines_solved'] = sum(c == 'solved' for _, c, _ in said_cases)
        self.N['trouble_repeats_per_visit'] = max([sum(c == k for _, c, _ in said_cases) for k in ('lean', 'crowded')] + [0])
        self.N['trouble_contradictions'] = sum(1 for t, c, _ in said_cases if (c == 'lean' and not lean_at(t)) or (c == 'crowded' and not state_at(crowded_at, t)))
        self.N['trouble_lines_dark'] = sum(1 for _, c, h in said_cases if c in ('lean', 'crowded') and (h < 6 or h >= 21))
        # lag: from a lean time starting to the first daylight frame someone is out gathering (real seconds)
        onsets, was = [], False
        for t0, f in month_at:
            if f and not was: onsets.append(t0)
            was = f
        lags = []
        for t0 in onsets:
            for t in run.ts:
                if t < t0 or not lean_at(t) or not (DAY[0] <= run.t_hour[t] < DAY[1]): continue
                if any(r['kind'] == 'Gather' and self.out(r) for r in run.by_t[t]): lags.append(t - t0); break
        self.N['trouble_lean_onsets'] = len(onsets)
        self.N['trouble_lag_shown_s'] = min(lags) if lags else None
        lean_said = [t for t, c, _ in said_cases if c == 'lean']
        self.N['trouble_lag_said_s'] = min((t - t0 for t0 in onsets for t in lean_said if t >= t0), default=None)
        self.trouble_rows = self.sim

    # ------------------------------------------------------------------ replayed days
    def replays(self):
        # the planner's day is the probe's day column; a view day whose planner day equals the one before was played twice (#1001)
        run = self.run; per = collections.defaultdict(collections.Counter)
        for t in run.ts:
            if 1 <= run.t_hour[t] < 23: per[run.t_day[t]][run.by_t[t][0]['day']] += 1
        days = [per[d].most_common(1)[0][0] for d in sorted(per)]
        self.N['midnights'] = max(0, len(days) - 1)
        self.N['replayed_days'] = sum(1 for a, b in zip(days, days[1:]) if a == b)

    # ------------------------------------------------------------------ on screen
    def frame(self):
        if not self.has_frame: self.N['in_frame'] = None; return
        run = self.run; n = f = 0; named = collections.Counter(); named_n = collections.Counter()
        for t in run.ts:
            if not (DAY[0] <= run.t_hour[t] < DAY[1]): continue
            for r in run.by_t[t]:
                if not self.out(r) or r.get('inframe', '') == '': continue
                n += 1; f += r['inframe'] == '1'
        self.N['in_frame'] = f / n if n else None


# ====================================================================== the page section
def _row(cells): return '<tr>' + ''.join(f'<td>{c}</td>' for c in cells) + '</tr>'


def _tiles(L):
    N = L.N
    T = [
        ('Together, small groups', pct(N.get('together_small')), 'still, within reach of 1–3 others (daylight, out of doors), by where bodies stand'),
        ('Together, crowds', pct(N.get('together_crowd')), 'still, in a cluster of 5 or more'),
        ('With their named partner', pct(N.get('with_named_near')), 'still and within reach of the person their plan says they are with'),
        ('Named partner out of reach', pct(N.get('named_partner_far')), 'rows whose plan names a partner who is not within reach; a listener’s is the teller, across the ring (aim: near 0)'),
        ('Work task', f"{N['work_task_median_s']:.0f} s" if N.get('work_task_median_s') else '–', 'median, a walk joined to what it leads to (aim 60–90 s)'),
        ('Lunch', f"{N['meal_median_s']:.0f} s" if N.get('meal_median_s') else '–', 'median meal (aim about 30 s)'),
        ('Blinks', pct(N.get('blinks_share')), 'steps of 3 s or less that are not a scene step'),
        ('Biggest switch', f"{N['switch_peak']} people", f"by the body, outside big moments; chance alone gives {N['switch_floor']:.0f}"),
        ('Crowd break-up', f"{N['breakup_s']:.1f} s" if N.get('breakup_s') is not None else '–', 'from the first to the last of a big moment\'s crowd leaving (aim: several seconds, not 0)'),
        ('Ties seen', f"{N.get('ties_seen', '–')} of {N.get('ties', '–')}" if N.get('ties') is not None else '–', 'family, friend and rival pairs together 10 s or more'),
        ('Ties to the dead', str(N.get('ties_at_the_dead', '–')), 'ties that point at someone no longer in the box'),
        ('Right mouth', pct(N.get('mouth_fit')), 'lines with a subject said by someone doing it: the line\'s own labels (#1014) and its keywords (aim 80%)'),
        ('Dance lines by dancers', pct(N.get('festival_from_dancers')), 'lines about the dance said by someone dancing (aim 100%)'),
        ('Minutes with no line', N.get('minutes_without_a_line'), 'whole minutes of the watch with no caption line'),
        ('Said in the dark', pct(N.get('said_in_dark')), 'captions said before 6 or after 21 (aim under 5%)'),
        ('Said walking', pct(N.get('said_walking')), 'captions over a walking body (aim under 5%)'),
        ('Trouble lines', str(N.get('trouble_lines', '–')), f"want lines; {N.get('trouble_line_repeats', '–')} repeats (aim: one per trouble per visit)"),
        ('Troubles said', f"{N.get('trouble_repeats_per_visit', '–')} a visit", f"most lines for one trouble (aim 1); {N.get('trouble_lines_lean', '–')} lean, {N.get('trouble_lines_crowded', '–')} crowded, {N.get('trouble_lines_solved', '–')} solved, {N.get('trouble_lines_dark', '–')} in the dark"),
        ('Lines vs the box', str(N.get('trouble_contradictions', '–')), 'trouble lines said when the box is not in that trouble (aim 0)'),
        ('Trouble lag', f"{N['trouble_lag_shown_s']:.0f} s shown, " + (f"{N['trouble_lag_said_s']:.0f} s said" if N.get('trouble_lag_said_s') is not None else 'not said') if N.get('trouble_lag_shown_s') is not None else '–', f"from a lean time starting to the first gatherer out, and to its line ({N.get('trouble_lean_onsets', '–')} lean starts)"),
        ('Replayed days', f"{N.get('replayed_days', '–')} of {N.get('midnights', '–')}", 'midnights after which the planner rebuilt the same day (aim 0)'),
        ('In frame', pct(N.get('in_frame')), 'share of the out-of-doors people the camera shows'),
    ]
    return '<div class="tiles">' + ''.join(f'<div class="tile"><div class="t">{k}</div><div class="v">{v}</div><div class="why">{d}</div></div>' for k, v, d in T) + '</div>'


def section(runs, lenses, each, esc):
    after = lenses[-1]
    note = '' if after.body else '<p class="note">This run is older than #1007: walking comes from the plan, not the drawn body, and some lenses have no data.</p>'

    def tasks_html(L):
        names = ('≤5 s', '5–15 s', '15–30 s', '30–60 s', '60–90 s', '90 s+')
        tot = sum(L.task_hist.values()) or 1
        bars = ''.join(f'<tr><td>{names[i]}</td><td><div style="background:var(--s-work);height:10px;width:{L.task_hist[i] / tot * 240:.0f}px"></div></td><td>{L.task_hist[i] / tot * 100:.0f}%</td></tr>' for i in range(6))
        cats = ''.join(_row([esc(c), f'{v:.0f} s']) for c, v in sorted(L.task_by_cat.items(), key=lambda kv: -kv[1]))
        ends = ''.join(_row([esc(k), v]) for k, v in L.task_ends.most_common(8))
        return (f'<table>{bars}</table><h4>Median by kind</h4><table>{cats}</table><h4>What came next (why a task ended)</h4><table>{ends}</table>')

    def switch_html(L):
        rows = ''.join(_row([f'{h:05.2f} h', n, f'+{a:.0f}', esc(m)]) for s, h, n, a, m in L.switch_top)
        return f'<table><tr><th>When</th><th>People</th><th>Over chance</th><th>Most common changes</th></tr>{rows}</table>'

    def ties_html(L):
        if not L.tie_rows: return '<p class="note">No people_start.csv in this run.</p>'
        nm = lambda k: esc(L.p0.get(k, {}).get('name', k))
        return '<table><tr><th>Pair</th><th>Tie</th><th>Together</th></tr>' + ''.join(_row([f'{nm(a)} · {nm(b)}', k, f'{v:.0f} s']) for (a, b, k), v in L.tie_rows) + '</table>'

    def mouth_html(L):
        if not L.mouth_rows: return '<p class="note">No caption log in this run.</p>'
        return '<table><tr><th>Line</th><th>About</th><th>Speaker was</th><th>Fits</th></tr>' + ''.join(
            _row([esc(r['text'][:70]), esc(r['subject'] or '–'), esc(r['doing'] + ' · ' + r['place'] + (' · dark' if r['dark'] else '') + (' · walking' if r['walking'] else '')),
                  '–' if r['fits'] is None else ('yes' if r['fits'] else '<b>no</b>')]) for r in L.mouth_rows) + '</table>'

    def trouble_html(L):
        if not L.trouble_rows: return '<p class="note">No sim.csv in this run.</p>'
        head = '<table><tr><th>Month</th><th>Food / cap</th><th>Wood</th><th>People / housing</th><th>Food low</th><th>Crowded</th><th>Wants</th><th>Homes, fullest</th></tr>'
        body = ''.join(_row([r['month'], f"{float(r['food']):.0f} / {float(r['foodcap']):.0f}", f"{float(r['wood']):.0f}", f"{r['population']} / {r['housing']}",
                             'yes' if r['foodlow'] == '1' else '', 'yes' if r['crowded'] == '1' else '', esc(f"{r['want']} {r['stop']}"), f"{r['homes']}, {r['fullest']}"]) for r in L.trouble_rows)
        g = f"<p>Gathering share: {pct(L.N.get('gathering_lean'))} in lean months, {pct(L.N.get('gathering_not_lean'))} in the rest.</p>"
        return head + body + '</table>' + g

    def by_cat_html(L):
        return '<table>' + ''.join(_row([esc(c), pct(v)]) for c, v in sorted(L.together_by_cat.items(), key=lambda kv: -kv[1])) + '</table>'

    pick = lambda fn: (lambda r: fn(lenses[runs.index(r)]))
    return ''.join([
        '<h2 id="measure">What the eye sees (#1007)</h2>',
        '<p class="sub">The measuring lenses of the people-and-narrator work (spec §B9): counted by where bodies stand and what they are drawn doing, not by the plan. Each later build moves some of these numbers; the spec says which way.</p>',
        note, _tiles(after),
        '<h2>Together, by kind of activity</h2><p class="sub">Share of each kind spent still and within reach of 1–3 others.</p>', each(pick(by_cat_html), lambda r: ''),
        '<h2>Tasks as a viewer reads them</h2><p class="sub">A walk joined to what it leads to, the same kind of thing joined. How long they last, and what came next.</p>', each(pick(tasks_html), lambda r: ''),
        '<h2>The biggest switches, against chance</h2><p class="sub">Seconds where the most people change what their body does (big moments left out), with how far each is over what random timing within the hour would give.</p>', each(pick(switch_html), lambda r: ''),
        '<h2>Ties, and whether they are seen</h2>', each(pick(ties_html), lambda r: ''),
        '<h2>The right mouth</h2><p class="sub">Each caption, with what its speaker was doing.</p>', each(pick(mouth_html), lambda r: ''),
        '<h2>Troubles: true, said, shown</h2><p class="sub">The sim\'s state each month of the watch, and what the people did about it.</p>', each(pick(trouble_html), lambda r: ''),
    ])
