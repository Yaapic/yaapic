using Yaapic.Domain.Http;

namespace Yaapic.Core.Soap;

/// <summary>Builds the request created by "New SOAP request".</summary>
public static class SoapTemplate
{
    /// <summary>The SOAP 1.1 envelope skeleton.</summary>
    public const string Envelope11 =
        "<?xml version=\"1.0\" encoding=\"utf-8\"?>\n"
        + "<soap:Envelope xmlns:soap=\"http://schemas.xmlsoap.org/soap/envelope/\">\n"
        + "  <soap:Header/>\n"
        + "  <soap:Body>\n"
        + "  </soap:Body>\n"
        + "</soap:Envelope>";

    /// <summary>Creates a SOAP 1.1 request: a POST with a raw XML envelope and the SOAP headers.</summary>
    /// <param name="name">The request name.</param>
    /// <returns>The new request definition.</returns>
    public static HttpRequestDefinition Create(string name) =>
        HttpRequestDefinition.Create(name) with
        {
            Method = HttpMethodKind.Post,
            Body = RequestBody.Raw(RawContentType.Xml, Envelope11),
            Headers =
            [
                new("Content-Type", "text/xml; charset=utf-8"),
                new("SOAPAction", "\"\""),
            ],
        };
}
