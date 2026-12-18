"""Nightly dev baseline (#818): which tests pass on the dev tip, which fail, and how long each takes.

    python -I Tools/test-baseline.py                 # what the nightly task runs (Tools/nightly-baseline.sh)
    python -I Tools/test-baseline.py --hours 2       # a shorter budget
    python -I Tools/test-baseline.py --only sim      # just the dotnet sim suite (no Editor)
    python -I Tools/test-baseline.py --report        # print the current baseline summary and exit

What it does, in order, stopping cleanly at the time budget or as soon as .agent-editor.lock appears (an agent wants
the Editor: the baseline yields and goes on from the same place the next night):
  1. Checks out origin/dev in its own worktree F:/GameDev-wt/baseline (clean: untracked files there are deleted).
  2. Runs the full dotnet sim suite (all tiers).
  3. Opens a second Editor on that worktree (own log: Editor-baseline.log), runs every EditMode test assembly, then
     PlayMode classes one class per run, least recently baselined first, then quits that Editor.
  4. Merges the results into F:/GameDev-baseline/latest.json: per test {status, duration, date, commit, issue}.
     Tools/run-tests.sh reads it to mark each failure NEW or KNOWN.
  5. For each class that fails on dev, opens (or updates) one issue "Fails on dev: <Class>" (type:bug, Polish),
     because nothing that already fails is allowed to stay failing (user rule 2026-11-25).
  6. Writes F:/GameDev-baseline/report.md (per-class pass/fail and time; the slowest classes first).
"""
import argparse, datetime, glob, json, os, re, subprocess, sys, time

REPO = "F:/GameDev"
WT = os.environ.get("BASELINE_WT", "F:/GameDev-wt/baseline")
DIR = "F:/GameDev-baseline"
LATEST = f"{DIR}/latest.json"
LOCK = f"{REPO}/.agent-editor.lock"
LOGFILE = os.path.join(os.environ.get("LOCALAPPDATA", "C:/Users/User/AppData/Local"), "Unity/Editor/Editor-baseline.log")
BASH = os.environ.get("BASH_EXE", r"C:\Program Files\Git\bin\bash.exe")
OWNER, NAME = "TommasoRibaudo", "aquarium-civ"


def log(msg):
    line = f"{datetime.datetime.now():%Y-%m-%d %H:%M:%S} {msg}"
    print(line, flush=True)
    with open(f"{DIR}/baseline.log", "a", encoding="utf-8") as f:
        f.write(line + "\n")


def sh(cmd, cwd=None, timeout=None, env=None):
    e = dict(os.environ, UNITY_NO_PAGER="1", UNITY_NO_BANNER="1", **(env or {}))
    p = subprocess.run([BASH, "-c", cmd], cwd=cwd, capture_output=True, text=True, timeout=timeout, env=e,
                       encoding="utf-8", errors="replace")
    return p.returncode, (p.stdout or "") + (p.stderr or "")


def load():
    try:
        return json.load(open(LATEST, encoding="utf-8"))
    except Exception:
        return {"tests": {}, "classes": {}}


def save(b):
    tmp = LATEST + ".tmp"
    json.dump(b, open(tmp, "w", encoding="utf-8"), indent=1, sort_keys=True)
    os.replace(tmp, LATEST)


def locked():
    return os.path.exists(LOCK)


MIN_OPEN_GB = float(os.environ.get("BASELINE_MIN_OPEN_GB", "8"))  # free RAM needed to open the second Editor
MIN_RUN_GB = float(os.environ.get("BASELINE_MIN_RUN_GB", "3"))    # below this between classes: yield


