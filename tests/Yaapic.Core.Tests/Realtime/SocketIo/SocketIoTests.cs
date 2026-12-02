using Yaapic.Core.Realtime.SocketIo;
using Yaapic.Domain.Http;

namespace Yaapic.Core.Tests.Realtime.SocketIo;

public class SocketIoTests
{
    [Theory]
    [InlineData("0{\"a\":1}", EngineIoPacketType.Open, "{\"a\":1}")]
    [InlineData("1", EngineIoPacketType.Close, "")]
    [InlineData("2probe", EngineIoPacketType.Ping, "probe")]
    [InlineData("3probe", EngineIoPacketType.Pong, "probe")]
    [InlineData("42[\"x\"]", EngineIoPacketType.Message, "2[\"x\"]")]
    [InlineData("5", EngineIoPacketType.Upgrade, "")]
    [InlineData("6", EngineIoPacketType.Noop, "")]
    public void Engine_packet_round_trips(string text, EngineIoPacketType type, string data)
    {
        Assert.True(EngineIoPacket.TryParse(text, out var p));
        Assert.Equal(new EngineIoPacket(type, data), p);
        Assert.Equal(text, p.Format());
    }

    [Theory]
    [InlineData("")]
    [InlineData("7")]
    [InlineData("x")]
    public void Engine_packet_rejects_invalid(string text) => Assert.False(EngineIoPacket.TryParse(text, out _));

    [Fact]
    public void Open_packet_is_parsed()
    {
        Assert.True(EngineIoOpen.TryParse("{\"sid\":\"abc\",\"upgrades\":[],\"pingInterval\":25000,\"pingTimeout\":20000,\"maxPayload\":1000000}", out var o));
        Assert.Equal(new EngineIoOpen("abc", 25000, 20000, 1000000), o);
        Assert.False(EngineIoOpen.TryParse("{\"sid\":\"abc\"}", out _));
        Assert.False(EngineIoOpen.TryParse("nope", out _));
    }

    [Theory]
    [InlineData("0", SocketIoPacketType.Connect, "/", null, null, 0)]
    [InlineData("0/admin,{\"token\":\"x\"}", SocketIoPacketType.Connect, "/admin", null, "{\"token\":\"x\"}", 0)]
    [InlineData("0/admin", SocketIoPacketType.Connect, "/admin", null, null, 0)]
    [InlineData("2[\"hello\",1]", SocketIoPacketType.Event, "/", null, "[\"hello\",1]", 0)]
    [InlineData("2/admin,12[\"a\"]", SocketIoPacketType.Event, "/admin", 12, "[\"a\"]", 0)]
    [InlineData("3/admin,12[\"b\"]", SocketIoPacketType.Ack, "/admin", 12, "[\"b\"]", 0)]
    [InlineData("4{\"message\":\"Not authorized\"}", SocketIoPacketType.ConnectError, "/", null, "{\"message\":\"Not authorized\"}", 0)]
    [InlineData("51-[\"upload\",{\"_placeholder\":true,\"num\":0}]", SocketIoPacketType.BinaryEvent, "/", null, "[\"upload\",{\"_placeholder\":true,\"num\":0}]", 1)]
    public void Decode_and_encode_protocol_examples(string text, SocketIoPacketType type, string nsp, int? id, string? data, int attachments)
    {
        Assert.True(SocketIoCodec.TryDecode(text, out var p, out var error));
        Assert.Null(error);
        var expected = new SocketIoPacket(type, nsp, id, data, attachments);
        Assert.Equal(expected, p);
        var encoded = SocketIoCodec.Encode(expected);
        Assert.True(SocketIoCodec.TryDecode(encoded, out var again, out _));
        Assert.Equal(expected, again);
        if (text != "0/admin")
        {
            Assert.Equal(text, encoded);
        }
    }

    [Theory]
    [InlineData("")]
    [InlineData("9")]
    [InlineData("2[1,")]
    [InlineData("5[\"x\"]")]
    [InlineData("599999999999-[]")]
    public void Decode_rejects_invalid_packets(string text)
    {
        Assert.False(SocketIoCodec.TryDecode(text, out _, out var error));
        Assert.False(string.IsNullOrEmpty(error));
    }

    [Fact]
    public void Event_name_and_args()
    {
        Assert.Equal("hello", SocketIoCodec.EventName("[\"hello\",1,{\"a\": 2}]"));
        Assert.Equal("[1,{\"a\":2}]", SocketIoCodec.EventArgs("[\"hello\",1,{\"a\": 2}]"));
        Assert.Equal("[]", SocketIoCodec.EventArgs("[\"hello\"]"));
        Assert.Null(SocketIoCodec.EventName("[1]"));
        Assert.Null(SocketIoCodec.EventName("{}"));
        Assert.Null(SocketIoCodec.EventArgs("[]"));
    }

    [Theory]
    [InlineData("", "[\"e\"]")]
    [InlineData("  ", "[\"e\"]")]
    [InlineData("[1, \"a\"]", "[\"e\",1,\"a\"]")]
    [InlineData("{\"a\": 1}", "[\"e\",{\"a\":1}]")]
    [InlineData("\"s\"", "[\"e\",\"s\"]")]
    [InlineData("5", "[\"e\",5]")]
    public void Build_event_data(string args, string expected)
    {
        Assert.True(SocketIoCodec.TryBuildEventData("e", args, out var json, out var error));
        Assert.Null(error);
        Assert.Equal(expected, json);
    }

    [Fact]
    public void Build_event_data_rejects_invalid_json()
    {
        Assert.False(SocketIoCodec.TryBuildEventData("e", "{oops", out _, out var error));
        Assert.False(string.IsNullOrEmpty(error));
    }

    [Theory]
    [InlineData("http://h", "/socket.io/", "ws", "ws://h/socket.io/?EIO=4&transport=websocket")]
    [InlineData("https://h:8443", "", "wss", "wss://h:8443/socket.io/?EIO=4&transport=websocket")]
    [InlineData("ws://h/ignored", "chat", "ws", "ws://h/chat/?EIO=4&transport=websocket")]
    [InlineData("wss://h", "/a/b/", "wss", "wss://h/a/b/?EIO=4&transport=websocket")]
    public void Url_schemes_and_path(string url, string path, string scheme, string expected)
    {
        var built = SocketIoUrl.Build(new Uri(url), path, []);
        Assert.Equal(scheme, built.Scheme);
        Assert.Equal(expected, built.AbsoluteUri);
    }

    [Fact]
    public void Url_keeps_existing_query_and_adds_entries()
    {
        var built = SocketIoUrl.Build(
            new Uri("http://h/x?a=1"),
            string.Empty,
            [new KeyValueEntry("t k", "v&1"), new KeyValueEntry("off", "1", Enabled: false)]);
        Assert.Equal("ws://h/socket.io/?a=1&t%20k=v%261&EIO=4&transport=websocket", built.AbsoluteUri);
    }

    [Fact]
    public void Url_rejects_other_schemes() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => SocketIoUrl.Build(new Uri("ftp://h"), string.Empty, []));
}
