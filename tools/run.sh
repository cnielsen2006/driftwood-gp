#!/usr/bin/env bash
# Build the Unity player if its sources changed, then start the game:
#   bash tools/run.sh windows            run the Windows player
#   bash tools/run.sh android-device     install + start on the USB-connected phone
#   bash tools/run.sh android-emulator   install + start on the Android emulator (boots one if none is running; AVD=<name> picks which)
# The build is skipped when the player is newer than everything under unity/Assets, unity/Packages and unity/ProjectSettings.
# Needs the Unity editor closed (one Unity instance per project). adb / emulator come from PATH, ANDROID_HOME or Android Studio's SDK, else Unity's bundled adb.
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
PKG="com.driftwood.gp"

ensure_build() {   # ensure_build <Windows|Android> <output file>
  local out="$ROOT/unity/Builds/$2"
  if [ -f "$out" ] && [ -z "$(find "$ROOT/unity/Assets" "$ROOT/unity/Packages" "$ROOT/unity/ProjectSettings" -type f -newer "$out" -print -quit 2>/dev/null)" ]; then
    echo "run: $1 player is up to date"; return 0
  fi
  echo "run: building the $1 player (sources changed or no build yet)..."
  bash "$ROOT/tools/unity.sh" run "DriftwoodGP.Editor.Build.$1" || { echo "run: $1 build failed (is the Unity editor open on this project? see unity/Logs/batch-run.log)"; exit 1; }
  [ -f "$out" ] || { echo "run: build produced no $out"; exit 1; }
}

sdk_tool() {   # sdk_tool <name> <relative dir inside an SDK>
  local t; t="$(command -v "$1" 2>/dev/null)"; [ -n "$t" ] && { echo "$t"; return; }
  local s; for s in "$ANDROID_HOME" "$ANDROID_SDK_ROOT" "$LOCALAPPDATA/Android/Sdk" "/c/Program Files/Unity/Hub/Editor/6000.6.4f1/Editor/Data/PlaybackEngines/AndroidPlayer/SDK"; do
    [ -n "$s" ] && [ -f "$s/$2/$1.exe" ] && { echo "$s/$2/$1.exe"; return; }
  done
}

case "$1" in
  windows)
    ensure_build Windows Windows/DriftwoodGP.exe
    exec "$ROOT/unity/Builds/Windows/DriftwoodGP.exe" ;;
  android-device|android-emulator)
    ADB="$(sdk_tool adb platform-tools)"; [ -n "$ADB" ] || { echo "run: adb not found (install Android platform-tools or set ANDROID_HOME)"; exit 2; }
    kind="${1#android-}"
    ensure_build Android Android/DriftwoodGP.apk   # first: a Unity build restarts the adb server
    serial() {   # first serial of the wanted kind that is online
      "$ADB" devices | awk 'NR>1 && $2=="device" {print $1}' | { if [ "$kind" = emulator ]; then rg '^emulator-'; else rg -v '^emulator-'; fi; } | head -1
    }
    S="$(serial)"
    if [ -z "$S" ] && [ "$kind" = emulator ]; then
      EMU="$(sdk_tool emulator emulator)"; [ -n "$EMU" ] || { echo "run: Android emulator not found (install it with Android Studio's SDK Manager)"; exit 2; }
      avd="${AVD:-$("$EMU" -list-avds | tr -d '\r' | tail -1)}"; [ -n "$avd" ] || { echo "run: no Android Virtual Device (create one in Android Studio's Device Manager)"; exit 2; }
      echo "run: starting emulator $avd ..."
      "$EMU" -avd "$avd" -no-snapshot-save >/dev/null 2>&1 &
      "$ADB" wait-for-device
      until [ "$("$ADB" -e shell getprop sys.boot_completed 2>/dev/null | tr -d '\r')" = 1 ]; do sleep 2; done
      S="$(serial)"
    fi
    [ -n "$S" ] || { echo "run: no $kind found. Plug in the phone, enable USB debugging and accept the prompt on its screen."; "$ADB" devices; exit 1; }
    "$ADB" -s "$S" wait-for-device
    APK="$ROOT/unity/Builds/Android/DriftwoodGP.apk"
    echo "run: installing on $S"
    "$ADB" -s "$S" install -r "$(cygpath -w "$APK" 2>/dev/null || echo "$APK")" || exit 1
    "$ADB" -s "$S" shell monkey -p "$PKG" -c android.intent.category.LAUNCHER 1 >/dev/null || exit 1
    echo "run: started $PKG on $S" ;;
  *) echo "usage: bash tools/run.sh <windows|android-device|android-emulator>"; exit 2 ;;
esac