def free_gb():
    """Free physical memory in GB (Windows). 2026-11-30: the first baseline's second Editor (3.7 GB) plus pt1b's left
    3.8 GB of 32 free, and Claude Code stopped the run for low memory. None if it can't be read."""
    try:
        import ctypes

        class MS(ctypes.Structure):
            _fields_ = [("dwLength", ctypes.c_ulong), ("dwMemoryLoad", ctypes.c_ulong), ("ullTotalPhys", ctypes.c_ulonglong),
                        ("ullAvailPhys", ctypes.c_ulonglong), ("ullTotalPageFile", ctypes.c_ulonglong),
                        ("ullAvailPageFile", ctypes.c_ulonglong), ("ullTotalVirtual", ctypes.c_ulonglong),
                        ("ullAvailVirtual", ctypes.c_ulonglong), ("ullAvailExtendedVirtual", ctypes.c_ulonglong)]
        m = MS(); m.dwLength = ctypes.sizeof(MS)
        ctypes.windll.kernel32.GlobalMemoryStatusEx(ctypes.byref(m))
        return m.ullAvailPhys / 2 ** 30
    except Exception:
        return None


def checkout():
    if not os.path.isdir(WT):
        rc, out = sh(f"git -C {REPO} worktree add --detach {WT} origin/dev")
        if rc:
            raise SystemExit(f"worktree add failed: {out[-400:]}")
    sh(f"git -C {WT} fetch -q origin dev")
    rc, out = sh(f"git -C {WT} checkout -q --force --detach origin/dev && git -C {WT} clean -fdq -- AquariumCiv/Assets Tools")
    if rc:
        raise SystemExit(f"checkout failed: {out[-400:]}")
    return sh(f"git -C {WT} rev-parse HEAD")[1].strip()


def record(b, name, status, dur, commit, cls, message="", run=None):
    t = b["tests"].setdefault(name, {})
    t.update(status=status, duration=round(float(dur or 0), 2), date=f"{datetime.date.today()}", commit=commit[:10], cls=cls)
    if run:
        t["run"] = run  # the run that covers it: a later run of the same key that no longer has it drops it (prune)
    if status == "Failed":
        t["message"] = " ".join((message or "").split())[:400]  # why it failed, for the report and the issue
    else:
        t.pop("message", None)


def run_sim(b, commit):
    trx = f"{DIR}/sim.trx"
    if os.path.exists(trx):
        os.remove(trx)
    log("sim: full dotnet suite")
    rc, out = sh(f"TRX={trx} bash Tools/sim-tests.sh --all", cwd=WT, timeout=3600)
    import xml.etree.ElementTree as ET
    try:
        r = ET.parse(trx).getroot()
    except Exception:
        log(f"sim: no trx ({out[-300:]})")
        return
    ns = "{http://microsoft.com/schemas/VisualStudio/TeamTest/2010}"
    defs = {d.get("id"): d.find(ns + "TestMethod") for d in r.iter(ns + "UnitTest")}
    n, seen = 0, set()
    for u in r.iter(ns + "UnitTestResult"):
        m = defs.get(u.get("testId"))
        if m is None:
            continue
        h, mi, s = u.get("duration", "0:0:0").split(":")
        st = {"Passed": "Passed", "Failed": "Failed"}.get(u.get("outcome"), "Skipped")
        cls = m.get("className")
        msg = u.find(f"{ns}Output/{ns}ErrorInfo/{ns}Message")
        record(b, f"sim:{cls}.{u.get('testName')}", st, int(h) * 3600 + int(mi) * 60 + float(s), commit, "sim:" + cls.split(".")[-1],
               msg.text if msg is not None else "", run="sim")
        seen.add(f"sim:{cls}.{u.get('testName')}")
        n += 1
    log(f"sim: {n} results, exit {rc}")
    if n:
        prune(b, "sim", seen, legacy=lambda name, t: name.startswith("sim:"))


def editmode_assemblies():
    out = []
    for f in glob.glob(f"{WT}/AquariumCiv/Assets/**/*.asmdef", recursive=True):
        d = json.load(open(f, encoding="utf-8-sig"))
        if d.get("includePlatforms") == ["Editor"] and d["name"].endswith(".Tests"):
            out.append(d["name"])
    return sorted(out)


COMMENTS_AND_STRINGS = re.compile(r'//[^\n]*|/\*.*?\*/|@"(?:""|[^"])*"|\$?"(?:\\.|[^"\\\n])*"|\'(?:\\.|[^\'\\\n])\'', re.S)


