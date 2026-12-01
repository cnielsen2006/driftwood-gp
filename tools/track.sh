#!/usr/bin/env bash
# Track Designer command line (wraps the editor CLI in unity/Assets/Editor/TrackDesignerCli.cs through tools/unity.sh run).
#   bash tools/track.sh validate <track.json> [report.json] [--nosim]   parse + validate (+ AI simulation); prints the report; exit 1 when the track has errors
#   bash tools/track.sh export <builtin_id> <out.json>                  write a built-in track as format-1 JSON (starting point for editing an existing track)
#   bash tools/track.sh stats [stats.json] [--nosim]                    validator stats of every registered track (the calibration table)
# Exit codes: 0 ok, 1 the track has errors, 2 bad arguments / Unity could not run (e.g. the editor is already open on this project).
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
LOG="$ROOT/unity/Logs/batch-run.log"
abs() { case "$1" in /*|?:*) echo "$1" ;; *) echo "$PWD/$1" ;; esac; }
win() { cygpath -m "$(abs "$1")" 2>/dev/null || abs "$1"; }
usage() { sed -n '2,7p' "$0"; exit 2; }
cmd="$1"; shift
case "$cmd" in
  validate)
    [ -n "$1" ] || usage
    file="$1"; shift; out=""; extra=()
    for a in "$@"; do case "$a" in --nosim) extra+=(-nosim) ;; *) out="$a" ;; esac; done
    [ -f "$file" ] || { echo "file not found: $file"; exit 2; }
    args=(-trackFile "$(win "$file")"); [ -n "$out" ] && args+=(-out "$(win "$out")")
    m=DriftwoodGP.Editor.TrackDesignerCli.Validate ;;
  export)
    [ -n "$1" ] && [ -n "$2" ] || usage
    args=(-track "$1" -out "$(win "$2")"); extra=(); m=DriftwoodGP.Editor.TrackDesignerCli.Export ;;
  stats)
    args=(); extra=(); for a in "$@"; do case "$a" in --nosim) extra+=(-nosim) ;; *) args+=(-out "$(win "$a")") ;; esac; done
    m=DriftwoodGP.Editor.TrackDesignerCli.Stats ;;
  *) usage ;;
esac
bash "$ROOT/tools/unity.sh" run "$m" "${args[@]}" "${extra[@]}" >/dev/null 2>&1
code=$?
if sed -n '/<<<TRACKDESIGNER-REPORT>>>/,/<<<END-TRACKDESIGNER-REPORT>>>/p' "$LOG" | rg -v '<<<' ; then :; fi
if ! rg -q '<<<TRACKDESIGNER-REPORT>>>' "$LOG" 2>/dev/null; then
  echo "no report in $LOG (unity exit code $code)"
  if rg -q -i 'another Unity instance|already open|Multiple Unity instances' "$LOG" 2>/dev/null; then echo "The Unity editor is open on this project: close it (only one Unity instance can open a project) and try again."; fi
  rg -n "error CS[0-9]+" "$LOG" | head -10
  [ "$code" = 0 ] && code=2
fi
exit $code
