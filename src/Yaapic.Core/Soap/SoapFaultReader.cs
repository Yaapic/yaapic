using System.Text;
using System.Xml;
using System.Xml.Linq;
using Yaapic.Domain.Http;

namespace Yaapic.Core.Soap;

/// <summary>Finds a SOAP fault in an HTTP response.</summary>
public static class SoapFaultReader
{
    const string Ns11 = "http://schemas.xmlsoap.org/soap/envelope/";
    const string Ns12 = "http://www.w3.org/2003/05/soap-envelope";
    const int MaxBody = 10 * 1024 * 1024;
    const int MaxDetail = 4096;

    /// <summary>Tries to read a SOAP fault; never throws.</summary>
    /// <param name="response">The response.</param>
    /// <param name="fault">The fault when found.</param>
    /// <returns><see langword="true"/> when the body is a SOAP envelope holding a fault.</returns>
    public static bool TryRead(HttpResponseData response, out SoapFault? fault)
    {
        ArgumentNullException.ThrowIfNull(response);
        fault = null;
        if (response.Body.Length > MaxBody)
        {
            return false;
        }

        var text = Encoding.UTF8.GetString(response.Body).TrimStart('﻿').Trim();
        var xmlType = response.ContentType?.Contains("xml", StringComparison.OrdinalIgnoreCase) == true;
        if (!xmlType && !text.StartsWith('<'))
        {
            return false;
        }

        try
        {
            var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null };
            using var reader = XmlReader.Create(new StringReader(text), settings);
            var root = XElement.Load(reader);
            var ns = root.Name.Namespace;
            if (root.Name.LocalName != "Envelope" || (ns.NamespaceName != Ns11 && ns.NamespaceName != Ns12))
            {
                return false;
            }

            var f = root.Element(ns + "Body")?.Element(ns + "Fault");
            if (f is null)
            {
                return false;
            }

            fault = ns.NamespaceName == Ns11 ? Read11(f) : Read12(f, ns);
            return true;
        }
        catch (XmlException)
        {
            return false;
        }
    }

    static SoapFault Read11(XElement f) =>
        new("1.1", f.Element("faultcode")?.Value.Trim() ?? "", f.Element("faultstring")?.Value.Trim() ?? "", Detail(f.Element("detail") ?? f.Element("Detail")));

    static SoapFault Read12(XElement f, XNamespace ns)
    {
        var code = f.Element(ns + "Code");
        var value = code?.Element(ns + "Value")?.Value.Trim() ?? "";
        var sub = code?.Element(ns + "Subcode")?.Element(ns + "Value")?.Value.Trim();
        if (!string.IsNullOrEmpty(sub))
        {
            value += "/" + sub;
        }

        var reason = f.Element(ns + "Reason")?.Element(ns + "Text")?.Value.Trim() ?? "";
        return new("1.2", value, reason, Detail(f.Element(ns + "Detail")));
    }

    static string? Detail(XElement? d)
    {
        if (d is null)
        {
            return null;
        }

        var inner = string.Concat(d.Nodes().Select(n => n.ToString())).Trim();
        return inner.Length > MaxDetail ? inner[..MaxDetail] : inner;
    }
}
