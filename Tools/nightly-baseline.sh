#!/usr/bin/env bash
# Entry point for the Windows scheduled task "AquariumCiv nightly baseline" (#818, docs/workflow.md §6).
# Register (once, from Git Bash):  bash Tools/nightly-baseline.sh --register   [--at 03:00]
# Remove:                          schtasks //Delete //TN "AquariumCiv nightly baseline" //F
# By hand: python -I Tools/test-baseline.py --hours 2   (in the background)
set -u
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
if [ "${1:-}" = "--register" ]; then
  at="${3:-03:00}"; [ "${2:-}" = "--at" ] || at="03:00"
  bash_exe='C:\Program Files\Git\bin\bash.exe'
  script="$(cygpath -m "$ROOT")/Tools/nightly-baseline.sh"
  schtasks //Create //F //TN "AquariumCiv nightly baseline" //SC DAILY //ST "$at" //TR "\"$bash_exe\" -lc \"bash '$script'\""
  exit $?
fi
mkdir -p F:/GameDev-baseline
cd "$ROOT" || exit 1
git fetch -q origin dev 2>/dev/null
# Always run the newest baseline script from dev, so a fix there applies the next night without a checkout here.
tmp=$(mktemp -d)
if git show origin/dev:Tools/test-baseline.py > "$tmp/test-baseline.py" 2>/dev/null; then script="$tmp/test-baseline.py"
else script="$ROOT/Tools/test-baseline.py"; fi
python -I "$script" --hours "${BASELINE_HOURS:-6}" >> F:/GameDev-baseline/nightly.out 2>&1
rc=$?
rm -rf "$tmp"
exit $rc
