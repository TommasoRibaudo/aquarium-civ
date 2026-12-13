#!/usr/bin/env bash
# Batched Unity test runner for an open Editor (docs/tooling.md, 2026-11-04 entries; reshaped by #818).
#
#   bash Tools/run-tests.sh "mode|filter|filter_type|tag" ["mode|filter|filter_type|tag" ...]
#   bash Tools/run-tests.sh "rerun|<tag>"        # only the tests that failed in <tag>'s last run, one run each
#
#   mode        editmode | playmode | rerun
#   filter      partial test name, an assembly name, or a category (one per run: no "|" or "," lists)
#   filter_type empty (name), assembly, or category
#   tag         short name for the output files (defaults to the filter)
#
# Examples:
#   bash Tools/run-tests.sh "editmode|AquariumCiv.Game.Sim.Tests|assembly|sim"
#   bash Tools/run-tests.sh "playmode|TelemetryPlayTests||telemetry" "playmode|SmokePlay|category|smoke"
#   bash Tools/run-tests.sh "rerun|telemetry"
#
# ALWAYS start it with run_in_background: true and end your turn (a hook refuses it in the foreground): you are
# notified when it ends, and the stall guard below wakes you within minutes if the Editor hangs.
#
# Per run: waits for `unity status` = ready, starts `test run --async_tests true`, polls `test status` until it
# has seen `running` and then `completed` (or a status that changed from the one before the run, for a run that
# ends inside the first poll), and prints the summary plus every failed test. Every wait is bounded:
# READY_WAIT_S (default 300 s) for the Editor and RUN_LIMIT_S (default 2400 s) per run.
# EXPLICIT=1 also runs [Explicit] tests (shot classes; prefer Tools/shot.sh for one shot). A filter that matches 0 tests
# gives up after 90 s.
# Stall guard (2026-11-12: a PlayMode run sat "running" for 76 min while the Editor died and restarted under it):
# while a run is "running", the Editor log must grow at least once every STALL_S (default 180 s), and the Editor's
# pid must not change. Either failure stops the WHOLE batch with exit 3 and a STALLED line in summary.txt.
# EditMode runs get STALL_EDIT_S (default 1800 s) instead: an EditMode assembly writes nothing to the log until it ends
# (2026-11-30: Life.Tests was stopped as "stalled" after 420 s while it was still running fine).
# Restart guard (#818: the Editor stopped answering after 167 and 227 reloads): before each run, if this Editor has
# done RELOAD_LIMIT (default 120) domain reloads or its last one took over 20 s, it is restarted first
# (Tools/restart-editor.sh; AUTO_RESTART=0 turns this off). Only do this while you hold .agent-editor.lock.
# Baseline (#818): every failure is marked NEW (passes on dev's nightly baseline, or never ran there: yours to fix)
# or KNOWN (already fails on dev: Tools/test-baseline.py filed an issue for it). BASELINE overrides the file.
# Output: $OUT (default AquariumCiv/Temp/agent/test-runs)/<tag>.status.json, and a line per run in summary.txt.
set -u
export UNITY_NO_PAGER=1 UNITY_NO_BANNER=1
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
PROJ="${PROJ:-F:/GameDev/AquariumCiv}"
export UNITY_PROJECT_PATH="${UNITY_PROJECT_PATH:-$PROJ}"  # two Editors open: every unity call targets PROJ
OUT="${OUT:-$PROJ/Temp/agent/test-runs}"
READY_WAIT_S="${READY_WAIT_S:-300}"
RUN_LIMIT_S="${RUN_LIMIT_S:-2400}"
POLL_S="${POLL_S:-10}"
STALL_S="${STALL_S:-180}"
STALL_EDIT_S="${STALL_EDIT_S:-1800}"  # EditMode assemblies log nothing until they end (Life.Tests: minutes): a longer quiet window
RELOAD_LIMIT="${RELOAD_LIMIT:-120}"
AUTO_RESTART="${AUTO_RESTART:-1}"
BASELINE="${BASELINE:-F:/GameDev-baseline/latest.json}"
LOG="${EDITOR_LOG:-${LOCALAPPDATA:-}/Unity/Editor/Editor.log}"
PY="${PY:-python}"
editor_pid() { timeout 60 unity status --project-path "$PROJ" --format json 2>/dev/null | grep -oE '"pid": *[0-9]+' | head -1 | grep -oE '[0-9]+'; }
log_size() { wc -c < "$LOG" 2>/dev/null || echo 0; }
stalled() { echo "== $1: STALLED ($2) - batch stopped" | tee -a "$OUT/summary.txt"; echo "$st" > "$OUT/$1.status.json"; exit 3; }
mkdir -p "$OUT"

