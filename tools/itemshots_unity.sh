#!/usr/bin/env bash
# Unity screenshots of every item / ability scenario (Game/Items/ItemScenarios.cs):   bash tools/itemshots_unity.sh [scenario ...]
# -> unity/Shots/items/<scenario>/item-N.png  (times are seconds after the scenario setup; compare with `node tools/itemshots.mjs` -> tools/out/item-*.png)
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
declare -A T=( [boxes]="0.3,0.9,1.7,2.1" [roulette]="0.3,0.9,1.6,2.6" [chili]="0.3,0.7,1.1,1.6" [triple]="0.3,0.7,1.1" [coconut]="0.3,0.6,0.9,1.3" [gull]="0.3,0.9,1.4,1.9,2.3,2.8"
  [crab]="0.5,1.2,1.7,2.0,2.3,3.0" [slick]="0.5,1.2,1.7,2.0,2.3,3.0" [bubble]="0.3,0.6,1.5" [jelly]="0.3,0.5,0.7,1.2" [storm]="0.3,0.6,1.0,1.8" [storm_victim]="0.4,1.4,2.6,4.2"
  [anchor]="0.5,1.4,2.0,2.5,2.9,3.5" [overclock]="0.3,0.6,1.2" [foghorn]="0.3,0.5,0.7,1.2" [big_wave]="0.3,0.8,1.6,2.6" [ink_cloud]="0.3,0.7,2.0,4.0" [magnet]="0.3,0.6,1.0"
  [hot_pie]="0.3,0.7,1.0,1.4" [ghost_run]="0.3,0.8,1.6" [parrot]="0.3,0.9,1.6,2.2" [warn_gull]="0.5,1.0,1.6" )
names=("$@"); [ $# -eq 0 ] && names=(boxes roulette chili triple coconut gull crab slick bubble jelly storm storm_victim anchor overclock foghorn big_wave ink_cloud magnet hot_pie ghost_run parrot warn_gull)
for n in "${names[@]}"; do
  last=${T[$n]##*,}; secs=$(awk -v l="$last" 'BEGIN{printf "%.1f", 1.3 + l + 0.6}')
  echo "== $n"; bash "$ROOT/tools/shots.sh" -autostart -skipCountdown -itemScenario "$n" -itemShots "${T[$n]}" -seconds "$secs" -shotCount 1 -shots "unity/Shots/items/$n" -quitAfter | rg "ITEMSHOT|Exception: |NullRef|error CS" | rg -v ArgumentOutOfRange | cut -c1-160
done
