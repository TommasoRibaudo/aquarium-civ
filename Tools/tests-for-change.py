"""Which tests does this change need? (#822)  Prints ready-to-run commands for the ticket tier.

    python -I Tools/tests-for-change.py              # this branch vs origin/dev, plus uncommitted changes
    python -I Tools/tests-for-change.py --base HEAD~1

How: takes the changed .cs files under AquariumCiv/Assets (tests excluded), collects the types they declare, and finds
the test classes whose source names one of those types (or which changed themselves). Then:
  - sim:      Tools/sim-tests.sh <Class> per sim test class (fast; no Editor)
  - editmode: one run per EditMode test class
  - playmode: one run per PlayMode class, plus the slice smoke (always, for any change under Assets)
A type used by more than BROAD (default 12) PlayMode classes is too broad to pick by: its classes are left to the
nightly baseline and listed as "covered nightly", unless the class itself changed. Explicit shot classes are never
picked: rerun only the shot you changed with Tools/shot.sh.
"""
import argparse, os, re, subprocess, sys
from collections import defaultdict

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
ASSETS = os.path.join(ROOT, "AquariumCiv", "Assets")
BROAD = int(os.environ.get("BROAD", "12"))


def git(*a):
    return subprocess.run(["git", "-C", ROOT] + list(a), capture_output=True, text=True).stdout


def changed(base):
    files = set(git("diff", "--name-only", f"{base}...HEAD").split()) | set(git("diff", "--name-only").split()) \
        | set(git("ls-files", "--others", "--exclude-standard").split())
    return sorted(f for f in files if f.endswith(".cs") and f.startswith("AquariumCiv/Assets/"))


def kind(path):
    p = path.replace("\\", "/")
    if "/PlayTests/" in p:
        return "playmode"
    if "/Tests/" in p:
        return "editmode"
    return None


def classes_in(src):
    return re.findall(r"\b(?:class|struct|enum|interface|record)\s+([A-Z]\w+)", src)


# A class at the file's or the namespace's own level only: tests written after a helper class nested in a test class belong to the outer one
# (2026-12-22: BodyWatch, DollStepWatch and JumpAudit were picked, ran 0 tests, and hid PersonCardPlayTests and ShowMePlayTests).
CLASS_DECL = re.compile(r"^(?: {4}|\t)?(?=\S)(?!//)[^\n(]*?\bclass\s+([A-Z]\w+)", re.M)


def test_classes_in(src):
    """Classes that own test methods: the text from one class declaration to the next holds [Test]/[UnityTest]."""
    decls = list(CLASS_DECL.finditer(src))
    out = []
    for i, m in enumerate(decls):
        seg = src[m.end(): decls[i + 1].start() if i + 1 < len(decls) else len(src)]
        if re.search(r"\[(?:UnityTest|Test|TestCase|TestCaseSource)\b", seg):
            out.append(m.group(1))
    return out


def assembly_of(path):
    d = os.path.dirname(path)
    while d.startswith(ASSETS):
        for n in os.listdir(d):
            if n.endswith(".asmdef"):
                return n[:-7]
        d = os.path.dirname(d)
    return None


def explicit_class(src, cls):
    m = re.search(r"((?:\[[^\]]*\]\s*)*)(?:public|internal)?\s*(?:sealed\s+|static\s+)*(?:partial\s+)?class\s+%s\b" % cls, src)
    return bool(m and re.search(r"\bExplicit\b", m.group(1)))


def sim_test_files():
    proj = open(os.path.join(ROOT, "Tools/SimTests/SimTests.csproj"), encoding="utf-8").read()
    out = set()
    for inc in re.findall(r'Compile Include="([^"]+)"', proj):
        if "Tests" in inc and "**" not in inc:
            out.add(os.path.normpath(os.path.join(ROOT, "Tools/SimTests", inc.replace("\\", "/"))))
    for f in os.listdir(os.path.join(ROOT, "Tools/SimTests")):
        if f.endswith(".cs"):
            out.add(os.path.normpath(os.path.join(ROOT, "Tools/SimTests", f)))
    return out


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--base", default="origin/dev")
    a = ap.parse_args()
    files = changed(a.base)
    if not files:
        print("No C# changes under AquariumCiv/Assets: no Unity tests needed (docs/tools only)."); return
    types, changed_tests = set(), defaultdict(set)
    for f in files:
        full = os.path.join(ROOT, f)
        if not os.path.exists(full):
            continue
        src = open(full, encoding="utf-8-sig", errors="replace").read()
        k = kind(f)
        if k:
            for c in test_classes_in(src):
                if not explicit_class(src, c):
                    changed_tests[k].add(c)
        else:
            types.update(classes_in(src))
    # index test sources
    sims = sim_test_files()
    hits = defaultdict(lambda: defaultdict(set))  # kind -> class -> types
    asm_of = {}
    for dirpath, _, names in os.walk(ASSETS):
        for n in names:
            if not n.endswith(".cs"):
                continue
            p = os.path.join(dirpath, n)
            k = kind(p)
            if not k:
                continue
            src = open(p, encoding="utf-8-sig", errors="replace").read()
            used = {t for t in types if re.search(r"\b%s\b" % re.escape(t), src)}
            if not used:
                continue
            is_sim = os.path.normpath(p) in sims
            for c in test_classes_in(src):
                if explicit_class(src, c):
                    continue
                hits["sim" if is_sim else k][c] |= used
                if k == "editmode":
                    asm_of[c] = assembly_of(p)
    by_type = defaultdict(set)
    for c, ts in hits["playmode"].items():
        for t in ts:
            by_type[t].add(c)
    broad = {t for t, cs in by_type.items() if len(cs) > BROAD}
    pick_pm = sorted(c for c, ts in hits["playmode"].items() if ts - broad) + sorted(changed_tests["playmode"])
    pick_pm = sorted(set(pick_pm))
    nightly = sorted(c for c, ts in hits["playmode"].items() if not (ts - broad) and c not in pick_pm)
    em_classes = set(hits["editmode"]) | changed_tests["editmode"]
    em = sorted({asm_of.get(c) for c in em_classes if asm_of.get(c)})  # EditMode is fast: run whole assemblies
    sim = sorted(hits["sim"])
    print(f"Changed: {len(files)} C# files, {len(types)} types. Broad types (>{BROAD} PlayMode classes): {', '.join(sorted(broad)) or 'none'}")
    print()
    if sim:
        print(f"# sim ({len(sim)} classes, no Editor):")
        print("bash Tools/sim-tests.sh   # fast tier covers them; or by class: " + " ".join(sim[:8]) + (" ..." if len(sim) > 8 else ""))
    pick_pm = [c for c in pick_pm if c != "SlicePlaythroughSmoke"]
    specs = [f'"editmode|{a}|assembly|{a.split(".")[-2].lower()}-em"' for a in em] + \
            [f'"playmode|{c}||{c.lower()[:24]}"' for c in pick_pm]
    specs.append('"playmode|SlicePlaythroughSmoke||smoke"')
    print(f"\n# Unity ticket tier: {len(em)} EditMode + {len(pick_pm)} PlayMode classes + smoke (run_in_background: true):")
    print("bash Tools/run-tests.sh " + " ".join(specs))
    if nightly:
        print(f"\n# covered nightly (only use broad types; run them yourself if your change is about them): {', '.join(nightly)}")


if __name__ == "__main__":
    main()