wait_ready() {
  local waited=0
  while [ "$waited" -lt "$READY_WAIT_S" ]; do
    if timeout 60 unity status --project-path "$PROJ" --format json 2>/dev/null | grep -q '"ready"'; then
      sleep 5; return 0
    fi
    sleep 5; waited=$((waited + 5))
  done
  echo "!! Editor not ready after ${READY_WAIT_S}s (run Tools/unity-dialogs/dismiss-dialogs.ps1)"; return 1
}

# Restart guard: count this Editor's domain reloads (the log starts fresh with each Editor) and the last one's time.
maybe_restart() {
  [ "$AUTO_RESTART" = 1 ] || return 0
  local n last
  n=$(grep -a -c "Domain Reload Profiling:" "$LOG" 2>/dev/null || echo 0)
  last=$(grep -a "Domain Reload Profiling:" "$LOG" 2>/dev/null | tail -1 | sed -E 's/.*: *([0-9]+)ms.*/\1/')
  if [ "${n:-0}" -ge "$RELOAD_LIMIT" ] || { [ -n "$last" ] && [ "$last" -gt 20000 ]; }; then
    echo "== restart guard: $n reloads, last ${last:-?} ms -> restarting the Editor first" | tee -a "$OUT/summary.txt"
    PROJ="$PROJ" EDITOR_LOG="${EDITOR_LOG:-}" bash "$ROOT/Tools/restart-editor.sh" 2>&1 | tail -2
  fi
}

state_of() { grep -oiE '"(state|status)": *"[a-z]+"' | head -1 | sed -E 's/.*: *"([a-z]+)"/\1/I'; }

run_one() {
  local mode=$1 filter=$2 ftype=$3 tag=$4
  # 2026-12-13: an unknown filter type ("test") ran nothing, and the summary reported the previous run's results as this one's
  case "$ftype" in ""|testName|assembly|category) ;; *) echo "== $tag: REFUSED: filter type '$ftype' (use testName, assembly, category or leave it empty)" | tee -a "$OUT/summary.txt"; return 1;; esac
  local args=(--mode "$mode" --filter "$filter" --async_tests true)
  [ -n "$ftype" ] && args+=(--filter_type "$ftype")
  [ "${EXPLICIT:-0}" = 1 ] && args+=(--include_explicit true)
  maybe_restart
  mkdir -p "$OUT"   # a restarted Editor wipes Temp/ (2026-12-01: 94 classes "could not start")
  wait_ready || { echo "== $tag: SKIPPED (Editor not ready)" | tee -a "$OUT/summary.txt"; return 1; }
  local before; before=$(timeout 60 unity command test status --format json 2>/dev/null | md5sum | cut -c1-12)
  local started=0
  for attempt in 1 2 3 4 5 6; do   # the Pipeline can be gone ~30 s after a recompile
    if timeout 60 unity command test run "${args[@]}" > "$OUT/$tag.start.txt" 2>&1; then started=1; break; fi
    sleep 10
  done
  [ $started = 1 ] || { echo "== $tag: could not start ($(tail -c 300 "$OUT/$tag.start.txt"))" | tee -a "$OUT/summary.txt"; return 1; }
  local seen=0 st="" s="" t=0
  local pid0; pid0=$(editor_pid)
  local lsz; lsz=$(log_size)
  local lmove=0
  while [ "$t" -lt "$RUN_LIMIT_S" ]; do
    sleep "$POLL_S"; t=$((t + POLL_S))
    st=$(timeout 60 unity command test status --format json 2>/dev/null)
    s=$(echo "$st" | state_of)
    [ "$s" = "running" ] && seen=1
    local pid; pid=$(editor_pid)
    if [ -n "$pid0" ] && [ -n "$pid" ] && [ "$pid" != "$pid0" ]; then stalled "$tag" "Editor restarted: pid $pid0 -> $pid after ${t}s"; fi
    local nsz; nsz=$(log_size)
    if [ "$nsz" != "$lsz" ]; then lsz=$nsz; lmove=$t; fi
    local quiet=$STALL_S; [ "$mode" = editmode ] && quiet=$STALL_EDIT_S
    if [ "$s" = "running" ] && [ $((t - lmove)) -ge "$quiet" ]; then
      stalled "$tag" "Editor log silent for $((t - lmove))s while running; check dialogs: Tools/unity-dialogs/dismiss-dialogs.ps1"
    fi
    if echo "$s" | grep -qiE '^(completed|finished|done)$'; then
      [ $seen = 1 ] && break
      # ended inside the first poll: trust it only once the status differs from the one before the run
      [ "$(echo "$st" | md5sum | cut -c1-12)" != "$before" ] && [ "$t" -ge 20 ] && break
      # still the old "completed" a minute on: the filter most likely matched 0 tests (an [Explicit] class needs EXPLICIT=1)
      if [ "$t" -ge 90 ]; then echo "!! $tag: no run started in 90 s (0 tests matched? [Explicit] needs EXPLICIT=1)"; break; fi
    fi
  done
  echo "$st" > "$OUT/$tag.status.json"; echo "$mode" > "$OUT/$tag.mode"
  if [ "$t" -ge "$RUN_LIMIT_S" ]; then stalled "$tag" "still '$s' after ${RUN_LIMIT_S}s"; fi
  "$PY" -I - "$OUT/$tag.status.json" "$tag" "$BASELINE" "$filter" "$ftype" <<'PY' | tee -a "$OUT/summary.txt"
