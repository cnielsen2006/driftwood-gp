#!/usr/bin/env bash
# Editor play-mode screenshot run (real GPU). Options are those of LaunchOptions (see unity/Assets/Game/Core/LaunchOptions.cs), e.g.
#   bash tools/shots.sh -autostart -track coconut_cove -autopilot -seconds 20 -shotCount 3 -shots unity/Shots/run1
#   bash tools/shots.sh -autostart -trackFile my_track.json -autopilot -seconds 20 -shotCount 3 -shots unity/Shots/my_track -quitAfter    (a JSON track, not bundled)
# Output: PNGs + "[SHOT] ..." stats lines (frame times, batches, triangles) in unity/Logs/batch-raw.log
# Exit code is 1 when anything logged an Error / Exception / Assert during the play run (PlayRun counts them), or Unity itself failed.
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
args=(); shotsDir=""
while [ $# -gt 0 ]; do
  if [ "$1" = "-shots" ]; then shotsDir="$(cd "$ROOT" && mkdir -p "$2" && cd "$2" && pwd -W 2>/dev/null || pwd)"; args+=("-shots" "$shotsDir"); shift 2; continue; fi
  if [ "$1" = "-trackFile" ]; then f="$2"; case "$f" in /*|?:*) ;; *) f="$ROOT/$f" ;; esac; args+=("-trackFile" "$(cygpath -m "$f" 2>/dev/null || echo "$f")"); shift 2; continue; fi
  args+=("$1"); shift
done
bash "$ROOT/tools/unity.sh" raw -batchmode -executeMethod DriftwoodGP.Editor.PlayRun.Run -screen-width 1280 -screen-height 720 "${args[@]}"
rc=$?
rg -n "\[SHOT|\[STATE|\[Driftwood\]|\[PlayRun\]|\[FAIL\]|Exception|error CS|Shader error|NullReference" "$ROOT/unity/Logs/batch-raw.log" | cut -c1-300 | head -60
[ $rc -ne 0 ] && echo "shots.sh: FAILED (exit $rc)"
exit $rc
