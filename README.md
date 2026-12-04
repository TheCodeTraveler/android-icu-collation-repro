# android-icu-collation-repro

On Android, every culture-aware `CompareOptions.IgnoreCase` operation in .NET (compare, sort, `IndexOf`, and the Turkish casing probe behind `"i".ToUpper(tr-TR)`) uses root collation order instead of the culture's own. The cause is that AOSP builds its ICU collation data with `genrb --omitCollationRules`, so `ucol_getRules()` returns an empty string, and .NET rebuilds the collator from that empty rule string.

## Run it

```
dotnet run --project src/Repro.Console -c Release   # control: Linux or macOS with a full ICU
dotnet build src/Repro.Android -c Release -p:RuntimeIdentifier=android-x64   # Android app, then run it on an x86_64 emulator
```

The Android app logs `C61-RESULT` lines to logcat (tag `C61`) and ends with `C61-DONE`. `ci/run-android.sh` does the install and launch.

## Observed vs expected

| Check | Correct (control) | Android |
|---|---|---|
| `Compare("ı", "I", None)` in tr-TR | -1 | -1 (tailoring is present) |
| `Compare("ı", "I", IgnoreCase)` in tr-TR | 0 | 1 (root) |
| `Compare("ña", "nz", IgnoreCase)` in es-ES; same for sv-SE `ä`/`z`, da-DK `æ`/`z`, sk-SK `ch`/`h` | 1 | -1 (root) |
| es-ES `IgnoreCase` sort of `año, anzuelo, Ñandú, nube` | `anzuelo, año, nube, Ñandú` | `año, anzuelo, Ñandú, nube` |
| `"i".ToUpper(tr-TR)` | `İ` (U+0130) | `I` (U+0049) |
| `ucol_getRules` length for tr, es, sv, da, sk | non-empty | 0 |

Android values in the last column are the predictions CI asserts (`expected/android.json`). The full list is in each run's job summary.

## Versions

- .NET SDK 11.0.100 (`global.json`), `net11.0-android` on CoreCLR.
- Mono cell: `net10.0-android`, because .NET 11 Android removed Mono (NETSDK1242). Both runtimes share System.Globalization.Native.
- Emulators: x86_64 `google_apis`, API 24, 29, 34 and 36 (API 24 is .NET's minimum).
- No NuGet packages; no MAUI.

## Legs and how CI proves them

| Leg | Where | Proof |
|---|---|---|
| Bug | Android app, `RunDotnetChecks` | .NET culture compare, sort and casing give the root values above. |
| Control | `Repro.Console` on ubuntu-24.04 | Same checks give the tailored values. Same `None` values on Android show the tailoring is on the device. |
| Mechanism | Android: ICU4J `RuleBasedCollator.Rules`; control: ICU4C `ucol_getRules` | Rule string empty on Android, present on the control. ICU4C on Android is also tried and logged as informational, because libicu is not a public NDK library on every API level. |
| Fix approach | Android: ICU4J; control: ICU4C | Open the locale collator, set secondary strength, compare. The tailored order survives (`ı` = `I`, `ña` > `nz`, ...). This is what a native fix would do with `ucol_clone` plus `ucol_setStrength`. |

`.github/workflows/repro.yml` is green only when the control is clean and every Android cell shows the bug. `ci/assert-results.py` fails on a missing `C61-DONE`, a missing or duplicate result, or any value that differs from `expected/*.json`, so an app that did not run cannot pass. The fix leg cannot be applied from user code to `String.ToUpper` or `CompareInfo` themselves; it needs a change in dotnet/runtime.

CI: (run link added after the first run)

Upstream issue: (to be filed)

## Root cause

- AOSP passes `--omitCollationRules` to `genrb` for the `coll` bundles: `icu4c/source/data/Makefile.in` (android-7.0.0 to android-10.0.0) and `icu4c/source/data/BUILDRULES.py` in an "android-changed" block (android-11.0.0 to main). Every supported API level is affected.
- ICU4C always loads the binary tailoring (`%%CollationBin`); the rule string is optional. So `CompareOptions.None` keeps the locale order and `ucol_getRules()` returns "".
- dotnet/runtime `src/native/libs/System.Globalization.Native/pal_collation.c` `CloneCollatorWithOptions` rebuilds the collator with `ucol_openRules(ucol_getRules() + custom rules)` whenever `IgnoreCase`, `IgnoreNonSpace`, `IgnoreKanaType` or `IgnoreWidth` is set. With an empty base rule string the result is the root collator.
- `NeedsTurkishCasing` and `IsAsciiCasingSameAsInvariant` probe with `IgnoreCase`, so Turkish casing breaks the same way.

## Recommended fix

In `CloneCollatorWithOptions`, when `ucol_getRules()` is empty for a tailored locale, `ucol_clone` the locale collator and set strength and attributes instead of calling `ucol_openRules`. On Android, `IgnoreCase` would then also ignore kana and width differences; that trade-off needs a maintainer decision. A casing-only fix that decides Turkish casing from the language name is a separate, smaller change.

## License

MIT, see `LICENSE`.
