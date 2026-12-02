using Yaapic.Localization;

namespace Yaapic.Core.Soap;

/// <summary>A SOAP fault read from a response.</summary>
/// <param name="Version">The SOAP version, <c>1.1</c> or <c>1.2</c>.</param>
/// <param name="Code">The fault code (1.2: with the subcode appended after a <c>/</c>).</param>
/// <param name="Reason">The fault string or reason text.</param>
/// <param name="Detail">The trimmed inner XML of the detail element (first 4 096 characters), or <see langword="null"/>.</param>
public sealed record SoapFault(string Version, string Code, string Reason, string? Detail)
{
    /// <summary>Gets the one-line text shown above the response.</summary>
    public string Banner => Strings.SoapFaultBanner(Code, Reason);
}
