#!/bin/bash
# Build the test version: `pnpm apk`. Build it and install it on the phone connected by USB: `pnpm apk:install`.
# `pnpm apk:install last` installs the last build without building again.
. "$(dirname "$0")/common.sh"
APK=Builds/CarRacing.apk
if [ "$2" = last ]; then [ -f "$APK" ] || die "There is no build yet. Run pnpm apk:install"; else build BuildApk "$APK"; fi
[ "$1" = install ] || { echo "Ready: $ROOT/$APK"; exit 0; }

ADB="$(command -v adb || true)"
for a in "$HOME/Library/Android/sdk/platform-tools/adb" "$ANDROID/SDK/platform-tools/adb"; do [ -z "$ADB" ] && [ -x "$a" ] && ADB="$a"; done
[ -n "$ADB" ] || die "adb was not found."
# Unity's own adb can leave the server in a bad state, so restart it if the phone does not show up.
"$ADB" devices | grep -qw device || { "$ADB" kill-server; "$ADB" start-server >/dev/null 2>&1; sleep 5; }
"$ADB" devices | grep -qw device || die "No phone was found. Connect it, then run: pnpm apk:install last"
"$ADB" install -r "$APK" || die "Not installed. If the game came from the Play Store, delete it from the phone first: the two are signed with different keys."
"$ADB" shell monkey -p com.tanvish.carracing -c android.intent.category.LAUNCHER 1 >/dev/null 2>&1
echo "Installed and started."
