using Android.App;
using Android.Content.PM;
using Android.OS;
using Android.Util;

namespace Repro;

[Activity(Name = "com.example.androidicucollationrepro.MainActivity", Label = "ICU collation repro", MainLauncher = true, Exported = true, ConfigurationChanges = ConfigChanges.Orientation | ConfigChanges.ScreenSize | ConfigChanges.ScreenLayout | ConfigChanges.UiMode | ConfigChanges.SmallestScreenSize | ConfigChanges.Density | ConfigChanges.Keyboard | ConfigChanges.KeyboardHidden | ConfigChanges.Navigation | ConfigChanges.Locale | ConfigChanges.LayoutDirection | ConfigChanges.FontScale)]
public sealed class MainActivity : Activity
{
    const string LogTag = "C61";

    // Android can relaunch the activity in the same process after a configuration change; the checks must run once or the asserter sees duplicates
    static int hasRun;

    protected override void OnCreate(Bundle? savedInstanceState)
    {
        base.OnCreate(savedInstanceState);

        if (Interlocked.Exchange(ref hasRun, 1) == 1)
        {
            Log.Info(LogTag, $"{ResultWriter.InfoPrefix}\toncreate-skipped");
            return;
        }

        try
        {
            var results = new List<(string Id, string Value)>(CollationProbes.RunDotnetChecks())
            {
                ("info.build-fingerprint", Build.Fingerprint ?? "unknown"),
            };

            Log.Info(LogTag, $"{ResultWriter.RuntimePrefix}\t{System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription}\tAPI {(int)Build.VERSION.SdkInt}");
            foreach (var mappedPath in Icu4cProbe.GetMappedIcuLibraryPaths())
            {
                Log.Info(LogTag, $"C61-MAPPED\t{mappedPath}");
            }

            results.AddRange(CollationProbes.RunProbeChecks(new Icu4jProbe(), idPrefix: "icu4j."));

            // The probe's own dlopen can be refused where .NET's succeeds (API 29 CoreCLR), so that is a logged finding the asserter allows for named hosts only
            var isNativeProbeAvailable = Icu4cProbe.TryCreate(out var nativeProbe, out var detail) && nativeProbe is not null;
            if (isNativeProbeAvailable)
            {
                results.AddRange(CollationProbes.RunProbeChecks(nativeProbe!, idPrefix: ""));
                results.Add(("info.probe-library", nativeProbe!.LibraryName));
            }

            foreach (var (id, value) in results)
            {
                Log.Info(LogTag, ResultWriter.FormatResult(id, value));
            }

            if (!isNativeProbeAvailable)
            {
                Log.Warn(LogTag, $"{ResultWriter.NativeProbeUnavailablePrefix}\t{detail}");
            }

            Log.Info(LogTag, ResultWriter.FormatDone(results.Count));
        }
        catch (Exception exception)
        {
            Log.Error(LogTag, $"{ResultWriter.ErrorPrefix}\t{exception}");
        }
    }
}
