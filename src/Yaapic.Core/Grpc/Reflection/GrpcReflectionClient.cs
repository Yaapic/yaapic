using System.Text;
using Yaapic.Core.Grpc.Calls;
using Yaapic.Core.Grpc.Schema;
using Yaapic.Core.Grpc.Wire;
using Yaapic.Core.Realtime;
using Yaapic.Localization;

namespace Yaapic.Core.Grpc.Reflection;

/// <summary>The outcome of a server reflection load.</summary>
/// <param name="Schema">The schema, or null when loading failed.</param>
/// <param name="Error">The error message, or null on success.</param>
public sealed record GrpcReflectionResult(ProtoSchema? Schema, string? Error);

/// <summary>Loads a server's schema through the gRPC server reflection protocol (ADR 0027).</summary>
/// <param name="invoker">The byte-level invoker.</param>
public sealed class GrpcReflectionClient(IGrpcInvoker invoker)
{
    private const int MaxFiles = 500;
    private const string ReflectionPrefix = "grpc.reflection.";
    private const string V1 = "grpc.reflection.v1.ServerReflection";
    private const string V1Alpha = "grpc.reflection.v1alpha.ServerReflection";

    private sealed record Outcome(ProtoSchema? Schema, string? Error, bool Unimplemented);

    private sealed record Answer(List<byte[]> Files, List<string> Services, string? ErrorMessage);

    /// <summary>Loads the schema of every service the server exposes.</summary>
    /// <param name="address">The server address.</param>
    /// <param name="metadata">The request metadata.</param>
    /// <param name="deadline">The deadline, or null for none.</param>
    /// <param name="ct">The cancellation token.</param>
    /// <returns>The schema or an error message.</returns>
    public async Task<GrpcReflectionResult> LoadAsync(
        Uri address, IReadOnlyList<GrpcMetadataEntry> metadata, TimeSpan? deadline, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(address);
        ArgumentNullException.ThrowIfNull(metadata);
        try
        {
            var outcome = await RunAsync(V1, address, metadata, deadline, ct).ConfigureAwait(false);
            if (outcome.Unimplemented)
            {
                outcome = await RunAsync(V1Alpha, address, metadata, deadline, ct).ConfigureAwait(false);
            }

            return new(outcome.Schema, outcome.Error);
        }
        catch (RealtimeConnectException e)
        {
            return new(null, Strings.RealtimeConnectFailed(e.Message));
        }
        catch (ProtoWireException e)
        {
            return new(null, Strings.GrpcReflectionInvalid(e.Message));
        }
    }

    private async Task<Outcome> RunAsync(
        string service, Uri address, IReadOnlyList<GrpcMetadataEntry> metadata, TimeSpan? deadline, CancellationToken ct)
    {
        var target = new GrpcCallTarget(address, service, "ServerReflectionInfo", MethodKind.Bidi, metadata, deadline);
        await using var call = await invoker.StartAsync(target, ct).ConfigureAwait(false);
        var answered = false;

        // Sends one request (a string field of ServerReflectionRequest) and reads exactly one answer.
        async Task<(Answer? Answer, Outcome? Failure)> AskAsync(int field, string value, string subject)
        {
            var w = new ProtoWireWriter();
            w.WriteTag(field, WireType.LengthDelimited);
            w.WriteString(value);
            await call.WriteAsync(w.ToArray(), ct).ConfigureAwait(false);
            var bytes = await call.ReadAsync(ct).ConfigureAwait(false);
            if (bytes is null)
            {
                var status = call.Status;
                return (null, new(null, Strings.GrpcReflectionFailed(status.Name, status.Detail), !answered && status.Code == 12));
            }

            answered = true;
            var answer = ParseResponse(bytes);
            return answer.ErrorMessage is { } message
                ? (null, new(null, Strings.GrpcReflectionFile(subject, message), false))
                : (answer, null);
        }

        var (listed, failure) = await AskAsync(7, "*", string.Empty).ConfigureAwait(false);
        if (failure is not null)
        {
            return failure;
        }

        var files = new Dictionary<string, ProtoFileDef>(StringComparer.Ordinal);
        var asked = new HashSet<string>(StringComparer.Ordinal);

        bool Add(Answer a)
        {
            foreach (var bytes in a.Files)
            {
                var file = DescriptorDecoder.Decode(bytes);
                files.TryAdd(file.Name, file);
            }

            return files.Count <= MaxFiles;
        }

        foreach (var name in listed!.Services.Where(s => !s.StartsWith(ReflectionPrefix, StringComparison.Ordinal)))
        {
            (var answer, failure) = await AskAsync(4, name, name).ConfigureAwait(false);
            if (failure is not null)
            {
                return failure;
            }

            if (!Add(answer!))
            {
                return TooMany();
            }
        }

        while (true)
        {
            var missing = files.Values.SelectMany(f => f.Dependencies).Where(d => !files.ContainsKey(d) && asked.Add(d)).ToList();
            if (missing.Count == 0)
            {
                break;
            }

            foreach (var dependency in missing)
            {
                (var answer, failure) = await AskAsync(3, dependency, dependency).ConfigureAwait(false);
                if (failure is not null)
                {
                    return failure;
                }

                if (!Add(answer!))
                {
                    return TooMany();
                }
            }
        }

        await call.CompleteAsync().ConfigureAwait(false);
        var (schema, errors) = ProtoSchema.Build([.. files.Values]);
        return new(schema, schema is null ? string.Join(Environment.NewLine, errors) : null, false);
    }

    private static Outcome TooMany() => new(null, Strings.GrpcReflectionTooMany(MaxFiles), false);

    private static Answer ParseResponse(byte[] data)
    {
        Answer answer = new([], [], null);
        var r = new ProtoWireReader(data);
        while (r.TryReadTag(out var number, out var wire))
        {
            if (wire != WireType.LengthDelimited)
            {
                r.Skip(wire, number);
                continue;
            }

            var value = r.ReadLengthDelimited();
            switch (number)
            {
                case 4: answer.Files.AddRange(Repeated(value, 1, static v => v.ToArray())); break;
                case 6: answer.Services.AddRange(ServiceNames(value)); break;
                case 7: answer = answer with { ErrorMessage = ErrorMessage(value) }; break;
            }
        }

        return answer;
    }

    private static List<T> Repeated<T>(ReadOnlySpan<byte> data, int field, Func<byte[], T> map)
    {
        List<T> result = [];
        var r = new ProtoWireReader(data);
        while (r.TryReadTag(out var number, out var wire))
        {
            if (number == field && wire == WireType.LengthDelimited)
            {
                result.Add(map(r.ReadLengthDelimited().ToArray()));
            }
            else
            {
                r.Skip(wire, number);
            }
        }

        return result;
    }

    private static List<string> ServiceNames(ReadOnlySpan<byte> data) =>
        [.. Repeated(data, 1, static s => Repeated(s, 1, static n => Encoding.UTF8.GetString(n)).FirstOrDefault() ?? string.Empty)];

    private static string ErrorMessage(ReadOnlySpan<byte> data) =>
        Repeated(data, 2, static m => Encoding.UTF8.GetString(m)).FirstOrDefault() ?? string.Empty;
}
