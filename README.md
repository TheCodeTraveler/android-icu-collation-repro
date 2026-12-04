# android-icu-collation-repro

On Android, culture-aware `CompareOptions.IgnoreCase` operations in .NET (compare, sort, `IndexOf`, and the Turkish casing probe behind `"i".ToUpper(tr-TR)`) use root collation order instead of the culture's own. The cause is that AOSP builds its ICU collation data with `genrb --omitCollationRules`, so `ucol_getRules()` returns an empty string, and .NET rebuilds the collator from that empty rule string.

## Run it

Bug, one command (needs a running x86_64 Android emulator, `adb` on the path and the .NET Android workload; set `RUNTIME_IDENTIFIER=android-arm64` on an arm64 host):

```
bash ci/build-android.sh coreclr && bash ci/run-android.sh coreclr && python3 ci/assert-results.py --host local --expected expected/android.json --log artifacts/android-coreclr/c61.txt --summary artifacts/android-coreclr/summary.md --results-json artifacts/android-coreclr/results.json
```

The last command prints PASS when the bug signature appears. The app logs `C61-RESULT` lines to logcat (tag `C61`) and ends with `C61-DONE`.

Control, on Linux with a full ICU (`libicui18n.so*`):

```
dotnet run --project src/Repro.Console -c Release
```

On macOS the probe cannot find `libicui18n.so*`, so point it at Homebrew's ICU: `REPRO_ICU_I18N_LIBRARY=$(brew --prefix)/opt/icu4c/lib/libicui18n.dylib dotnet run --project src/Repro.Console -c Release`.

## Observed vs expected

| Check | Correct (control) | Android |
|---|---|---|
| `Compare("ı", "I", None)` in tr-TR | -1 | -1 (tailoring is present) |
| `Compare("ı", "I", IgnoreCase)` in tr-TR | 0 | 1 (root) |
| `Compare("ña", "nz", IgnoreCase)` in es-ES; same for sv-SE `ä`/`z`, da-DK `æ`/`z`, sk-SK `ch`/`h` | 1 | -1 (root) |
| es-ES `IgnoreCase` sort of `año, anzuelo, Ñandú, nube` | `anzuelo, año, nube, Ñandú` | `año, anzuelo, Ñandú, nube` |
| `"i".ToUpper(tr-TR)` | `İ` (U+0130) | `I` (U+0049) |
| `CompareInfo.IndexOf("I", "ı", IgnoreCase)` in tr-TR | 0 | -1 (root) |
| `CompareInfo.IndexOf("chata", "h", IgnoreCase)` in sk-SK | -1 | 1 (root) |
| `ucol_getRules` length for tr, es, sv, da, sk | non-empty | 0 |
| Same compare, sort and `IndexOf` with `IgnoreCase \| IgnoreKanaType \| IgnoreWidth` | tailored | tailored (workaround) |

Android values in the last column are the values observed on all eight Android cells (ICU4C rows: seven cells; API 29 CoreCLR via ICU4J) and asserted by CI (`expected/android.json`). The full list is in each run's job summary.

## Versions

