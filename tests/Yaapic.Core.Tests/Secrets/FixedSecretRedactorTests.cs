using Yaapic.Core.Secrets;

namespace Yaapic.Core.Tests;

public class FixedSecretRedactorTests
{
    [Fact]
    public void Masks_a_value_inside_text()
    {
        Assert.Equal("token=•••• end", new FixedSecretRedactor(["s3cret"]).Redact("token=s3cret end"));
    }

    [Fact]
    public void Ignores_short_values()
    {
        Assert.Equal("abc abc", new FixedSecretRedactor(["abc"]).Redact("abc abc"));
    }

    [Fact]
    public void Masks_the_longer_overlapping_value_whole()
    {
        Assert.Equal("••••", new FixedSecretRedactor(["pass", "password"]).Redact("password"));
    }

    [Fact]
    public void Empty_text_and_no_values_are_unchanged()
    {
        var r = new FixedSecretRedactor(["secret"]);
        Assert.Equal("", r.Redact(""));
        Assert.Null(r.Redact(null!));
        Assert.Equal("secret", new FixedSecretRedactor([]).Redact("secret"));
    }
}
