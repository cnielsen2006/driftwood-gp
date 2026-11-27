#!/usr/bin/env bash
# Run the Unity editor in batch mode against the unity/ project next to this script's repo (works in git worktrees).
#   tools/unity.sh compile                      import + compile only; lists C# / shader errors
#   tools/unity.sh run <Static.Method> [args]   -executeMethod, with graphics (real GPU), e.g. screenshots/builds
#   tools/unity.sh test editmode|playmode [filter]   run tests; results in unity/TestResults/<mode>.xml
#   tools/unity.sh raw <unity args...>          anything else
# Log goes to unity/Logs/batch-<mode>.log. Exit code is Unity's. Only one Unity instance can open a project at a time.
UNITY="${UNITY_EXE:-/c/Program Files/Unity/Hub/Editor/6000.6.4f1/Editor/Unity.exe}"
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
PROJ="$(cygpath -w "$ROOT/unity" 2>/dev/null || echo "$ROOT/unity")"
mkdir -p "$ROOT/unity/Logs" "$ROOT/unity/TestResults"
mode="$1"; shift
LOG="$ROOT/unity/Logs/batch-$mode.log"
WLOG="$(cygpath -w "$LOG" 2>/dev/null || echo "$LOG")"
case "$mode" in
  compile) "$UNITY" -batchmode -nographics -quit -projectPath "$PROJ" -logFile "$WLOG" ;;
  run)     m="$1"; shift; "$UNITY" -batchmode -quit -projectPath "$PROJ" -logFile "$WLOG" -executeMethod "$m" "$@" ;;
  test)    p="$1"; shift; f=(); [ -n "$1" ] && f=(-testFilter "$1")
           R="$(cygpath -w "$ROOT/unity/TestResults/$p.xml" 2>/dev/null || echo "$ROOT/unity/TestResults/$p.xml")"
           "$UNITY" -batchmode -projectPath "$PROJ" -logFile "$WLOG" -runTests -testPlatform "$p" -testResults "$R" "${f[@]}" ;;
  raw)     "$UNITY" -projectPath "$PROJ" -logFile "$WLOG" "$@" ;;
  *) echo "usage: unity.sh compile|run|test|raw ..."; exit 2 ;;
esac
code=$?
echo "unity exit code: $code   log: $LOG"
rg -n "error CS[0-9]+|Shader error|error: |Exception:" "$LOG" | cut -c1-300 | sort -u -t: -k2 | head -40
exit $code
