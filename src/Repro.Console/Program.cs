using Repro;

var results = new List<(string Id, string Value)>(CollationProbes.RunDotnetChecks());

// The control host has a full ICU, so the probe must load; a missing library is a failure, never a skip
if (Icu4cProbe.TryCreate(out var probe, out var detail) && probe is not null)
{
    results.AddRange(CollationProbes.RunProbeChecks(probe, idPrefix: ""));
}
else
{
    Console.WriteLine($"{ResultWriter.ErrorPrefix}\tICU4C unavailable: {detail}");
}

foreach (var (id, value) in results)
{
    Console.WriteLine(ResultWriter.FormatResult(id, value));
}

Console.WriteLine($"{ResultWriter.RuntimePrefix}\t{System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription}\t{System.Runtime.InteropServices.RuntimeInformation.OSDescription}");
Console.WriteLine(ResultWriter.FormatDone(results.Count));
