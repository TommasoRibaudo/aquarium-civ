"""PreToolUse hook (#820): refuse foreground waiting in Bash/PowerShell.

The 2026-11-30 analysis found 42 h of agent time in foreground sleep/while/until loops, even though CLAUDE.md
forbade them. This makes the rule mechanical. A refused call gets the reason back, so the agent can redo it right.

Refused (foreground only; run_in_background: true is always allowed, except the bare full test run):
  - a loop (while/until/for/do) that sleeps or pings inside, and `timeout N bash -c "while ..."`
  - one sleep of 30 s or more (sleep, Start-Sleep, ping -n, timeout /t)
  - CI watching: gh run watch, gh pr checks --watch
  - test batches: Tools/run-tests.sh, Tools/sim-tests.sh --all/--slow, a full SimTests `dotnet test` without --filter
Refused always: `unity command test run` / `unity test` without a filter (runs everything, blocks the Editor).

Escape hatch for a real need: put `# allow-wait: <reason>` in the command.
A Monitor tool script reaches this hook as a plain Bash call: start it with `# monitor` so it counts as background.
Test: python -I Tools/hooks/no-poll.py --self-test
"""
import json, re, sys

LONG_S = 30
HEREDOC = re.compile(r"<<-?\s*['\"]?(\w+)['\"]?.*?\n\1\b", re.S)
LOOP = re.compile(r"\b(while|until)\b[^\n]*?(;|\n)\s*do\b|\bfor\s+\w+\s+in\b[^\n]*?(;|\n)\s*do\b"
                  r"|\bwhile\s*\(|\bdo\s*\{|\bforeach\s*\(")
RUN_TESTS = re.compile(r"(?:^|[;&|(\s])(?:bash|sh)\s+\S*Tools/run-tests\.sh|(?:^|[;&|]\s*)\S*Tools/run-tests\.sh\s")
UNITY_RUN = re.compile(r"unity\s+(?:command\s+)?test\s+run\b([^;&|\n]*)|unity\s+test\b(?!\s+status)([^;&|\n]*)")


def sleeps(cmd):
    out = []
    for m in re.finditer(r"\bsleep\s+(\d+(?:\.\d+)?)\s*([smh]?)\b", cmd):
        out.append(float(m.group(1)) * {"": 1, "s": 1, "m": 60, "h": 3600}[m.group(2)])
    for m in re.finditer(r"Start-Sleep\s+(?:-(?:s|Seconds)\s+)?(\d+)", cmd, re.I):
        out.append(float(m.group(1)))
    for m in re.finditer(r"Start-Sleep\s+-(?:m|Milliseconds)\s+(\d+)", cmd, re.I):
        out.append(float(m.group(1)) / 1000)
    for m in re.finditer(r"\bping\s+(?:-n|-c)\s+(\d+)", cmd, re.I):
        out.append(float(m.group(1)))
    for m in re.finditer(r"\btimeout(?:\.exe)?\s+/t\s+(\d+)", cmd, re.I):
        out.append(float(m.group(1)))
    return out


def has_wait(cmd):
    return bool(re.search(r"\bsleep\s+\d|Start-Sleep|\bping\s+(-n|-c)\s+\d|timeout(\.exe)?\s+/t", cmd, re.I))


def verdict(tool, inp):
    cmd = inp.get("command") or ""
    if "allow-wait:" in cmd:
        return None
    cmd = HEREDOC.sub("<<HEREDOC", cmd)  # text fed to python/cat through a heredoc is data, not shell
    # The Monitor tool's script reaches this hook as a plain Bash call (tool_name "Bash", only command + description:
    # verified 2026-11-30), so the hook can't tell it from a foreground loop. A Monitor script marks itself with
    # "# monitor" and then counts as background (a Monitor has its own timeout and streams events).
    bg = bool(inp.get("run_in_background")) or tool == "Monitor" or "timeout_ms" in inp or "# monitor" in cmd
    for m in UNITY_RUN.finditer(cmd):
        args = (m.group(1) or "") + (m.group(2) or "")
        if not re.search(r"--filter|--assembly|--category|-f\s|--help|-h\b", args) and "status" not in args:
            return ("A Unity test run with no filter runs every test and blocks the Editor for an hour. "
                    "Filter by assembly, class or category, or use bash Tools/run-tests.sh \"mode|filter|type|tag\".")
    if bg:
        return None
    if LOOP.search(cmd) and has_wait(cmd):
        return ("A foreground poll loop (a loop that sleeps) is not allowed: agents lost 42 h to them. "
                "Start the long thing with run_in_background: true and end your turn (you are notified when it exits), "
                "or use the Monitor tool (put `# monitor` in a Monitor script so this hook lets it through). "
                "One short status check is fine.")
    long = [s for s in sleeps(cmd) if s >= LONG_S]
    if long:
        return (f"A foreground wait of {int(max(long))} s is not allowed. Run the work with run_in_background: true and "
                "end your turn, or use Monitor; for a stalled Unity call follow CLAUDE.md (status, console, dialogs).")
    if re.search(r"\bgh\s+run\s+watch\b|\bgh\s+pr\s+checks\b[^\n]*--watch", cmd):
        return "Watch CI in the background: same command with run_in_background: true, then end your turn."
    if RUN_TESTS.search(cmd):
        return ("Tools/run-tests.sh runs Unity test batches (minutes). Start it with run_in_background: true and end "
                "your turn; you are notified when it ends, and its stall guard stops it if the Editor hangs.")
    if re.search(r"Tools/sim-tests\.sh\s+--(all|slow)", cmd):
        return "The full sim suite takes ~9 min: run it with run_in_background: true, or use the fast tier (no flag)."
    if re.search(r"\bdotnet\s+test\b", cmd) and "SimTests" in cmd and "--filter" not in cmd and "--list-tests" not in cmd:
        return ("A full SimTests run takes ~9 min. Use bash Tools/sim-tests.sh (fast tier, ~1.5 min) or "
                "Tools/sim-tests.sh <NameFilter>, or run --all with run_in_background: true.")
    return None


