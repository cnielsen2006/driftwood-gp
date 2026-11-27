#!/usr/bin/env bash
# Summarise unity/TestResults/<mode>.xml: totals + one line per failed test with its message.   bash tools/testsummary.sh [editmode|playmode]
ROOT="$(cd "$(dirname "$0")/.." && pwd)"; F="$ROOT/unity/TestResults/${1:-editmode}.xml"
rg -o 'test-run [^>]*' "$F" | head -1 | rg -o '(total|passed|failed|skipped|duration)="[^"]*"' | tr '\n' ' '; echo
rg -U -o 'result="Failed"[^>]*name="[^"]*"|<test-case [^>]*result="Failed"[^>]*>' "$F" | rg -o 'fullname="[^"]*"' | sed 's/fullname=//'
rg -U -o '<message><!\[CDATA\[[^\]]*' "$F" | head -40
