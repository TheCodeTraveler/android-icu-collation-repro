namespace Repro;

public static class ResultWriter
{
    public const string ResultPrefix = "C61-RESULT";
    public const string DoneMarker = "C61-DONE";
    public const string RuntimePrefix = "C61-RUNTIME";
    public const string ErrorPrefix = "C61-ERROR";
    public const string NativeProbeUnavailablePrefix = "C61-ICU4C-UNAVAILABLE";
    public const string InfoPrefix = "C61-INFO";

    public static string FormatResult(string id, string value) => $"{ResultPrefix}\t{id}\t{value}";

    public static string FormatDone(int resultCount) => $"{DoneMarker}\tcount={resultCount}";
}