- .NET SDK 11.0.100 (`global.json`), Android workload set 11.0.100.1 (`dotnet workload install android --version 11.0.100.1`, Android manifest 37.2.31), `net11.0-android` on CoreCLR.
- Mono cells run .NET 10.0.15 (`net10.0-android`) and CoreCLR cells run .NET 11.0.0, because .NET 11 Android removed Mono (NETSDK1242). Both runtimes share System.Globalization.Native.
- Emulators: x86_64 `google_apis`, API 24, 29, 34 and 36 (API 24 is .NET's minimum).
- Every run records `dotnet --version`, `dotnet workload list` and the resolved Android SDK pack versions (net11 CoreCLR and the net10 Mono pack) in `versions.txt` in the run's artifacts and in each job summary.
- No NuGet packages; no MAUI.

## Cases and how CI proves them

| Case | Where | Proof |
|---|---|---|
| Bug | Android app, `RunDotnetChecks` | .NET culture compare, sort and casing give the root values above. |
| Control | `Repro.Console` on ubuntu-24.04 | Same checks give the tailored values. Same `None` values on Android show the tailoring is on the device. |
| Mechanism | `ucol_getRules` through ICU4C on every host (Android: the same `libicui18n.so` .NET loads); Android also through ICU4J (`icu4j.` rows). On API 29 CoreCLR the linker refuses the probe's own `dlopen` of the already-mapped APEX library, so that cell shows the mechanism through ICU4J only, and the Mono cell on the same image (ICU 63) shows ICU4C | Rule string empty on Android, present on the control. |
| Fix approach | ICU4C on every host except API 29 CoreCLR (see Mechanism); Android also ICU4J (`icu4j.` rows) | Open the locale collator, set secondary strength, compare. The tailored order survives (`ı` = `I`, `ña` > `nz`, ...). This shows the device's ICU still has the tailoring that .NET's rebuild throws away. |
| Workaround | Android app and control, .NET only | `CompareOptions.IgnoreCase \| IgnoreKanaType \| IgnoreWidth` gives the tailored values on the same device (see below). |

`.github/workflows/repro.yml` is green only when the control is clean and every Android cell shows the bug. `ci/assert-results.py` fails on a missing `C61-DONE`, a missing or duplicate result, or any value that differs from `expected/*.json`, so an app that did not run cannot pass. The workaround case works for compare, sort and `IndexOf`, at the price of also ignoring kana and width differences. It does not help `ToUpper` or `ToLower` (Turkish casing stays wrong) and it does not fix `IgnoreCase` alone; both need a change in dotnet/runtime. `libicui18n.so` is on AOSP's public library list since Android 7.0, but the ICU4C probe is its own `dlopen`, not .NET's. On API 29 CoreCLR the linker refuses it (`is not accessible for the namespace "(anonymous)"`) although .NET's own ICU works on that cell (the tailored `None` values prove it). The app then logs `C61-ICU4C-UNAVAILABLE` with the `dlerror` text and the mapped `libicu*` paths, and still logs `C61-DONE`. `ci/assert-results.py` allows the ICU4C rows (`mechanism.*`, `fix.*`) to be absent only on `android-api-29-coreclr`, only with that marker and the namespace text, and never with partial ICU4C rows. Every .NET row and every `icu4j.` row is still required there.

CI: [run 47418040334](https://github.com/TheCodeTraveler/android-icu-collation-repro/actions/runs/47418040334)

Upstream: [dotnet/runtime#106560](https://github.com/dotnet/runtime/issues/106560) (open; [our comment](https://github.com/dotnet/runtime/issues/106560#issuecomment-7423805962)), PR [dotnet/runtime#132002](https://github.com/dotnet/runtime/pull/132002) (open; casing fix). Collation reports closed as "Android's ICU": [#37069](https://github.com/dotnet/runtime/issues/37069) (also covers #56407, a duplicate), [#60568](https://github.com/dotnet/runtime/issues/60568).

## Root cause

- AOSP passes `--omitCollationRules` to `genrb` for the `coll` bundles: `icu4c/source/data/Makefile.in` (android-7.0.0 to android-10.0.0) and `icu4c/source/data/BUILDRULES.py` in an "android-changed" block (android-11.0.0 to main). Every supported API level is affected.
- ICU4C always loads the binary tailoring (`%%CollationBin`); the rule string is optional. So `CompareOptions.None` keeps the locale order and `ucol_getRules()` returns "".
- dotnet/runtime `src/native/libs/System.Globalization.Native/pal_collation.c` `CloneCollatorWithOptions` rebuilds the collator with `ucol_openRules(ucol_getRules() + custom rules)` whenever custom rules are needed: `IgnoreKanaType` or `IgnoreWidth` at tertiary strength, or `IgnoreCase` or `IgnoreNonSpace` unless both `IgnoreKanaType` and `IgnoreWidth` are also set (then both XORs in `pal_collation.c` are 0 and .NET takes the `ucol_clone` path, which keeps the tailoring). With an empty base rule string the rebuilt collator is the root collator.
- `NeedsTurkishCasing` and `IsAsciiCasingSameAsInvariant` probe with `IgnoreCase`, so Turkish casing breaks the same way.

## Recommended fix

In `CloneCollatorWithOptions`, when `ucol_getRules()` is empty for a tailored locale (`ucol_open` did not return `U_USING_DEFAULT_WARNING`), clone the locale collator and set the strength, as the `IgnoreCase | IgnoreKanaType | IgnoreWidth` path already does.

Trade-off: on Android, `IgnoreCase` would then also ignore kana-type and width differences, because .NET adds those custom rules on purpose for plain `IgnoreCase` (`pal_collation.c`, `FillIgnoreKanaRules` and `FillIgnoreWidthRules`) and `ucol_clone` plus `ucol_setStrength` cannot carry them. Keeping both needs the tailoring rule strings, which Android's ICU data does not ship.

For Turkish casing alone, see open PR [dotnet/runtime#132002](https://github.com/dotnet/runtime/pull/132002), which decides it from the language name.

## License

MIT, see `LICENSE`.
