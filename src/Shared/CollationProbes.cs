using System.Globalization;

namespace Repro;

public static class CollationProbes
{
    // Each pair sorts differently under the locale's tailoring than under root collation
    static readonly (string Name, string Culture, string First, string Second)[] ComparePairs =
    [
        ("tr-dotless-i-vs-I", "tr-TR", "ı", "I"),
        ("tr-i-vs-I", "tr-TR", "i", "I"),
        ("es-n-tilde-a-vs-nz", "es-ES", "ña", "nz"),
        ("sv-a-umlaut-vs-z", "sv-SE", "ä", "z"),
        ("da-ae-vs-z", "da-DK", "æ", "z"),
        ("sk-ch-vs-h", "sk-SK", "ch", "h"),
    ];

    static readonly string[] RulesCultures = ["tr-TR", "es-ES", "sv-SE", "da-DK", "sk-SK"];

    static readonly string[] SpanishWords = ["año", "anzuelo", "Ñandú", "nube"];

    public static IEnumerable<(string Id, string Value)> RunDotnetChecks()
    {
        foreach (var (name, culture, first, second) in ComparePairs)
        {
            var compareInfo = CultureInfo.GetCultureInfo(culture).CompareInfo;
            yield return ($"compare.{name}.None", Math.Sign(compareInfo.Compare(first, second, CompareOptions.None)).ToString(CultureInfo.InvariantCulture));
            yield return ($"compare.{name}.IgnoreCase", Math.Sign(compareInfo.Compare(first, second, CompareOptions.IgnoreCase)).ToString(CultureInfo.InvariantCulture));
        }

        var spanishWords = SpanishWords.ToList();
        spanishWords.Sort(StringComparer.Create(CultureInfo.GetCultureInfo("es-ES"), ignoreCase: true));
        yield return ("sort.es-ES.IgnoreCase", string.Join(", ", spanishWords));

        var turkish = CultureInfo.GetCultureInfo("tr-TR");
        yield return ("casing.tr-TR.ToUpper-i", HexCodePoints("i".ToUpper(turkish)));
        yield return ("casing.tr-TR.ToLower-ZIP", HexCodePoints("ZIP".ToLower(turkish)));
    }

    public static IEnumerable<(string Id, string Value)> RunProbeChecks(ICollationProbe probe, string idPrefix)
    {
        yield return (idPrefix.StartsWith("info.", StringComparison.Ordinal) ? $"{idPrefix}probe-source" : "info.probe-source", probe.Source);

        foreach (var culture in RulesCultures)
        {
            var length = probe.GetRulesLength(culture);
            yield return ($"{idPrefix}mechanism.rules.{culture}", length switch { null => "unavailable", 0 => "empty", _ => "present" });
        }

        foreach (var (name, culture, first, second) in ComparePairs)
        {
            var sign = probe.CompareAtSecondaryStrength(culture, first, second);
            yield return ($"{idPrefix}fix.secondary-strength.{name}", sign?.ToString(CultureInfo.InvariantCulture) ?? "unavailable");
        }
    }

    static string HexCodePoints(string text) => string.Join(" ", text.Select(character => $"U+{(int)character:X4}"));
}
