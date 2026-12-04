#!/usr/bin/env bash
set -euo pipefail

runtime="${1:?usage: build-android.sh <coreclr|mono>}"
artifacts="artifacts/android-$runtime"
mkdir -p "$artifacts"

extra_arguments=()
if [ -n "${ANDROID_HOME:-}" ]; then
    extra_arguments+=("-p:AndroidSdkDirectory=$ANDROID_HOME")
fi

# A stale obj folder from the other runtime would be reused by an incremental build
rm -rf src/Repro.Android/obj src/Repro.Android/bin

dotnet build src/Repro.Android -c Release -p:ReproRuntime="$runtime" -p:RuntimeIdentifier="${RUNTIME_IDENTIFIER:-android-x64}" ${extra_arguments[@]+"${extra_arguments[@]}"} \
    -bl:"$artifacts/build.binlog" | tee "$artifacts/build.txt"

{
    echo "dotnet $(dotnet --version)"
    dotnet workload list
    dotnet_root=$(dirname "$(readlink -f "$(command -v dotnet)")")
    echo "Android packs:"
    ls "$dotnet_root/packs" 2> /dev/null | grep -i android || true
    for pack in "$dotnet_root"/packs/Microsoft.Android.Sdk.*; do
        [ -d "$pack" ] && echo "$(basename "$pack") $(ls "$pack")"
    done
    props=$(find src/Repro.Android/obj -name build.props 2> /dev/null | head -1)
    [ -n "$props" ] && grep -i "androidnetsdkversion" "$props" | head -1
    true
} > "$artifacts/versions.txt" 2>&1
cat "$artifacts/versions.txt"

apk=$(ls src/Repro.Android/bin/Release/*/"${RUNTIME_IDENTIFIER:-android-x64}"/*-Signed.apk | head -1)
listing=$(unzip -l "$apk")

# Fails when the APK holds a different runtime than the matrix cell claims, so a mislabeled cell cannot pass as evidence
case "$runtime" in
    coreclr)
        grep -q "libcoreclr.so" <<< "$listing" || { echo "::error::APK is missing CoreCLR"; exit 1; }
        grep -q "libmonosgen-2.0.so" <<< "$listing" && { echo "::error::APK contains Mono"; exit 1; }
        ;;
    mono)
        grep -q "libmonosgen-2.0.so" <<< "$listing" || { echo "::error::APK is missing Mono"; exit 1; }
        grep -q "libcoreclr.so" <<< "$listing" && { echo "::error::APK contains CoreCLR"; exit 1; }
        ;;
esac
echo "APK check passed: $runtime ($apk)"
