using System.Diagnostics.CodeAnalysis;
using Yaapic.Localization;

namespace Yaapic.Core.Plugins.Packages;

/// <summary>The pure checks every plugin file list passes (ADR 0034).</summary>
public static class PluginPackageRules
{
    /// <summary>The most files a plugin may hold.</summary>
    public const int MaxFiles = 200;

    /// <summary>The most uncompressed bytes a plugin may hold.</summary>
    public const long MaxTotalBytes = 10 * 1024 * 1024;

    /// <summary>The most bytes one file may hold.</summary>
    public const long MaxFileBytes = 5 * 1024 * 1024;

    /// <summary>The highest compression ratio accepted for an archive entry.</summary>
    public const int MaxCompressionRatio = 100;

    /// <summary>The most characters in a path segment.</summary>
    public const int MaxSegmentLength = 100;

    /// <summary>The most characters in a path.</summary>
    public const int MaxPathLength = 260;

    /// <summary>The manifest file name, at the plugin root.</summary>
    public const string ManifestFileName = "plugin.yaml";

    private const string ForbiddenChars = ":*?\"<>|";

    /// <summary>Checks one entry path against every path rule.</summary>
    /// <param name="path">The relative path.</param>
    /// <param name="error">The localised reason when unsafe, otherwise <see langword="null"/>.</param>
    /// <returns><see langword="true"/> when the path is safe.</returns>
    public static bool IsSafePath(string path, [NotNullWhen(false)] out string? error)
    {
        error = Violation(path);
        return error is null;
    }

    /// <summary>Checks the entries of a plugin and returns every problem.</summary>
    /// <param name="entries">The entry paths and uncompressed sizes.</param>
    /// <returns>The localised problems, empty when valid.</returns>
    public static IReadOnlyList<string> Check(IReadOnlyList<(string Path, long Size)> entries)
    {
        var problems = new List<string>();
        var seen = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        long total = 0;
        var hasManifest = false;
        foreach (var (path, size) in entries)
        {
            if (!IsSafePath(path, out var error))
            {
                problems.Add(error);
            }

            if (seen.TryGetValue(path, out var other))
            {
                problems.Add(Strings.PluginPkgCaseDuplicate(other, path));
            }
            else
            {
                seen[path] = path;
            }

            if (size > MaxFileBytes)
            {
                problems.Add(Strings.PluginPkgFileTooLarge(path));
            }

            total += size;
            hasManifest |= string.Equals(path, ManifestFileName, StringComparison.Ordinal);
        }

        if (entries.Count > MaxFiles)
        {
            problems.Add(Strings.PluginPkgTooManyFiles);
        }

        if (total > MaxTotalBytes)
        {
            problems.Add(Strings.PluginPkgTooLarge);
        }

        if (!hasManifest)
        {
            problems.Add(Strings.PluginPkgNoManifest);
        }

        return problems;
    }

    private static string? Violation(string path)
    {
        if (path.Length == 0)
        {
            return Strings.PluginPkgPathEmpty(path);
        }

        if (path.Contains('\\'))
        {
            return Strings.PluginPkgPathBackslash(path);
        }

        if (path[0] == '/')
        {
            return Strings.PluginPkgPathLeadingSlash(path);
        }

        if (path.Length >= 2 && char.IsAsciiLetter(path[0]) && path[1] == ':')
        {
            return Strings.PluginPkgPathDrive(path);
        }

        if (path.Length > MaxPathLength)
        {
            return Strings.PluginPkgPathLong(path);
        }

        foreach (var segment in path.Split('/'))
        {
            var reason = SegmentViolation(path, segment);
            if (reason is not null)
            {
                return reason;
            }
        }

        return null;
    }

    private static string? SegmentViolation(string path, string segment)
    {
        if (segment.Length == 0)
        {
            return Strings.PluginPkgPathEmpty(path);
        }

        if (segment is "." or "..")
        {
            return Strings.PluginPkgPathDot(path);
        }

        if (segment.Length > MaxSegmentLength)
        {
            return Strings.PluginPkgPathSegmentLong(path);
        }

        foreach (var c in segment)
        {
            if (char.IsControl(c) || ForbiddenChars.Contains(c))
            {
                return Strings.PluginPkgPathChar(path);
            }
        }

        var dot = segment.IndexOf('.');
        return IsReservedName(dot < 0 ? segment : segment[..dot]) ? Strings.PluginPkgPathReserved(path) : null;
    }

    private static bool IsReservedName(string name) =>
        name.ToUpperInvariant() is "CON" or "PRN" or "AUX" or "NUL"
            or "COM1" or "COM2" or "COM3" or "COM4" or "COM5" or "COM6" or "COM7" or "COM8" or "COM9"
            or "LPT1" or "LPT2" or "LPT3" or "LPT4" or "LPT5" or "LPT6" or "LPT7" or "LPT8" or "LPT9";
}
