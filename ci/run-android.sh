#!/usr/bin/env bash
# Runs on the booted emulator. A failure here must still leave the logcat dump for the assert step, so there is no `set -e`.
set -u -o pipefail

runtime="${1:?usage: run-android.sh <coreclr|mono>}"
artifacts="artifacts/android-$runtime"
package="com.example.androidicucollationrepro"
mkdir -p "$artifacts"

apk=$(ls src/Repro.Android/bin/Release/*/"${RUNTIME_IDENTIFIER:-android-x64}"/*-Signed.apk | head -1)
adb logcat -G 16M
timeout 300 adb install -r "$apk" > "$artifacts/install.txt" 2>&1 || { sleep 10; timeout 300 adb install -r "$apk" > "$artifacts/install.txt" 2>&1; }
cat "$artifacts/install.txt"

adb logcat -c
timeout 60 adb shell am start -W -n "$package/$package.MainActivity" > "$artifacts/am-start.txt" 2>&1
cat "$artifacts/am-start.txt"

waited=0
while [ "$waited" -lt 180 ]; do
    if adb logcat -d -s C61:I | grep -qE 'C61-(DONE|ERROR)'; then
        break
    fi
    sleep 2
    waited=$((waited + 2))
done
echo "Waited ${waited}s for the app."

adb logcat -d > "$artifacts/logcat.txt"
adb logcat -d -s C61:I > "$artifacts/c61.txt"
adb logcat -d -b crash > "$artifacts/crash.txt"
adb shell getprop ro.build.version.sdk | tr -d '\r' > "$artifacts/api-level.txt"
adb shell am force-stop "$package"