def strip_comments(src):
    """C# source with comments, strings and chars blanked (newlines kept). Without it, prose such as
    "// the class doesn't ..." became test classes "doesn", "in", "is" that ran for up to 40 min each (2026-12-04)."""
    return COMMENTS_AND_STRINGS.sub(lambda m: re.sub(r"[^\n]", " ", m.group(0)), src)


def class_body(src, at):
    """The class's text from its declaration (at) to its own closing brace (src has comments and strings blanked, so braces count).
    It used to stop at the next `class` word: SettingsPlayTests declares a FakePhone above its tests, read as no tests, and never ran
    in the baseline after 2026-12-04."""
    i = src.find("{", at)
    if i < 0:
        return src[at:]
    depth = 0
    for j in range(i, len(src)):
        if src[j] == "{":
            depth += 1
        elif src[j] == "}":
            depth -= 1
            if depth == 0:
                return src[at:j]
    return src[at:]


def playmode_classes():
    """Classes with at least one non-[Explicit] test, in the PlayMode assemblies (folders named PlayTests)."""
    out = set()
    for f in glob.glob(f"{WT}/AquariumCiv/Assets/**/PlayTests/**/*.cs", recursive=True):
        src = strip_comments(open(f, encoding="utf-8-sig", errors="replace").read())
        for m in re.finditer(r"((?:\[[^\]]*\]\s*)*)(?:public|internal)?\s*(?:sealed\s+|abstract\s+|static\s+)*(?:partial\s+)?class\s+(\w+)", src):
            attrs, cls = m.group(1), m.group(2)
            if "abstract" in src[m.start():m.end()] or re.search(r"\bExplicit\b", attrs):
                continue
            body = class_body(src, m.end())  # to its own closing brace: a nested helper class above the tests used to end it there
            tests = re.findall(r"((?:\[[^\]]*\]\s*)+)\s*public\s+(?:IEnumerator|void|System\.Collections\.IEnumerator)\s+\w+", body)
            if any(re.search(r"\b(UnityTest|Test|TestCase)\b", a) and not re.search(r"\bExplicit\b", a) for a in tests):
                out.add(cls)
    return sorted(out)


def run_tests(spec, tag, outdir, limit_s):
    env = {"PROJ": f"{WT}/AquariumCiv", "UNITY_PROJECT_PATH": f"{WT}/AquariumCiv", "EDITOR_LOG": LOGFILE,
           "OUT": outdir, "RUN_LIMIT_S": str(limit_s), "STALL_S": "420", "BASELINE": "/nonexistent"}
    rc, out = sh(f'bash Tools/run-tests.sh "{spec}|{tag}" # allow-wait: nightly baseline', cwd=WT, timeout=limit_s + 900, env=env)
    st = f"{outdir}/{tag}.status.json"
    try:
        r = json.load(open(st, encoding="utf-8"))["data"]["result"]
    except Exception:
        return None, rc, out
    return r, rc, out


def editor(action):
    env = {"PROJ": f"{WT}/AquariumCiv", "EDITOR_LOG": LOGFILE}
    if action == "open":
        rc, out = sh("bash Tools/restart-editor.sh", cwd=WT, timeout=3600, env=env)
        log(f"editor open: {out.strip()[-200:]}")
        return rc == 0
    code = "UnityEditor.EditorApplication.Exit(0); return \"bye\";"
    sh(f"unity command script eval --project-path {WT}/AquariumCiv --timeout 30 --code '{code}'", timeout=90)
    log("editor: quit")


def gh(args):
    p = subprocess.run(["gh"] + args, capture_output=True, text=True, encoding="utf-8", errors="replace")
    return p.returncode, (p.stdout or "") + (p.stderr or "")


def prune(b, run, seen, legacy=None):
    """Drops the tests a finished run no longer has (renamed, deleted or made [Explicit]). Without it a test's last failure stayed in
    the report for good: EcoMistViewPlayTests' replaced puddle test and the retired EcoPhonePlaythrough were still 'failing' on
    2026-12-18, days after they were gone (#981). `legacy(name, t)` picks the old entries recorded before runs were stamped."""
    gone = [n for n, t in b["tests"].items() if n not in seen
            and (t.get("run") == run or (t.get("run") is None and legacy is not None and legacy(n, t)))]
    for n in gone:
        del b["tests"][n]
    if gone:
        log(f"{run}: dropped {len(gone)} test(s) no longer run: " + ", ".join(n.split(".")[-1] for n in gone[:10]))


