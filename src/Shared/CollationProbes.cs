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

    // IgnoreKanaType and IgnoreWidth together make .NET skip the rebuild-from-rule-string path, so the locale tailoring survives IgnoreCase
    const CompareOptions IgnoreCaseWithoutRuleRebuild = CompareOptions.IgnoreCase | CompareOptions.IgnoreKanaType | CompareOptions.IgnoreWidth;

    static readonly (string Name, string Culture, string Source, string Value)[] IndexOfCases =
    [
        ("tr-I-in-dotless-i", "tr-TR", "I", "ı"),
        ("sk-h-in-chata", "sk-SK", "chata", "h"),
    ];

    static readonly string[] SpanishWords = ["año", "anzuelo", "Ñandú", "nube"];

    public static IEnumerable<(string Id, string Value)> RunDotnetChecks()
    {
        foreach (var (name, culture, first, second) in ComparePairs)
        {
            var compareInfo = CultureInfo.GetCultureInfo(culture).CompareInfo;
            yield return ($"compare.{name}.None", Math.Sign(compareInfo.Compare(first, second, CompareOptions.None)).ToString(CultureInfo.InvariantCulture));
            yield return ($"compare.{name}.IgnoreCase", Math.Sign(compareInfo.Compare(first, second, CompareOptions.IgnoreCase)).ToString(CultureInfo.InvariantCulture));
        }

        foreach (var (name, culture, first, second) in ComparePairs)
        {
            var compareInfo = CultureInfo.GetCultureInfo(culture).CompareInfo;
            yield return ($"workaround.compare.{name}", Math.Sign(compareInfo.Compare(first, second, IgnoreCaseWithoutRuleRebuild)).ToString(CultureInfo.InvariantCulture));
        }

        foreach (var (name, culture, source, value) in IndexOfCases)
        {
            var compareInfo = CultureInfo.GetCultureInfo(culture).CompareInfo;
            yield return ($"indexof.{name}.IgnoreCase", compareInfo.IndexOf(source, value, CompareOptions.IgnoreCase).ToString(CultureInfo.InvariantCulture));
            yield return ($"workaround.indexof.{name}", compareInfo.IndexOf(source, value, IgnoreCaseWithoutRuleRebuild).ToString(CultureInfo.InvariantCulture));
        }

        var spanishCompareInfo = CultureInfo.GetCultureInfo("es-ES").CompareInfo;
        yield return ("sort.es-ES.IgnoreCase", SortSpanishWords(spanishCompareInfo, CompareOptions.IgnoreCase));
        yield return ("workaround.sort.es-ES", SortSpanishWords(spanishCompareInfo, IgnoreCaseWithoutRuleRebuild));

        var turkish = CultureInfo.GetCultureInfo("tr-TR");
        yield return ("casing.tr-TR.ToUpper-i", HexCodePoints("i".ToUpper(turkish)));
        yield return ("casing.tr-TR.ToLower-ZIP", HexCodePoints("ZIP".ToLower(turkish)));
    }

    public static IEnumerable<(string Id, string Value)> RunProbeChecks(ICollationProbe probe, string idPrefix)
    {
        yield return ($"info.{idPrefix}probe-source", probe.Source);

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

    static string SortSpanishWords(CompareInfo compareInfo, CompareOptions options)
    {
        var words = SpanishWords.ToList();
        words.Sort((first, second) => compareInfo.Compare(first, second, options));
        return string.Join(", ", words);
    }

    static string HexCodePoints(string text) => string.Join(" ", text.Select(character => $"U+{(int)character:X4}"));
}
