namespace Repro;

public interface ICollationProbe
{
    string Source { get; }

    /// <returns>The length of the collation rule string, or null when it cannot be read.</returns>
    int? GetRulesLength(string cultureName);

    /// <returns>The sign of the comparison at secondary strength, or null when it cannot be run.</returns>
    int? CompareAtSecondaryStrength(string cultureName, string first, string second);
}