def file_issues(b, commit):
    fails = {}
    for name, t in b["tests"].items():
        if t.get("status") == "Failed" and t.get("commit", "") == commit[:10]:
            fails.setdefault(t["cls"], []).append(name)
    rc, out = gh(["issue", "list", "-R", f"{OWNER}/{NAME}", "--state", "open", "--search", "\"Fails on dev:\" in:title",
                  "--json", "number,title", "--limit", "200"])
    existing = {}
    try:
        for i in json.loads(out):
            m = re.match(r"Fails on dev: (\S+)", i["title"])
            if m:
                existing[m.group(1)] = i["number"]
    except Exception:
        pass
    for cls, names in sorted(fails.items()):
        body = (f"The nightly dev baseline (Tools/test-baseline.py) has {len(names)} failing test(s) in `{cls}` on dev "
                f"{commit[:10]} ({datetime.date.today()}):\n\n" + "\n".join(f"- `{n}`" + (f": {b['tests'][n]['message'][:200]}" if b["tests"][n].get("message") else "")
                                                                    for n in names[:30]) +
                "\n\nNothing that already fails on dev may stay failing (user rule 2026-11-25). Fix the test or the game, "
                "or show it is a flake and fix the flake (docs/tooling.md, \"How to write a PlayMode test\"). "
                "Run it alone and in its batch before closing. Part of #817.")
        if cls in existing:
            num = existing[cls]
            gh(["issue", "comment", str(num), "-R", f"{OWNER}/{NAME}", "--body", "Still failing.\n\n" + body])
        else:
            rc, out = gh(["issue", "create", "-R", f"{OWNER}/{NAME}", "--title", f"Fails on dev: {cls}",
                          "--label", "type:bug", "--milestone", "Polish", "--body", body])
            m = re.search(r"/issues/(\d+)", out)
            num = int(m.group(1)) if m else None
            if num:
                gh(["project", "item-add", "18", "--owner", OWNER, "--url", f"https://github.com/{OWNER}/{NAME}/issues/{num}"])
        log(f"issue for {cls}: #{num}")
        for n in names:
            b["tests"][n]["issue"] = num