import json, os, sys, time
path, tag, base = sys.argv[1], sys.argv[2], sys.argv[3]
filt, ftype = (sys.argv[4] if len(sys.argv) > 4 else ""), (sys.argv[5] if len(sys.argv) > 5 else "")
try:
    r = json.load(open(path, encoding="utf-8"))["data"]["result"]
except Exception as e:
    print(f"== {tag}: unreadable status ({e})"); sys.exit()
known = {}
note = "no dev baseline yet (Tools/test-baseline.py)"
try:
    b = json.load(open(base, encoding="utf-8"))
    known = b.get("tests", {})
    note = f"baseline {b.get('commit', '?')[:8]}, {(time.time() - os.path.getmtime(base)) / 3600:.0f} h old"
except Exception:
    pass
s = r.get("summary", {})
dur = r.get("duration")
# 2026-12-13: these results must be the ones asked for: a name filter appears in every test's name
names = [t.get("FullName", "") for t in r.get("results", [])]
if filt and ftype in ("", "testName") and names:  # an assembly's tests carry other namespaces (Shaping.Tests holds View.Shaping...)
    keys = [k.strip() for k in filt.replace("|", ";").split(";") if k.strip()]
    stray = [n for n in names if not any(k in n for k in keys)]
    if stray:
        print(f"== {tag}: WRONG RESULTS: {len(stray)} of {len(names)} tests don't match '{filt}' (e.g. {stray[0]}): stale or misfiltered, not this run"); sys.exit()
print(f"== {tag}: {r.get('status')} {s}" + (f" in {float(dur):.0f} s" if dur else ""))
new = 0
for t in r.get("results", []):
    if t.get("Status") == "Failed":
        name = t.get("FullName") or ""
        prev = known.get(name, {}).get("status")
        mark = "KNOWN" if prev == "Failed" else "NEW"
        new += mark == "NEW"
        msg = (t.get("Message") or "")[:300].replace("\n", " ")
        extra = f" (issue #{known[name]['issue']})" if mark == "KNOWN" and known[name].get("issue") else ""
        print(f"  FAIL[{mark}] {name}{extra} :: {msg}")
if s.get("failed"):
    print(f"  -> {new} NEW, {s.get('failed', 0) - new} KNOWN ({note}). NEW failures are this change's to fix;"
          f" rerun only them with: bash Tools/run-tests.sh \"rerun|{tag}\"")
PY
}

# "rerun|<tag>": one run per test that failed in <tag>'s last status file, tagged <tag>.r1, <tag>.r2, ...
rerun_failed() {
  local tag=$1 i=0
  local names; names=$("$PY" -I -c "
import json,sys
r=json.load(open(sys.argv[1],encoding='utf-8'))['data']['result']
for t in r.get('results',[]):
    if t.get('Status')=='Failed': print(t['FullName'].split('(')[0])
" "$OUT/$tag.status.json" 2>/dev/null | sort -u)
  [ -n "$names" ] || { echo "== rerun $tag: nothing failed (or no $OUT/$tag.status.json)"; return 0; }
  local mode; mode=$(cat "$OUT/$tag.mode" 2>/dev/null)
  while IFS= read -r n; do
    i=$((i + 1))
    run_one "${mode:-playmode}" "$n" "" "$tag.r$i"
  done <<< "$names"
}

[ $# -gt 0 ] || { sed -n 2,33p "$0"; exit 2; }
for spec in "$@"; do
  IFS='|' read -r mode filter ftype tag <<< "$spec"
  if [ "$mode" = rerun ]; then rerun_failed "$filter"; continue; fi
  run_one "$mode" "$filter" "${ftype:-}" "${tag:-$filter}"
done
echo ALL-DONE
