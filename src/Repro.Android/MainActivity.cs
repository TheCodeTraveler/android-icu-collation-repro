using Android.App;
using Android.OS;
using Android.Util;

namespace Repro;

[Activity(Name = "com.example.androidicucollationrepro.MainActivity", Label = "ICU collation repro", MainLauncher = true, Exported = true)]
public sealed class MainActivity : Activity
{
    const string LogTag = "C61";

    protected override void OnCreate(Bundle? savedInstanceState)
    {
        base.OnCreate(savedInstanceState);

        try
        {
            var results = new List<(string Id, string Value)>(CollationProbes.RunDotnetChecks());
            results.AddRange(CollationProbes.RunProbeChecks(new Icu4jProbe(), idPrefix: ""));

            // Informational only: the native libicu is not a public NDK library on every API level, so loading it can legitimately fail
            if (Icu4cProbe.TryCreate(out var nativeProbe, out var detail) && nativeProbe is not null)
            {
                results.AddRange(CollationProbes.RunProbeChecks(nativeProbe, idPrefix: "info.icu4c."));
            }
            else
            {
                results.Add(("info.icu4c.unavailable", detail));
            }

            foreach (var (id, value) in results)
            {
                Log.Info(LogTag, ResultWriter.FormatResult(id, value));
            }

            Log.Info(LogTag, $"{ResultWriter.RuntimePrefix}\t{System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription}\tAPI {(int)Build.VERSION.SdkInt}");
            Log.Info(LogTag, ResultWriter.FormatDone(results.Count));
        }
        catch (Exception exception)
        {
            Log.Error(LogTag, $"{ResultWriter.ErrorPrefix}\t{exception}");
        }
    }
}