def report(b):
    cls = {}
    for name, t in b["tests"].items():
        c = cls.setdefault(t.get("cls", "?"), {"pass": 0, "fail": 0, "time": 0.0, "date": t.get("date", "")})
        if t.get("status") == "Passed":
            c["pass"] += 1
        elif t.get("status") == "Failed":
            c["fail"] += 1
        c["time"] += t.get("duration", 0)
        c["date"] = max(c["date"], t.get("date", ""))
    lines = [f"# Dev test baseline", f"", f"Commit {b.get('commit', '?')[:10]}, updated {b.get('updated', '?')}. "
             f"{sum(c['pass'] for c in cls.values())} passing, {sum(c['fail'] for c in cls.values())} failing tests in {len(cls)} classes.", "",
             "| Class | Pass | Fail | Time (s) | Last run |", "|---|---|---|---|---|"]
    for k, c in sorted(cls.items(), key=lambda x: (-x[1]["fail"], -x[1]["time"])):
        lines.append(f"| {k} | {c['pass']} | {c['fail']} | {c['time']:.0f} | {c['date']} |")
    fails = sorted((t.get("cls", "?"), n, t) for n, t in b["tests"].items() if t.get("status") == "Failed")
    if fails:
        lines += ["", "## Failures", ""]
        for c, n, t in fails:
            lines.append(f"- **{c}** `{n.split('.')[-1]}` ({t.get('date', '')}): {t.get('message') or '(no message recorded)'}")
    open(f"{DIR}/report.md", "w", encoding="utf-8").write("\n".join(lines) + "\n")
    return "\n".join(lines[:4])


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--hours", type=float, default=6.0)
    ap.add_argument("--only", choices=["sim", "unity"])
    ap.add_argument("--report", action="store_true")
    ap.add_argument("--no-issues", action="store_true")
    a = ap.parse_args()
    os.makedirs(DIR, exist_ok=True)
    b = load()
    if a.report:
        print(report(b)); return
    deadline = time.time() + a.hours * 3600
    if locked():
        log("skipped: .agent-editor.lock is held (an agent is working); the baseline runs the next night"); return
    commit = checkout()
    log(f"baseline on dev {commit[:10]}, budget {a.hours} h")
    b["commit"] = commit
    if a.only != "unity":
        run_sim(b, commit); save(b)
    gb = free_gb()
    if a.only != "sim" and gb is not None and gb < MIN_OPEN_GB:
        log(f"only {gb:.1f} GB RAM free (need {MIN_OPEN_GB:.0f}): no second Editor tonight; close idle Editors to let it run")
    elif a.only != "sim" and not locked():
        if not editor("open"):
            log("editor did not open: stopping (see Editor-baseline.log)")
        else:
            outdir = f"{DIR}/runs/{datetime.date.today()}"
            os.makedirs(outdir, exist_ok=True)
            work = [("editmode", asm, "assembly", asm.split(".")[-2].lower() + "-em", f"asm:{asm}") for asm in editmode_assemblies()]
            last = b.setdefault("classes", {})
            pcs = sorted(playmode_classes(), key=lambda c: last.get(c, {}).get("date", ""))
            # a PlayMode class that is gone or all [Explicit] never runs again: its old results leave the baseline (#981)
            live = set(pcs)
            gone = [n for n, t in b["tests"].items() if ".PlayTests." in n and t.get("cls") not in live]
            for n in gone:
                del b["tests"][n]
            if gone:
                log(f"dropped {len(gone)} test(s) of PlayMode classes no longer run: " + ", ".join(sorted({n.split('.')[-2] for n in gone})))
            work += [("playmode", c, "", "pm-" + c, c) for c in pcs]
            for mode, flt, ftype, tag, key in work:
                if time.time() > deadline:
                    log("time budget used up: the rest goes first next night"); break
                if locked():
                    log("an agent took .agent-editor.lock: yielding"); break
                gb = free_gb()
                if gb is not None and gb < MIN_RUN_GB:
                    log(f"only {gb:.1f} GB RAM free: yielding before the machine runs short"); break
                t0 = time.time()
                r, rc, out = run_tests(f"{mode}|{flt}|{ftype}", tag, outdir, 3600 if mode == "editmode" else 1800)
                took = time.time() - t0
                if r is None:
                    log(f"{tag}: no result (exit {rc}): {out.strip()[-200:]}")
                    last[key] = {"date": f"{datetime.datetime.now():%Y-%m-%d %H:%M}", "secs": round(took), "note": "no result"}
                    if rc == 3:  # stalled: restart before the next class
                        editor("open")
                    continue
                seen = set()
                for t in r.get("results", []):
                    full = t.get("FullName", "")
                    cls = full.split("(")[0].split(".")[-2] if "." in full else key  # a partial filter can catch other classes
                    record(b, full, t.get("Status"), t.get("Duration"), commit, cls, t.get("Message", ""), run=key)
                    seen.add(full)
                if seen:
                    prune(b, key, seen, legacy=(lambda name, t, c=flt: t.get("cls") == c) if mode == "playmode" else None)
                s = r.get("summary", {})
                last[key] = {"date": f"{datetime.datetime.now():%Y-%m-%d %H:%M}", "secs": round(took),
                             "passed": s.get("passed"), "failed": s.get("failed")}
                log(f"{tag}: {s} in {took:.0f} s")
                b["updated"] = f"{datetime.datetime.now():%Y-%m-%d %H:%M}"
                save(b)
            editor("quit")
    b["updated"] = f"{datetime.datetime.now():%Y-%m-%d %H:%M}"
    if not a.no_issues:
        file_issues(b, commit)
    save(b)
    log(report(b).replace("\n", " | "))


if __name__ == "__main__":
    main()
