using System.Text;
using Yaapic.Composition;
using Yaapic.Core.Plugins.Manifest;
using Yaapic.Core.Plugins.Packages;
using Yaapic.Core.Plugins.State;
using Yaapic.Infrastructure.Import;
using Yaapic.Infrastructure.Plugins;
using Yaapic.Localization;

namespace Yaapic.Cli;

/// <summary>The <c>plugin</c> command: validates and packs a plugin (ADR 0033, "Command-line runner").</summary>
internal static class PluginCommand
{
    /// <summary>Validates a plugin and, for <c>pack</c>, writes its package.</summary>
    /// <param name="args">The parsed arguments.</param>
    /// <param name="stdout">Standard output.</param>
    /// <param name="stderr">Standard error.</param>
    /// <param name="currentDirectory">Directory that relative paths resolve against.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The process exit code: 0 valid, 1 invalid, 3 unreadable input.</returns>
    public static async Task<int> ExecuteAsync(PluginArguments args, TextWriter stdout, TextWriter stderr, string currentDirectory, CancellationToken ct)
    {
        var path = Path.GetFullPath(args.Path, currentDirectory);
        if (args.Pack && !Directory.Exists(path))
        {
            stderr.WriteLine($"error: '{path}' is not a folder");
            return (int)CliExitCode.Input;
        }

        var isFolder = Directory.Exists(path);
        if (!isFolder && !File.Exists(path))
        {
            stderr.WriteLine($"error: '{path}' does not exist");
            return (int)CliExitCode.Input;
        }

        var problems = new List<string>();
        var warnings = new List<string>();
        PluginPackage? package = null;
        if (isFolder)
        {
            var folder = await FilePluginFolderStore.ReadFolderAsync(PluginLocation.User, Path.GetFileName(path), path, ct);
            problems.AddRange(folder.Problems);
            package = folder.Package;
        }
        else
        {
            try
            {
                package = await new ZipPluginPackageReader().ReadAsync(path, ct);
            }
            catch (PluginPackageException ex)
            {
                problems.Add(ex.Message);
            }
        }

        PluginManifest? manifest = null;
        if (package is not null)
        {
            manifest = ReadManifest(package, isFolder ? Path.GetFileName(path) : null, problems, warnings);
        }

        foreach (var problem in problems)
        {
            stdout.WriteLine(problem);
        }

        if (problems.Count > 0 || manifest is null || package is null)
        {
            foreach (var warning in warnings)
            {
                stdout.WriteLine($"warning: {warning}");
            }

            return (int)CliExitCode.Failures;
        }

        stdout.WriteLine($"OK {manifest.Id} {manifest.Version}");
        foreach (var warning in warnings)
        {
            stdout.WriteLine($"warning: {warning}");
        }

        return args.Pack ? await PackAsync(args, manifest, package, currentDirectory, stdout, stderr, ct) : (int)CliExitCode.Success;
    }

    private static PluginManifest? ReadManifest(PluginPackage package, string? folderName, List<string> problems, List<string> warnings)
    {
        var file = package.Find(PluginPackageRules.ManifestFileName);
        if (file is null)
        {
            problems.Add(Strings.PluginPkgNoManifest);
            return null;
        }

        var result = new PluginManifestParser(new VYamlTreeReader()).Parse(Encoding.UTF8.GetString(file.Content.Span));
        problems.AddRange(result.Errors);
        warnings.AddRange(result.Warnings);
        if (result.Manifest is not { } manifest)
        {
            return null;
        }

        if (folderName is not null && manifest.Id != folderName)
        {
            problems.Add(Strings.PluginCatalogFolderName(manifest.Id));
        }

        if (manifest.Runtime is { } runtime && package.Find(runtime.Entry) is null)
        {
            problems.Add(Strings.PluginCatalogEntryMissing(runtime.Entry));
        }

        var version = AppComposition.CreateAppInfo().Version;
        if (!manifest.YaapicRange.Includes(version))
        {
            warnings.Add(Strings.PluginCatalogNeedsYaapic(manifest.YaapicRange, version));
        }

        return manifest;
    }

    private static async Task<int> PackAsync(
        PluginArguments args, PluginManifest manifest, PluginPackage package, string currentDirectory, TextWriter stdout, TextWriter stderr, CancellationToken ct)
    {
        var target = Path.GetFullPath(args.Output ?? $"{manifest.Id}-{manifest.Version}.yaapic-plugin", currentDirectory);
        try
        {
            if (Path.GetDirectoryName(target) is { Length: > 0 } dir)
            {
                Directory.CreateDirectory(dir);
            }

            await new ZipPluginPackageWriter().WriteAsync(package, target, ct);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            stderr.WriteLine($"error: cannot write the package '{target}': {ex.Message}");
            return (int)CliExitCode.Input;
        }

        stdout.WriteLine(target);
        stdout.WriteLine(PluginContentHash.Compute(package.Files));
        return (int)CliExitCode.Success;
    }
}
