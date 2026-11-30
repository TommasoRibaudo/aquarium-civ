#!/usr/bin/env bash
# Sim tests without Unity (#819). The default is the FAST tier: every test except [Category("Slow")].
#
#   bash Tools/sim-tests.sh                 # fast tier (~1.5 min of tests); the default after any sim change
#   bash Tools/sim-tests.sh Planner         # only tests whose full name contains "Planner" (slow ones included)
#   bash Tools/sim-tests.sh --all           # everything (~9 min); CI and the nightly baseline run this
#   bash Tools/sim-tests.sh --slow          # only the Slow tier
#
# A test goes Slow when it takes over 0.5 s here (re-tag with Tools/tag-slow-sim-tests.py after a timing run).
# Run it in the background when you go past the fast tier, and never poll it: you are notified when it ends.
# Several agents running the full suite at once took 11.5 min each (2026-11-26): use the fast tier in worktrees.
set -u
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
case "${1:-}" in
  --all)  filter="" ;;
  --slow) filter="TestCategory=Slow" ;;
  "")     filter="TestCategory!=Slow" ;;
  -h|--help) sed -n 2,11p "$0"; exit 0 ;;
  *)      filter="FullyQualifiedName~$1" ;;
esac
args=(test "$ROOT/Tools/SimTests" --nologo -v q)
[ -n "$filter" ] && args+=(--filter "$filter")
if [ -n "${TRX:-}" ]; then args+=(--logger "trx;LogFileName=$(basename "$TRX")" --results-directory "$(dirname "$TRX")"); fi
start=$(date +%s)
dotnet "${args[@]}" 2>&1 | grep -vE '^\s*$|warning (CS|NU|MSB)' | tail -40
rc=${PIPESTATUS[0]}
echo "sim-tests: ${1:-fast tier} exit=$rc in $(( $(date +%s) - start )) s"
exit "$rc"
