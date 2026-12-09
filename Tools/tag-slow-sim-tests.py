"""Re-tag slow sim tests (#819). Usage:
  TRX=/tmp/sim.trx bash Tools/sim-tests.sh --all
  python -I Tools/tag-slow-sim-tests.py /tmp/sim.trx
Adds [Category("Slow")] to every SimTests method over 0.5 s (summed over its cases). It never removes a tag."""
import sys, re, glob, os, xml.etree.ElementTree as ET
from collections import defaultdict
ns = '{http://microsoft.com/schemas/VisualStudio/TeamTest/2010}'
r = ET.parse(sys.argv[1]).getroot()
defs = {d.get('id'): (d.find(ns + 'TestMethod').get('className'), d.find(ns + 'TestMethod').get('name').split('(')[0]) for d in r.iter(ns + 'UnitTest')}
def sec(s):
    h, m, x = s.split(':'); return int(h) * 3600 + int(m) * 60 + float(x)
agg = defaultdict(float)
for u in r.iter(ns + 'UnitTestResult'): agg[defs[u.get('testId')]] += sec(u.get('duration', '0:0:0'))
slow = [k for k, v in agg.items() if v >= 0.5]
proj = open('Tools/SimTests/SimTests.csproj', encoding='utf-8').read()
files = set()
for inc in re.findall(r'Compile Include="([^"]+)"', proj):
    p = os.path.normpath(os.path.join('Tools/SimTests', inc.replace(chr(92), '/')))
    files.update(glob.glob(p, recursive=True))
src = {f: open(f, encoding='utf-8-sig').read() for f in files if f.endswith('.cs')}
done = 0; miss = []
edits = defaultdict(list)
for cls, meth in slow:
    short = cls.split('.')[-1].split('+')[-1]
    hits = [f for f, t in src.items() if re.search(r'\bclass\s+%s\b' % re.escape(short), t) and re.search(r'\b%s\s*\(' % re.escape(meth), t)]
    if len(hits) != 1: miss.append((cls, meth, len(hits))); continue
    edits[hits[0]].append(meth)
for f, ms in edits.items():
    data = open(f, 'rb').read(); bom = data[:3] == b'\xef\xbb\xbf'
    raw = data.decode('utf-8-sig')
    nl = '\r\n' if '\r\n' in raw else '\n'
    lines = raw.split(nl)
    for m in set(ms):
        idx = [i for i, l in enumerate(lines) if re.search(r'\b(void|IEnumerator|Task)\s+%s\s*\(' % re.escape(m), l)]
        if len(idx) != 1: miss.append((f, m, len(idx))); continue
        i = idx[0]; j = i
        while j > 0 and lines[j - 1].strip().startswith('['): j -= 1
        if 'Category("Slow")' in " ".join(lines[j:i]): continue
        ind = re.match(r'\s*', lines[i]).group(0)
        lines.insert(j, ind + '[Category("Slow")] // #819: over 0.5 s in dotnet SimTests; the fast tier skips it, CI and the nightly run keep it')
        done += 1
    out = nl.join(lines).encode('utf-8')
    open(f, 'wb').write((b'\xef\xbb\xbf' if bom else b'') + out)
print("tagged", done, "files", len(edits)); print("miss", miss)
