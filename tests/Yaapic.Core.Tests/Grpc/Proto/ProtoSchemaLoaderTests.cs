using Yaapic.Core.Grpc.Proto;
using Yaapic.TestDoubles;

namespace Yaapic.Core.Tests.Grpc.Proto;

public class ProtoSchemaLoaderTests
{
    private static Task<ProtoLoadResult> Load(InMemoryProtoSourceReader reader, string file, params string[] importPaths) =>
        new ProtoSchemaLoader(reader).LoadAsync([file], importPaths, CancellationToken.None);

    [Fact]
    public async Task Loads_a_relative_import()
    {
        var reader = new InMemoryProtoSourceReader()
            .Add("d/a.proto", "syntax = \"proto3\"; package p; import \"b.proto\"; message A { B b = 1; }")
            .Add("d/b.proto", "syntax = \"proto3\"; package p; message B {}");
        var result = await Load(reader, "d/a.proto");
        Assert.Empty(result.Errors);
        Assert.NotNull(result.Schema!.FindMessage("p.B"));
    }

    [Fact]
    public async Task Loads_an_import_through_an_import_path()
    {
        var reader = new InMemoryProtoSourceReader()
            .Add("a.proto", "syntax = \"proto3\"; package p; import \"b.proto\"; message A { B b = 1; }")
            .Add("lib/b.proto", "syntax = \"proto3\"; package p; message B {}");
        var result = await Load(reader, "a.proto", "lib");
        Assert.Empty(result.Errors);
        Assert.NotNull(result.Schema!.FindMessage("p.A"));
    }

    [Fact]
    public async Task Resolves_well_known_types()
    {
        var reader = new InMemoryProtoSourceReader().Add("a.proto", """
            syntax = "proto3"; package p;
            import "google/protobuf/timestamp.proto";
            import "google/protobuf/empty.proto";
            message A { google.protobuf.Timestamp at = 1; }
            service S { rpc Ping (google.protobuf.Empty) returns (A); }
            """);
        var result = await Load(reader, "a.proto");
        Assert.Empty(result.Errors);
        Assert.NotNull(result.Schema!.FindMethod("p.S/Ping"));
    }

    [Fact]
    public async Task Reports_a_missing_import()
    {
        var reader = new InMemoryProtoSourceReader().Add("a.proto", "syntax = \"proto3\"; import \"x.proto\";");
        var result = await Load(reader, "a.proto");
        Assert.Null(result.Schema);
        Assert.Equal("Import not found: x.proto (imported by a.proto)", Assert.Single(result.Errors));
    }

    [Fact]
    public async Task Reports_an_import_cycle()
    {
        var reader = new InMemoryProtoSourceReader()
            .Add("a.proto", "syntax = \"proto3\"; import \"b.proto\";")
            .Add("b.proto", "syntax = \"proto3\"; import \"a.proto\";");
        var result = await Load(reader, "a.proto", "");
        Assert.Contains("Import cycle: a.proto -> b.proto -> a.proto", result.Errors);
    }

    [Fact]
    public async Task Reports_a_parse_error_with_its_position()
    {
        var reader = new InMemoryProtoSourceReader().Add("a.proto", "syntax = \"proto3\";\nmessage {");
        var result = await Load(reader, "a.proto");
        Assert.Null(result.Schema);
        Assert.StartsWith("a.proto:2:", Assert.Single(result.Errors));
    }

    [Fact]
    public async Task Parses_a_file_imported_twice_once()
    {
        var reader = new InMemoryProtoSourceReader()
            .Add("a.proto", "syntax = \"proto3\"; import \"b.proto\"; import \"c.proto\";")
            .Add("b.proto", "syntax = \"proto3\"; import \"d.proto\";")
            .Add("c.proto", "syntax = \"proto3\"; import \"d.proto\";")
            .Add("d.proto", "syntax = \"proto3\"; message D {}");
        var result = await Load(reader, "a.proto", "");
        Assert.Empty(result.Errors);
        Assert.NotNull(result.Schema!.FindMessage("D"));
    }

    [Fact]
    public void Every_well_known_file_parses()
    {
        foreach (var path in WellKnownProtos.Paths)
        {
            Assert.True(WellKnownProtos.TryGet(path, out var text));
            var file = ProtoParser.Parse(text, path).File;
            Assert.Equal("google.protobuf", file.Package);
        }
    }
}
