using System.Runtime.InteropServices;

namespace Repro;

// Calls the same ICU4C functions that System.Globalization.Native calls, so the observed rule string is what .NET's ucol_getRules sees.
public sealed unsafe class Icu4cProbe : ICollationProbe
{
    const int UcolSecondary = 1;
    const int FirstIcuVersion = 44;
    const int LastIcuVersion = 99;

    readonly delegate* unmanaged<byte*, int*, nint> openCollator;
    readonly delegate* unmanaged<nint, int*, char*> getRules;
    readonly delegate* unmanaged<nint, int, void> setStrength;
    readonly delegate* unmanaged<nint, char*, int, char*, int, int> compare;
    readonly delegate* unmanaged<nint, void> closeCollator;

    Icu4cProbe(nint library, int version, string libraryName)
    {
        openCollator = (delegate* unmanaged<byte*, int*, nint>)Export(library, "ucol_open", version);
        getRules = (delegate* unmanaged<nint, int*, char*>)Export(library, "ucol_getRules", version);
        setStrength = (delegate* unmanaged<nint, int, void>)Export(library, "ucol_setStrength", version);
        compare = (delegate* unmanaged<nint, char*, int, char*, int, int>)Export(library, "ucol_strcoll", version);
        closeCollator = (delegate* unmanaged<nint, void>)Export(library, "ucol_close", version);
        Source = $"icu4c-{version}";
        LibraryName = libraryName;
    }

    public string Source { get; }

    public string LibraryName { get; }

    public static bool TryCreate(out Icu4cProbe? probe, out string detail)
    {
        probe = null;
        var attempts = new List<string>();

        foreach (var libraryName in GetLibraryNames())
        {
            nint library;
            try
            {
                library = NativeLibrary.Load(libraryName);
            }
            catch (Exception exception) when (exception is DllNotFoundException or BadImageFormatException)
            {
                attempts.Add($"{libraryName}: {exception.Message.ReplaceLineEndings(" ")}");
                continue;
            }

            for (var version = FirstIcuVersion; version <= LastIcuVersion; version++)
            {
                if (!NativeLibrary.TryGetExport(library, $"ucol_open_{version}", out _))
                {
                    continue;
                }

                probe = new Icu4cProbe(library, version, libraryName);
                detail = $"{libraryName} (ICU {version})";
                return true;
            }

            attempts.Add($"{libraryName}: loaded, no versioned ucol_open");
        }

        detail = attempts.Count == 0 ? "no ICU library could be loaded" : string.Join("; ", attempts);
        return false;
    }

    public int? GetRulesLength(string cultureName)
    {
        var collator = Open(cultureName);
        if (collator == 0)
        {
            return null;
        }

        try
        {
            int length = -1;
            getRules(collator, &length);
            return length;
        }
        finally
        {
            closeCollator(collator);
        }
    }

    public int? CompareAtSecondaryStrength(string cultureName, string first, string second)
    {
        var collator = Open(cultureName);
        if (collator == 0)
        {
            return null;
        }

        try
        {
            setStrength(collator, UcolSecondary);
            fixed (char* firstPointer = first)
            fixed (char* secondPointer = second)
            {
                return Math.Sign(compare(collator, firstPointer, first.Length, secondPointer, second.Length));
            }
        }
        finally
        {
            closeCollator(collator);
        }
    }

    // The override lets a developer point at a Homebrew ICU when running on macOS
    static IEnumerable<string> GetLibraryNames()
    {
        var overridePath = Environment.GetEnvironmentVariable("REPRO_ICU_I18N_LIBRARY");
        if (!string.IsNullOrEmpty(overridePath))
        {
            yield return overridePath;
        }

        foreach (var mappedPath in GetMappedIcuLibraryPaths().Where(IsI18nLibraryPath))
        {
            yield return mappedPath;
        }

        foreach (var directory in AndroidLibraryDirectories)
        {
            yield return $"{directory}/libicui18n.so";
        }

        yield return "libicui18n.so";

        // Android has no versioned libicui18n.so.NN names; each failed attempt adds an error line, and the combined detail overflowed logcat's line limit
        if (OperatingSystem.IsAndroid())
        {
            yield break;
        }

        for (var version = LastIcuVersion; version >= FirstIcuVersion; version--)
        {
            yield return $"libicui18n.so.{version}";
        }
    }

    static readonly string[] AndroidLibraryDirectories =
    [
        "/apex/com.android.i18n/lib64",
        "/apex/com.android.i18n/lib",
        "/apex/com.android.runtime/lib64",
        "/apex/com.android.runtime/lib",
        "/system/lib64",
        "/system/lib",
    ];

    // Logged for every cell so a failed dlopen can be compared with what the process already mapped
    public static IReadOnlyList<string> GetMappedIcuLibraryPaths()
    {
        const string mapsPath = "/proc/self/maps";
        if (!File.Exists(mapsPath))
        {
            return [];
        }

        var paths = new List<string>();
        foreach (var line in File.ReadLines(mapsPath))
        {
            var pathStart = line.IndexOf('/');
            if (pathStart < 0)
            {
                continue;
            }

            var path = line[pathStart..];
            if (path.Contains("libicu", StringComparison.Ordinal) && !paths.Contains(path))
            {
                paths.Add(path);
            }
        }

        return paths;
    }

    static bool IsI18nLibraryPath(string path) =>
        Path.GetFileName(path).StartsWith("libicui18n.so", StringComparison.Ordinal);

    static void* Export(nint library, string name, int version) =>
        (void*)NativeLibrary.GetExport(library, $"{name}_{version}");

    nint Open(string cultureName)
    {
        var locale = System.Text.Encoding.ASCII.GetBytes(cultureName.Replace('-', '_') + "\0");
        int errorCode = 0;
        fixed (byte* localePointer = locale)
        {
            var collator = openCollator(localePointer, &errorCode);
            return errorCode > 0 ? 0 : collator;
        }
    }
}
