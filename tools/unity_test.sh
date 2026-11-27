#!/usr/bin/env bash
# One command for the whole Unity port:   bash tools/unity_test.sh [--no-build] [--skip-smoke] [--skip-play]
#   1. compile              import + compile the project in batch mode (any C# / shader error fails)
#   2. EditMode tests       unit tests + headless sim: tracks, karts, items, save, tilt maths, balance parity with the web game, track checks, ...
#   3. PlayMode tests       the real game scene: menu flow, championships x difficulty, time trial / quick races on all six tracks, robustness, leaks, tilt, app pause
#   4. Windows player       builds unity/Builds/Windows/DriftwoodGP.exe (skipped with --no-build when it exists) and smoke-runs it through tools/smoke_player.sh:
#                           three tracks with the autopilot + a scripted menu walk + a mobile-tier run + the Auto-quality fallback under artificial lag
# Exit code 0 only when every step passed (no failed tests, no error logs in the player runs). Needs the Unity editor named in tools/unity.sh (UNITY_EXE overrides).
# Only one Unity instance can open the project at a time: close the editor first. Logs: unity/Logs/*.log, test results: unity/TestResults/*.xml.
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
build=1; smoke=1; play=1
for a in "$@"; do case "$a" in --no-build) build=0 ;; --skip-smoke) smoke=0 ;; --skip-play) play=0 ;; *) echo "unknown option $a"; exit 2 ;; esac; done
failed=()
step() { echo; echo "=== $1"; }
fail() { failed+=("$1"); echo "!!! FAILED: $1"; }

result() {   # result <mode>: totals from the NUnit xml, non-zero when anything failed or nothing ran
  local f="$ROOT/unity/TestResults/$1.xml"
  [ -f "$f" ] || { echo "no $1 results"; return 1; }
  local head; head="$(rg -o 'test-run [^>]*' "$f" | head -1)"
  local total passed failedn
  total="$(echo "$head" | rg -o ' total="[0-9]+"' | rg -o '[0-9]+')"; passed="$(echo "$head" | rg -o ' passed="[0-9]+"' | rg -o '[0-9]+')"; failedn="$(echo "$head" | rg -o ' failed="[0-9]+"' | rg -o '[0-9]+')"
  echo "$1: $passed / $total passed, $failedn failed"
  [ "${total:-0}" -gt 0 ] && [ "${failedn:-1}" -eq 0 ] && return 0
  bash "$ROOT/tools/testsummary.sh" "$1" | head -30
  return 1
}

rm -f "$ROOT"/unity/TestResults/editmode.xml "$ROOT"/unity/TestResults/playmode.xml

step "compile"
bash "$ROOT/tools/unity.sh" compile || fail "compile"

step "EditMode tests"
bash "$ROOT/tools/unity.sh" test editmode > "$ROOT/unity/Logs/unity_test-editmode.txt" 2>&1
result editmode || fail "EditMode tests"

if [ $play -eq 1 ]; then
  step "PlayMode tests"
  bash "$ROOT/tools/unity.sh" test playmode > "$ROOT/unity/Logs/unity_test-playmode.txt" 2>&1
  result playmode || fail "PlayMode tests"
fi

if [ $smoke -eq 1 ]; then
  EXE="$ROOT/unity/Builds/Windows/DriftwoodGP.exe"
  if [ $build -eq 1 ] || [ ! -f "$EXE" ]; then
    step "Windows build"
    bash "$ROOT/tools/unity.sh" run DriftwoodGP.Editor.Build.Windows || fail "Windows build"
  fi
  if [ -f "$EXE" ]; then
    SH="$ROOT/unity/Shots/player"; mkdir -p "$SH"; SHW="$(cd "$SH" && pwd -W 2>/dev/null || pwd)"
    for t in coconut_cove mossy_ruins cinder_peak; do
      step "player smoke: $t"
      bash "$ROOT/tools/smoke_player.sh" -autostart -track "$t" -autopilot -seconds 25 -shotCount 3 -shots "$SHW/$t" -quitAfter || fail "player smoke $t"
    done
    step "player smoke: menu walk"
    bash "$ROOT/tools/smoke_player.sh" -script "reset;wait:1;shot:title;screen:mode;wait:0.6;shot:mode;screen:tracks;wait:0.6;shot:tracks;screen:garage;wait:0.6;shot:garage;screen:settings;wait:0.6;shot:settings;screen:cups;wait:0.6;shot:cups;screen:cupPodium;wait:1.5;shot:podium;quick;skip;auto;sim:30;wait:0.5;shot:race;results;wait:1;shot:results" -shots "$SHW/menus" -quitAfter || fail "player smoke menus"
    step "player smoke: fullscreen toggle (Alt+Enter path)"
    bash "$ROOT/tools/smoke_player.sh" -screen-width 1280 -screen-height 720 -screen-fullscreen 0 -script "wait:1.5;fullscreen;shot:fs;fullscreen;shot:win" -shots "$SHW/fullscreen" -quitAfter || fail "player smoke fullscreen"
    rg -q "\[script\] fullscreen=True" "$ROOT/unity/Logs/player-smoke.log" && rg -q "\[script\] fullscreen=False" "$ROOT/unity/Logs/player-smoke.log" || fail "fullscreen did not toggle on and back off"
    step "player smoke: mobile tier (2400x1080, touch HUD)"
    bash "$ROOT/tools/smoke_player.sh" -autostart -track glacier_bay -autopilot -seconds 20 -shotCount 2 -mobileTier -touch -screen-width 2400 -screen-height 1080 -screen-fullscreen 0 -shots "$SHW/mobile" -quitAfter || fail "player smoke mobile"
    step "player smoke: Auto quality fallback under 40 ms frames"
    bash "$ROOT/tools/smoke_player.sh" -autostart -track wreckers_reef -autopilot -seconds 40 -shotCount 1 -lag 38 -autoQuality -shots "$SHW/lag" -quitAfter || fail "player smoke lag"
    rg -q "auto quality: .* -> (medium|low)" "$ROOT/unity/Logs/player-smoke.log" || fail "Auto quality never dropped under lag"
  fi
fi

echo
if [ ${#failed[@]} -eq 0 ]; then echo "unity_test: ALL PASSED"; exit 0; fi
echo "unity_test: FAILED -> ${failed[*]}"; exit 1
