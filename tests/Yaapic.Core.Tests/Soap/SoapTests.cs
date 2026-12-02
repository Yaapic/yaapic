using System.Text;
using Yaapic.Core.Soap;
using Yaapic.Domain.Http;

namespace Yaapic.Core.Tests.Soap;

public class SoapTests
{
    const string Env11 = "http://schemas.xmlsoap.org/soap/envelope/";
    const string Env12 = "http://www.w3.org/2003/05/soap-envelope";

    static HttpResponseData Resp(string body, string type = "text/xml") =>
        Resp(Encoding.UTF8.GetBytes(body), type);

    static HttpResponseData Resp(byte[] body, string type = "text/xml") =>
        new(500, "Error", [new("Content-Type", type)], body, TimeSpan.Zero, "http://x");

    [Fact]
    public void Template_is_a_post_with_envelope_and_headers()
    {
        var r = SoapTemplate.Create("Call");
        Assert.Equal(HttpMethodKind.Post, r.Method);
        Assert.Equal(RequestBody.Raw(RawContentType.Xml, SoapTemplate.Envelope11), r.Body);
        Assert.Equal(
            "<?xml version=\"1.0\" encoding=\"utf-8\"?>\n<soap:Envelope xmlns:soap=\"http://schemas.xmlsoap.org/soap/envelope/\">\n  <soap:Header/>\n  <soap:Body>\n  </soap:Body>\n</soap:Envelope>",
            r.Body.Text);
        Assert.Equal([new("Content-Type", "text/xml; charset=utf-8"), new("SOAPAction", "\"\"")], r.Headers);
    }

    [Fact]
    public void Reads_a_1_1_fault_with_detail()
    {
        var xml = $"<s:Envelope xmlns:s=\"{Env11}\"><s:Body><s:Fault><faultcode>s:Client</faultcode><faultstring>Bad</faultstring><detail><e>x</e></detail></s:Fault></s:Body></s:Envelope>";
        Assert.True(SoapFaultReader.TryRead(Resp(xml), out var f));
        Assert.Equal(("1.1", "s:Client", "Bad", "<e>x</e>"), (f!.Version, f.Code, f.Reason, f.Detail));
        Assert.Equal("SOAP fault: s:Client: Bad", f.Banner);
    }

    [Fact]
    public void Reads_a_1_2_fault_with_subcode()
    {
        var xml = $"<env:Envelope xmlns:env=\"{Env12}\"><env:Body><env:Fault><env:Code><env:Value>env:Sender</env:Value><env:Subcode><env:Value>m:Oops</env:Value></env:Subcode></env:Code><env:Reason><env:Text xml:lang=\"en\">Nope</env:Text></env:Reason></env:Fault></env:Body></env:Envelope>";
        Assert.True(SoapFaultReader.TryRead(Resp(xml, "application/soap+xml"), out var f));
        Assert.Equal(("1.2", "env:Sender/m:Oops", "Nope", null), (f!.Version, f.Code, f.Reason, f.Detail));
    }

    [Theory]
    [InlineData("<s:Envelope xmlns:s=\"http://schemas.xmlsoap.org/soap/envelope/\"><s:Body><r/></s:Body></s:Envelope>")]
    [InlineData("hello")]
    [InlineData("<s:Envelope")]
    [InlineData("<!DOCTYPE e [<!ENTITY a \"b\">]><s:Envelope xmlns:s=\"http://schemas.xmlsoap.org/soap/envelope/\"><s:Body><s:Fault><faultcode>a</faultcode><faultstring>&a;</faultstring></s:Fault></s:Body></s:Envelope>")]
    public void Returns_false_without_a_fault(string body)
    {
        Assert.False(SoapFaultReader.TryRead(Resp(body), out var f));
        Assert.Null(f);
    }

    [Fact]
    public void Does_not_parse_a_body_over_10_MiB()
    {
        var head = $"<s:Envelope xmlns:s=\"{Env11}\"><s:Body><s:Fault><faultcode>a</faultcode><faultstring>b</faultstring></s:Fault></s:Body></s:Envelope>";
        var body = Encoding.UTF8.GetBytes(head + new string(' ', 10 * 1024 * 1024));
        Assert.False(SoapFaultReader.TryRead(Resp(body), out _));
    }
}
