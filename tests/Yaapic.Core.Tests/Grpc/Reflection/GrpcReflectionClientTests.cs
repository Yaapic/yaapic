using System.Text;
using Yaapic.Core.Grpc.Reflection;
using Yaapic.Core.Grpc.Wire;
using Yaapic.TestDoubles;

namespace Yaapic.Core.Tests.Grpc.Reflection;

public class GrpcReflectionClientTests
{
    private static readonly Uri Address = new("http://localhost:5000");

    private readonly FakeGrpcInvoker _invoker = new();

    private static void Str(ProtoWireWriter w, int field, string value)
    {
        w.WriteTag(field, WireType.LengthDelimited);
        w.WriteString(value);
    }

    private static void Sub(ProtoWireWriter w, int field, Action<ProtoWireWriter> body)
    {
        w.WriteTag(field, WireType.LengthDelimited);
        var inner = w.BeginLengthDelimited();
        body(inner);
        inner.EndLengthDelimited();
    }

    private static void Field(ProtoWireWriter m, string name, int type, string? typeName)
    {
        Sub(m, 2, f =>
        {
            Str(f, 1, name);
            f.WriteTag(3, WireType.Varint);
            f.WriteVarint(1);
            f.WriteTag(4, WireType.Varint);
            f.WriteVarint(1);
            f.WriteTag(5, WireType.Varint);
            f.WriteVarint((ulong)type);
            if (typeName is not null)
                Str(f, 6, typeName);
        });
    }

    private static byte[] DepFile()
    {
        var w = new ProtoWireWriter();
        Str(w, 1, "dep.proto");
        Str(w, 2, "d");
        Sub(w, 4, m => { Str(m, 1, "Item"); Field(m, "s", 9, null); });
        Str(w, 12, "proto3");
        return w.ToArray();
    }

    private static byte[] MainFile()
    {
        var w = new ProtoWireWriter();
        Str(w, 1, "main.proto");
        Str(w, 2, "t");
        Str(w, 3, "dep.proto");
        Sub(w, 4, m => { Str(m, 1, "Req"); Field(m, "item", 11, ".d.Item"); });
        Sub(w, 6, s =>
        {
            Str(s, 1, "Svc");
            Sub(s, 2, m => { Str(m, 1, "Get"); Str(m, 2, ".t.Req"); Str(m, 3, ".t.Req"); });
        });
        Str(w, 12, "proto3");
        return w.ToArray();
    }

    private static byte[] Files(params byte[][] files)
    {
        var w = new ProtoWireWriter();
        Sub(w, 4, r =>
        {
            foreach (var f in files)
            {
                r.WriteTag(1, WireType.LengthDelimited);
                r.WriteBytes(f);
            }
        });
        return w.ToArray();
    }

    private static byte[] Services(params string[] names)
    {
        var w = new ProtoWireWriter();
        Sub(w, 6, l =>
        {
            foreach (var n in names)
                Sub(l, 1, s => Str(s, 1, n));
        });
        return w.ToArray();
    }

    private static byte[] Error(string message)
    {
        var w = new ProtoWireWriter();
        Sub(w, 7, e =>
        {
            e.WriteTag(1, WireType.Varint);
            e.WriteVarint(5);
            Str(e, 2, message);
        });
        return w.ToArray();
    }

    private static (int Field, string Value) Parse(byte[] request)
    {
        var r = new ProtoWireReader(request);
        r.TryReadTag(out var number, out _);
        return (number, Encoding.UTF8.GetString(r.ReadLengthDelimited()));
    }

    private static byte[]? Server(byte[] request)
    {
        var (field, value) = Parse(request);
        return (field, value) switch
        {
            (7, _) => Services("t.Svc", "grpc.reflection.v1.ServerReflection"),
            (4, "t.Svc") => Files(MainFile()),
            (3, "dep.proto") => Files(DepFile()),
            _ => Error("not found"),
        };
    }

    private Task<GrpcReflectionResult> LoadAsync() =>
        new GrpcReflectionClient(_invoker).LoadAsync(Address, [], null, CancellationToken.None);

    [Fact]
    public async Task Resolves_services_across_files_and_skips_the_reflection_service()
    {
        _invoker.Call.Responder = Server;
        var result = await LoadAsync();
        Assert.Null(result.Error);
        Assert.NotNull(result.Schema!.FindMethod("t.Svc/Get"));
        Assert.NotNull(result.Schema.FindMessage("d.Item"));
        Assert.Single(result.Schema.Services);
        Assert.Equal("grpc.reflection.v1.ServerReflection", _invoker.Targets[0].ServiceFullName);
        Assert.Equal("ServerReflectionInfo", _invoker.Targets[0].MethodName);
        Assert.Equal([(7, "*"), (4, "t.Svc"), (3, "dep.proto")], _invoker.Call.Written.Select(Parse));
        Assert.True(_invoker.Call.RequestsCompleted);
    }

    [Fact]
    public async Task Requests_are_the_exact_reflection_messages()
    {
        _invoker.Call.Responder = Server;
        await LoadAsync();
        Assert.Equal([0x3A, 0x01, (byte)'*'], _invoker.Call.Written[0]);
        Assert.Equal([0x22, 0x05, .. "t.Svc"u8.ToArray()], _invoker.Call.Written[1]);
        Assert.Equal([0x1A, 0x09, .. "dep.proto"u8.ToArray()], _invoker.Call.Written[2]);
    }

    [Fact]
    public async Task Falls_back_to_v1alpha_when_v1_is_unimplemented()
    {
        var v1 = new FakeGrpcCall();
        v1.Responder = _ =>
        {
            v1.Finish(new(12, "no"));
            return null;
        };
        _invoker.NextCalls.Enqueue(v1);
        _invoker.Call.Responder = Server;
        var result = await LoadAsync();
        Assert.Null(result.Error);
        Assert.Equal(["grpc.reflection.v1.ServerReflection", "grpc.reflection.v1alpha.ServerReflection"],
            _invoker.Targets.Select(t => t.ServiceFullName));
    }

    [Fact]
    public async Task Reports_an_error_response_for_a_dependency()
    {
        _invoker.Call.Responder = request => Parse(request) is (3, _) ? Error("gone") : Server(request);
        var result = await LoadAsync();
        Assert.Null(result.Schema);
        Assert.Contains("dep.proto", result.Error);
        Assert.Contains("gone", result.Error);
    }

    [Fact]
    public async Task Reports_a_final_error_status()
    {
        _invoker.Call.Responder = _ =>
        {
            _invoker.Call.Finish(new(14, "down"));
            return null;
        };
        var result = await LoadAsync();
        Assert.Null(result.Schema);
        Assert.Contains("UNAVAILABLE", result.Error);
        Assert.Contains("down", result.Error);
        Assert.Single(_invoker.Targets);
    }
}
