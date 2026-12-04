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
            // .NET dlopens libicui18n.so itself on Android, and AOSP has listed it as a public library since 7.0, so a load failure is a failure of the repro
            if (!Icu4cProbe.TryCreate(out var nativeProbe, out var detail) || nativeProbe is null)
            {
                Log.Error(LogTag, $"{ResultWriter.ErrorPrefix}\tICU4C unavailable: {detail}");
                return;
            }

            var results = new List<(string Id, string Value)>(CollationProbes.RunDotnetChecks());
            results.AddRange(CollationProbes.RunProbeChecks(nativeProbe, idPrefix: ""));
            results.AddRange(CollationProbes.RunProbeChecks(new Icu4jProbe(), idPrefix: "icu4j."));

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
