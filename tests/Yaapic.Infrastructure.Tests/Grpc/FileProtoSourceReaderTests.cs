using Yaapic.Core.Grpc.Proto;
using Yaapic.Infrastructure.Grpc;

namespace Yaapic.Infrastructure.Tests.Grpc;

public sealed class FileProtoSourceReaderTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("yaapic-proto").FullName;
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public void Dispose() => Directory.Delete(_root, true);

    private string Write(string relative, string text)
    {
        var full = Path.GetFullPath(relative, _root);
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        File.WriteAllText(full, text);
        return full;
    }

    [Fact]
    public async Task Relative_and_absolute_root_files_are_read()
    {
        var full = Write("a/root.proto", "syntax = \"proto3\";");
        var reader = new FileProtoSourceReader(_root);

        var relative = await reader.ReadAsync("a/root.proto", [], Ct);
        var absolute = await reader.ReadAsync(full, [], Ct);

        Assert.Equal(full, relative!.ResolvedPath);
        Assert.Equal(full, absolute!.ResolvedPath);
        Assert.Equal("syntax = \"proto3\";", relative.Text);
    }

    [Fact]
    public async Task Search_directories_are_tried_in_order()
    {
        Write("one/dep.proto", "one");
        Write("two/dep.proto", "two");
        Write("two/only.proto", "only");
        var reader = new FileProtoSourceReader(_root);

        Assert.Equal("one", (await reader.ReadAsync("dep.proto", ["one", "two"], Ct))!.Text);
        Assert.Equal("only", (await reader.ReadAsync("only.proto", ["one", Path.Combine(_root, "two")], Ct))!.Text);
    }

    [Fact]
    public async Task Import_is_found_in_the_importing_files_folder_through_the_loader()
    {
        Write("api/root.proto", "syntax = \"proto3\"; import \"dep.proto\"; message A { B b = 1; }");
        Write("api/dep.proto", "syntax = \"proto3\"; message B {}");
        var loader = new ProtoSchemaLoader(new FileProtoSourceReader(_root));

        var result = await loader.LoadAsync(["api/root.proto"], [], Ct);

        Assert.Empty(result.Errors);
        Assert.NotNull(result.Schema);
    }

    [Fact]
    public async Task Missing_file_returns_null()
    {
        Assert.Null(await new FileProtoSourceReader(_root).ReadAsync("nope.proto", [], Ct));
        Assert.Null(await new FileProtoSourceReader(_root).ReadAsync("nope.proto", ["x"], Ct));
    }

    [Fact]
    public async Task Bom_is_removed()
    {
        var full = Path.Combine(_root, "bom.proto");
        File.WriteAllBytes(full, [0xEF, 0xBB, 0xBF, (byte)'h', (byte)'i']);

        Assert.Equal("hi", (await new FileProtoSourceReader(_root).ReadAsync("bom.proto", [], Ct))!.Text);
    }

    [Fact]
    public async Task Five_mebibyte_file_is_reported_as_an_error_by_the_loader()
    {
        File.WriteAllBytes(Path.Combine(_root, "big.proto"), new byte[5 * 1024 * 1024]);
        var loader = new ProtoSchemaLoader(new FileProtoSourceReader(_root));

        var result = await loader.LoadAsync(["big.proto"], [], Ct);

        Assert.Null(result.Schema);
        Assert.Contains("big.proto", Assert.Single(result.Errors));
    }
}
