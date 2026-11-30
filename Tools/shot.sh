#!/usr/bin/env bash
# Run ONE shot / recording / sign-off frame (#822): an [Explicit] test, by method name, outside any batch.
#
#   bash Tools/shot.sh StoryEventShots.B78b_TwoMarks            # Class.Method (preferred) or a unique method name
#   bash Tools/shot.sh StoryEventShots.B78b_TwoMarks Statue776Shots.Raising_Front
#
# After a one-line fix, rerun only the shot that shows it, never the whole recording batch (#722 reran 21 recordings
# x5 for one-line fixes: ~108 min). A whole shot class (no ".Method") needs ALL=1, on purpose.
# Start it with run_in_background: true. Output files go where the shot class writes them; the summary is in
# $OUT/summary.txt like any run-tests.sh run.
set -u
[ $# -gt 0 ] || { sed -n 2,10p "$0"; exit 2; }
specs=()
for n in "$@"; do
  if [[ "$n" != *.* ]] && [ "${ALL:-0}" != 1 ]; then
    if grep -rqE "class\s+$n\b" "$(dirname "$0")/../AquariumCiv/Assets" --include=*.cs; then
      echo "shot.sh: '$n' is a whole class: name one shot (Class.Method), or ALL=1 if you really mean every shot in it"; exit 2
    fi
  fi
  specs+=("playmode|$n||shot-$(echo "$n" | tr '.' '-' | cut -c1-40)")
done
EXPLICIT=1 exec bash "$(dirname "$0")/run-tests.sh" "${specs[@]}"
