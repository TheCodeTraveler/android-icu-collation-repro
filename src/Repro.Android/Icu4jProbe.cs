using Android.Icu.Text;
using Android.Icu.Util;

namespace Repro;

// ICU4J (android.icu) is the one ICU API every Android app can call; Android builds its data from the same ICU resource bundles as the native libicu that .NET uses.
public sealed class Icu4jProbe : ICollationProbe
{
    public string Source => "icu4j";

    public int? GetRulesLength(string cultureName) =>
        Collator.GetInstance(new ULocale(cultureName)) is RuleBasedCollator collator ? collator.Rules?.Length : null;

    public int? CompareAtSecondaryStrength(string cultureName, string first, string second)
    {
        var collator = Collator.GetInstance(new ULocale(cultureName));
        if (collator is null)
        {
            return null;
        }

        collator.Strength = CollationStrength.Secondary;
        return Math.Sign(collator.Compare(first, second));
    }
}