def self_test():
    deny = [
        ("Bash", {"command": "until grep -q done f; do sleep 5; done"}),
        ("Bash", {"command": "for i in $(seq 1 40); do s=$(unity command test status); sleep 15; done"}),
        ("Bash", {"command": "timeout 175 bash -c \"while [ ! -s f ]; do sleep 5; done\"; cat f"}),
        ("Bash", {"command": "sleep 60; cat x"}),
        ("Bash", {"command": "ping -n 178 127.0.0.1 >/dev/null; grep x f"}),
        ("PowerShell", {"command": "Start-Sleep -Seconds 45"}),
        ("PowerShell", {"command": "while ($true) { Start-Sleep 5 }"}),
        ("Bash", {"command": "gh run watch 123 --exit-status"}),
        ("Bash", {"command": "bash Tools/run-tests.sh \"playmode|ChoiceScenePlayTests||choice\""}),
        ("Bash", {"command": "cd x && PROJ=F:/a STALL_S=600 bash Tools/run-tests.sh \"editmode|A||a\""}),
        ("Bash", {"command": "cd Tools && dotnet test SimTests"}),
        ("Bash", {"command": "unity command test run --mode playmode", "run_in_background": True}),
    ]
    allow = [
        ("Bash", {"command": "sleep 5; unity status"}),
        ("Bash", {"command": "until grep -q done f; do sleep 5; done", "run_in_background": True}),
        ("Bash", {"command": "bash Tools/run-tests.sh \"playmode|X||x\"", "run_in_background": True}),
        ("Bash", {"command": "bash Tools/sim-tests.sh"}),
        ("Bash", {"command": "dotnet test Tools/SimTests --filter FullyQualifiedName~Planner"}),
        ("Bash", {"command": "for f in *.cs; do grep -c Until $f; done"}),
        ("Bash", {"command": "unity command test run --mode playmode --filter X --async_tests true"}),
        ("Bash", {"command": "unity command test status --format json"}),
        ("Bash", {"command": "sleep 120 # allow-wait: user asked for a 2-minute pause"}),
        ("Bash", {"command": "cd Tools && timeout 200 dotnet test AnimBench.Tests"}),
        ("Bash", {"command": "unity test --help | head"}),
        ("Bash", {"command": "python - <<'EOF'\np='Tools/run-tests.sh'\nx='sleep 60'\nEOF\necho ok"}),
        ("Bash", {"command": "grep -n run-tests.sh docs/tooling.md"}),
        ("Monitor", {"command": "while true; do sleep 60; wc -c f; done", "description": "x", "timeout_ms": 1800000}),
        ("Bash", {"command": "while true; do sleep 60; wc -c f; done", "description": "x", "timeout_ms": 1800000}),
        ("Bash", {"command": "# monitor" + chr(10) + "while true; do sleep 60; wc -c f; done", "description": "x"}),
    ]
    bad = [c for c in deny if verdict(*c) is None] + [c for c in allow if verdict(*c) is not None]
    for c in bad:
        print("WRONG:", c, verdict(*c))
    print("self-test", "FAILED" if bad else "ok", len(deny) + len(allow))
    return 1 if bad else 0


def main():
    if len(sys.argv) > 1 and sys.argv[1] == "--self-test":
        sys.exit(self_test())
    try:
        data = json.load(sys.stdin)
    except Exception:
        sys.exit(0)  # never break a session over a hook input problem
    if data.get("tool_name", "") not in ("Bash", "PowerShell", "Monitor"):
        sys.exit(0)
    reason = verdict(data.get("tool_name"), data.get("tool_input") or {})
    if reason:
        print(json.dumps({"hookSpecificOutput": {"hookEventName": "PreToolUse", "permissionDecision": "deny",
                                                 "permissionDecisionReason": "[no-poll hook, #820] " + reason}}))
    sys.exit(0)


if __name__ == "__main__":
    main()
