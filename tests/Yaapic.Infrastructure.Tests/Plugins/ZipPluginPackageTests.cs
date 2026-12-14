using System.IO.Compression;
using Yaapic.Core.Plugins.Packages;
using Yaapic.Infrastructure.Plugins;

namespace Yaapic.Infrastructure.Tests.Plugins;

public sealed class ZipPluginPackageTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "yaapic-zip-" + Guid.NewGuid().ToString("N"));

    public ZipPluginPackageTests() => Directory.CreateDirectory(_dir);

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    private string Build(Action<ZipArchive> fill)
    {
        var path = Path.Combine(_dir, Guid.NewGuid().ToString("N") + ".yaapic-plugin");
        using (var zip = ZipFile.Open(path, ZipArchiveMode.Create))
        {
            fill(zip);
        }

        return path;
    }

    private static void Add(ZipArchive zip, string name, byte[] data, CompressionLevel level = CompressionLevel.Optimal)
    {
        using var s = zip.CreateEntry(name, level).Open();
        s.Write(data);
    }

    private static void Manifest(ZipArchive zip) => Add(zip, "plugin.yaml", "id: x\n"u8.ToArray());

    private Task<PluginPackage> Read(string path) => new ZipPluginPackageReader().ReadAsync(path, TestContext.Current.CancellationToken);

    [Fact]
    public async Task Reads_a_valid_package()
    {
        var package = await Read(Build(z =>
        {
            Manifest(z);
            z.CreateEntry("src/");
            Add(z, "src/main.js", "1"u8.ToArray());
        }));
        Assert.Equal(["plugin.yaml", "src/main.js"], package.Files.Select(f => f.Path));
    }

    [Theory]
    [InlineData("../evil.js")]
    [InlineData("/abs.js")]
    [InlineData("a\\b.js")]
    public async Task Unsafe_paths_are_refused(string name)
    {
        var path = Build(z =>
        {
            Manifest(z);
            Add(z, name, "x"u8.ToArray());
        });
        await Assert.ThrowsAsync<PluginPackageException>(() => Read(path));
    }

    [Fact]
    public async Task A_symlink_entry_is_refused()
    {
        var path = Build(z =>
        {
            Manifest(z);
            z.CreateEntry("link").ExternalAttributes = unchecked((int)0xA1FF0000);
        });
        var ex = await Assert.ThrowsAsync<PluginPackageException>(() => Read(path));
        Assert.Contains("Symbolic links", ex.Message);
    }

    [Fact]
    public async Task Too_many_entries_are_refused()
    {
        var path = Build(z =>
        {
            Manifest(z);
            for (var i = 0; i < 200; i++)
            {
                Add(z, $"f{i}.txt", [1]);
            }
        });
        await Assert.ThrowsAsync<PluginPackageException>(() => Read(path));
    }

    [Fact]
    public async Task A_lying_header_cannot_inflate_past_the_file_limit()
    {
        var path = Build(z =>
        {
            Manifest(z);
            Add(z, "big.bin", new byte[(int)PluginPackageRules.MaxFileBytes + 1000]);
        });
        // Patch the uncompressed size to 10 in the local header and the central directory.
        var bytes = File.ReadAllBytes(path);
        var size = BitConverter.GetBytes((uint)PluginPackageRules.MaxFileBytes + 1000);
        var ten = BitConverter.GetBytes(10u);
        for (var i = 0; i < bytes.Length - 4; i++)
        {
            if (bytes.AsSpan(i, 4).SequenceEqual(size))
            {
                ten.CopyTo(bytes, i);
            }
        }

        File.WriteAllBytes(path, bytes);
        await Assert.ThrowsAsync<PluginPackageException>(() => Read(path));
    }

    [Fact]
    public async Task A_high_compression_ratio_is_refused()
    {
        var path = Build(z =>
        {
            Manifest(z);
            Add(z, "zeros.bin", new byte[1024 * 1024]);
        });
        var ex = await Assert.ThrowsAsync<PluginPackageException>(() => Read(path));
        Assert.Contains("zeros.bin", ex.Message);
    }

    [Fact]
    public async Task A_non_zip_is_refused()
    {
        var path = Path.Combine(_dir, "x.yaapic-plugin");
        await File.WriteAllTextAsync(path, "hello", TestContext.Current.CancellationToken);
        await Assert.ThrowsAsync<PluginPackageException>(() => Read(path));
    }

    [Fact]
    public async Task A_package_without_manifest_is_refused()
    {
        var path = Build(z => Add(z, "a.js", "x"u8.ToArray()));
        await Assert.ThrowsAsync<PluginPackageException>(() => Read(path));
    }

    [Fact]
    public async Task The_writer_is_deterministic_and_reads_back_equal()
    {
        var package = new PluginPackage([new PluginFile("src/b.js", "bb"u8.ToArray()), new PluginFile("plugin.yaml", "id: x\n"u8.ToArray())]);
        var writer = new ZipPluginPackageWriter();
        var ct = TestContext.Current.CancellationToken;
        var one = Path.Combine(_dir, "1.yaapic-plugin");
        var two = Path.Combine(_dir, "2.yaapic-plugin");
        await writer.WriteAsync(package, one, ct);
        await Task.Delay(1100, ct);
        await writer.WriteAsync(package, two, ct);
        Assert.Equal(await File.ReadAllBytesAsync(one, ct), await File.ReadAllBytesAsync(two, ct));
        var back = await Read(one);
        Assert.Equal(["plugin.yaml", "src/b.js"], back.Files.Select(f => f.Path));
        Assert.True(back.Find("src/b.js")!.Content.Span.SequenceEqual("bb"u8));
        Assert.Single(Directory.GetFiles(_dir, "1.*"));
    }
}
