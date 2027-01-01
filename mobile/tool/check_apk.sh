#!/usr/bin/env bash
# Looks into the finished app, as somebody curious would: which permissions it asks for, whether a key is inside, how large it is.
set -euo pipefail
folder=${1:?folder with the .apk files}
aapt=$(ls "$ANDROID_HOME"/build-tools/*/aapt2 | sort -V | tail -1)

# Nothing of the camera, microphone, place, contacts, photos or the advertising number. A new one needs a reason here.
allowed='INTERNET ACCESS_NETWORK_STATE WAKE_LOCK FOREGROUND_SERVICE FOREGROUND_SERVICE_MEDIA_PLAYBACK RECEIVE_BOOT_COMPLETED WRITE_EXTERNAL_STORAGE DYNAMIC_RECEIVER_NOT_EXPORTED_PERMISSION'
# Keys of Google, OpenAI, Razorpay and GitHub, and connections to a database.
keys='AIza[0-9A-Za-z_-]{35}|GOCSPX-[0-9A-Za-z_-]{20}|\bsk-(proj-)?[0-9A-Za-z]{32}|rzp_(live|test)_[0-9A-Za-z]{10}|gh[pousr]_[0-9A-Za-z]{36}|github_pat_[0-9A-Za-z_]{40}|postgres(ql)?://|Host=[^;]{3,60};'

bad=0
for app in "$folder"/*-release.apk; do
  echo "== $(basename "$app"), $(($(stat -c %s "$app") / 1000000)) MB"
  asked=$("$aapt" dump permissions "$app" | sed -nE "s/^uses-permission(-sdk-23)?: name='([^']+)'.*/\2/p" | sort -u)
  for permission in $asked; do
    case " $allowed " in
      *" ${permission##*.} "*) echo "  $permission" ;;
      *) echo "  NOT ALLOWED: $permission"; bad=1 ;;
    esac
  done
  inside=$(mktemp -d)
  unzip -q "$app" -d "$inside"
  found=$(grep -raoEh "$keys" "$inside" | cut -c1-12 | sort -u || true)
  rm -rf "$inside"
  if [ -n "$found" ]; then echo "  LOOKS LIKE A KEY, beginning: $found"; bad=1; fi
  if [ "$(stat -c %s "$app")" -gt 60000000 ]; then echo "  TOO LARGE: more than 60 MB"; bad=1; fi
done
exit $bad
