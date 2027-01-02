#!/usr/bin/env bash
# Opens the finished app, built as people install it, on the running test phone. The tests use another build, in which
# nothing is made smaller, so they can't see a crash that only the finished app has.
set -euo pipefail
app=${1:?the .apk file}
adb="$ANDROID_HOME/platform-tools/adb"
id=in.dhiruvs.kids

"$adb" install -r "$app"
for start in first second; do
  "$adb" logcat -c
  "$adb" shell am force-stop "$id"
  "$adb" shell am start -W -n "$id/.MainActivity"
  sleep 15
  log=$("$adb" logcat -d)
  if ! "$adb" shell pidof "$id" > /dev/null || grep -qE "FATAL EXCEPTION|Fatal signal|E/flutter" <<< "$log"; then
    echo "::error::The finished app doesn't stay open at its $start start."
    grep -E "AndroidRuntime|flutter|DEBUG|$id" <<< "$log" | tail -120
    exit 1
  fi
  echo "The $start start is fine."
done
"$adb" uninstall "$id" > /dev/null
