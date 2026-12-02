using Yaapic.Core.Grpc.Schema;
using Yaapic.Localization;

namespace Yaapic.Core.Grpc.Proto;

/// <summary>Loads <c>.proto</c> files with their imports and builds the resolved schema.</summary>
/// <param name="reader">Reads the files.</param>
public sealed class ProtoSchemaLoader(IProtoSourceReader reader)
{
    private const int MaxFiles = 500;

    /// <summary>Loads the root files and everything they import.</summary>
    /// <param name="files">The root files, used as given.</param>
    /// <param name="importPaths">Extra import directories, searched after the importing file's folder.</param>
    /// <param name="ct">Cancellation.</param>
    /// <returns>The schema or the errors.</returns>
    public async Task<ProtoLoadResult> LoadAsync(IReadOnlyList<string> files, IReadOnlyList<string> importPaths,
        CancellationToken ct)
    {
        var state = new LoadState();
        foreach (var file in files)
        {
            ProtoSource? source;
            try
            {
                source = await reader.ReadAsync(file, [], ct).ConfigureAwait(false);
            }
            catch (IOException ex)
            {
                state.Errors.Add(ex.Message);
                continue;
            }

            if (source is null)
                state.Errors.Add(Strings.ProtoFileNotFound(file));
            else
                await VisitAsync(file, source, [], importPaths, state, ct).ConfigureAwait(false);
        }

        if (state.Errors.Count > 0)
            return new ProtoLoadResult(null, state.Errors, state.Warnings);
        var (schema, errors) = ProtoSchema.Build(state.Defs);
        return new ProtoLoadResult(schema, errors, state.Warnings);
    }

    private async Task VisitAsync(string name, ProtoSource source, List<string> chain, IReadOnlyList<string> importPaths,
        LoadState state, CancellationToken ct)
    {
        if (chain.Contains(source.ResolvedPath))
        {
            var start = state.Names[source.ResolvedPath];
            var names = chain.Select(c => state.Names[c]).SkipWhile(n => n != start).Append(start);
            state.Errors.Add(Strings.ProtoImportCycle(string.Join(" -> ", names)));
            return;
        }

        if (!state.Done.Add(source.ResolvedPath))
            return;
        if (state.Done.Count > MaxFiles)
        {
            state.Errors.Add(Strings.ProtoTooManyFiles(MaxFiles));
            return;
        }

        state.Names[source.ResolvedPath] = name;
        ProtoParseResult parsed;
        try
        {
            parsed = ProtoParser.Parse(source.Text, name);
        }
        catch (ProtoParseException ex)
        {
            state.Errors.Add(ex.Message);
            return;
        }

        state.Defs.Add(parsed.File);
        state.Warnings.AddRange(parsed.Warnings);
        chain.Add(source.ResolvedPath);
        foreach (var import in parsed.File.Dependencies)
        {
            ProtoSource? dep;
            if (WellKnownProtos.TryGet(import, out var text))
                dep = new ProtoSource("wkt:" + import, text);
            else
            {
                var dirs = new List<string>();
                if (Path.GetDirectoryName(source.ResolvedPath) is { Length: > 0 } dir)
                    dirs.Add(dir);
                dirs.AddRange(importPaths);
                try
                {
                    dep = await reader.ReadAsync(import, dirs, ct).ConfigureAwait(false);
                }
                catch (IOException ex)
                {
                    state.Errors.Add(ex.Message);
                    continue;
                }
            }

            if (dep is null)
                state.Errors.Add(Strings.ProtoImportNotFound(import, name));
            else
                await VisitAsync(import, dep, chain, importPaths, state, ct).ConfigureAwait(false);
        }

        chain.RemoveAt(chain.Count - 1);
    }

    private sealed class LoadState
    {
        public List<ProtoFileDef> Defs { get; } = [];
        public List<string> Errors { get; } = [];
        public List<string> Warnings { get; } = [];
        public HashSet<string> Done { get; } = new(StringComparer.Ordinal);
        public Dictionary<string, string> Names { get; } = new(StringComparer.Ordinal);
    }
}
