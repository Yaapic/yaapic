using Yaapic.Core.Realtime;
using Yaapic.Domain.Http;

namespace Yaapic.Core.Tests.Realtime;

public class PayloadCodecTests
{
    [Fact]
    public void Text_is_sent_as_typed()
    {
        var r = PayloadCodec.Encode("a b", MessageFormat.Text);
        Assert.Equal("a b", r.Text);
        Assert.Null(r.Binary);
        Assert.Null(r.Error);
    }

    [Fact]
    public void Json_is_sent_as_typed_when_valid()
    {
        var r = PayloadCodec.Encode("{ \"a\":1 }", MessageFormat.Json);
        Assert.Equal("{ \"a\":1 }", r.Text);
        Assert.Null(r.Error);
    }

    [Fact]
    public void Json_that_does_not_parse_is_an_error()
    {
        var r = PayloadCodec.Encode("{", MessageFormat.Json);
        Assert.Null(r.Text);
        Assert.StartsWith("The message is not valid JSON: ", r.Error);
    }

    [Fact]
    public void Base64_is_decoded_to_bytes()
    {
        var r = PayloadCodec.Encode("AQID", MessageFormat.Base64);
        Assert.Equal(new byte[] { 1, 2, 3 }, r.Binary);
        Assert.Null(r.Error);
    }

    [Fact]
    public void Invalid_base64_is_an_error()
    {
        var r = PayloadCodec.Encode("***", MessageFormat.Base64);
        Assert.Equal("The message is not valid Base64.", r.Error);
        Assert.Null(r.Binary);
    }

    [Fact]
    public void Pretty_indents_json_and_leaves_other_text()
    {
        Assert.Contains("\n", PayloadCodec.Pretty("{\"a\":1}"));
        Assert.Equal("not json", PayloadCodec.Pretty("not json"));
    }

    [Fact]
    public void HexDump_of_20_bytes_is_exact()
    {
        var data = new byte[20];
        for (var i = 0; i < 20; i++)
        {
            data[i] = (byte)(0x41 + i);
        }

        data[1] = 0;
        var expected =
            "00000000  41 00 43 44 45 46 47 48 49 4a 4b 4c 4d 4e 4f 50  A.CDEFGHIJKLMNOP\n" +
            "00000010  51 52 53 54                                      QRST";
        Assert.Equal(expected, PayloadCodec.HexDump(data));
    }

    [Fact]
    public void HexDump_stops_at_maxBytes()
    {
        Assert.Single(PayloadCodec.HexDump(new byte[100], 16).Split('\n'));
    }

    [Fact]
    public void Utf8_decoding_is_strict()
    {
        Assert.True(PayloadCodec.TryDecodeUtf8("hé"u8, out var text));
        Assert.Equal("hé", text);
        Assert.False(PayloadCodec.TryDecodeUtf8(new byte[] { 0xFF, 0xFE }, out var bad));
        Assert.Equal(string.Empty, bad);
    }
}
