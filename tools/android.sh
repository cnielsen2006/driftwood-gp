#!/usr/bin/env bash
# Android helper for the Unity port:   bash tools/android.sh <devices|install|run|install-run|stop|logcat|uninstall>
# Uses adb from PATH, else the one inside the Unity editor's Android SDK (ADB overrides). Needs a phone with USB debugging on.
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
APK="$ROOT/unity/Builds/Android/DriftwoodGP.apk"
PKG="com.driftwood.gp"
UNITY_ADB="/c/Program Files/Unity/Hub/Editor/6000.6.4f1/Editor/Data/PlaybackEngines/AndroidPlayer/SDK/platform-tools/adb.exe"
if [ -z "$ADB" ]; then ADB="$(command -v adb 2>/dev/null)"; fi
if [ -z "$ADB" ] && [ -f "$UNITY_ADB" ]; then ADB="$UNITY_ADB"; fi
[ -n "$ADB" ] || { echo "android: adb not found (install Android platform-tools or set ADB=/path/to/adb)"; exit 2; }

need_device() {
  "$ADB" get-state >/dev/null 2>&1 && return 0
  echo "android: no device ready. Plug in the phone, enable USB debugging and accept the prompt on its screen."; "$ADB" devices; exit 1
}
install() {
  [ -f "$APK" ] || { echo "android: $APK missing (run: bash tools/unity.sh run DriftwoodGP.Editor.Build.Android)"; exit 2; }
  "$ADB" install -r "$(cygpath -w "$APK" 2>/dev/null || echo "$APK")" || exit 1
}
run() { "$ADB" shell monkey -p "$PKG" -c android.intent.category.LAUNCHER 1 >/dev/null || exit 1; echo "android: launched $PKG"; }

case "$1" in
  devices) "$ADB" devices -l ;;
  install) need_device; install ;;
  run) need_device; run ;;
  install-run) need_device; install; run ;;
  stop) need_device; "$ADB" shell am force-stop "$PKG" ;;
  logcat) need_device; "$ADB" logcat -c; "$ADB" logcat -s Unity:V DEBUG:E AndroidRuntime:E ;;
  uninstall) need_device; "$ADB" uninstall "$PKG" ;;
  *) echo "usage: bash tools/android.sh <devices|install|run|install-run|stop|logcat|uninstall>"; exit 2 ;;
esac
