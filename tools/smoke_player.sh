#!/usr/bin/env bash
# Smoke-run the built Windows player and FAIL on any error:   bash tools/smoke_player.sh [player args...]
# Default arguments: -autostart -autopilot -seconds 20 -shotCount 3 -shots unity/Shots/player -quitAfter (anything passed replaces them).
# Checks: the exe exit code (the game exits 1 when it logged an Error / Exception / Assert), a "[SHOTS DONE]" line in Player.log, and that Player.log holds no
# error / exception lines. Player log: unity/Logs/player-smoke.log. Run Build.Windows first (add -development there to see the Development Console too).
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
EXE="$ROOT/unity/Builds/Windows/DriftwoodGP.exe"
LOG="$ROOT/unity/Logs/player-smoke.log"
args=("$@")
if [ ${#args[@]} -eq 0 ]; then
  mkdir -p "$ROOT/unity/Shots/player"
  args=(-autostart -autopilot -seconds 20 -shotCount 3 -shots "$(cd "$ROOT/unity/Shots/player" && pwd -W 2>/dev/null || pwd)" -quitAfter)
fi
[ -f "$EXE" ] || { echo "smoke_player: $EXE missing (run: bash tools/unity.sh run DriftwoodGP.Editor.Build.Windows)"; exit 2; }
rm -f "$LOG"
"$EXE" -logFile "$(cygpath -w "$LOG" 2>/dev/null || echo "$LOG")" "${args[@]}"
rc=$?
echo "player exit code: $rc   log: $LOG"
rg -n "\[Driftwood\]|\[SHOT\] shot|\[SHOTS DONE\]|\[STATE\]|\[FAIL\]" "$LOG" | cut -c1-260 | head -20
bad=$(rg -c "Exception|^\[FAIL\]|Shader error|Failed to|error CS" "$LOG" 2>/dev/null)
rg -q "\[SHOTS DONE\]" "$LOG" || { echo "smoke_player: FAILED - no [SHOTS DONE] line (crashed or did not finish)"; exit 1; }
if [ $rc -ne 0 ] || [ -n "$bad" ]; then echo "smoke_player: FAILED (exit $rc, error-ish lines: ${bad:-0})"; rg -n -m10 "Exception|\[FAIL\]|Shader error|Failed to" "$LOG" | cut -c1-260; exit 1; fi
echo "smoke_player: OK"
