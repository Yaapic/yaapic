using Yaapic.Localization;

namespace Yaapic.ViewModels.Ai;

/// <summary>The body of the consent dialog shown when the AI assistant is turned on (ADR 0036).</summary>
public static class AiConsentText
{
    /// <summary>Builds the consent text.</summary>
    /// <param name="host">The host of the provider that will receive data.</param>
    /// <param name="isLoopback">Whether the host is the local machine.</param>
    /// <returns>The paragraphs, separated by blank lines.</returns>
    public static string Build(string host, bool isLoopback) => string.Join(
        "\n\n",
        isLoopback ? Strings.AiConsentSentToLocal(host) : Strings.AiConsentSentTo(host),
        Strings.AiConsentSent,
        Strings.AiConsentNeverSent,
        Strings.AiConsentPreview,
        isLoopback ? "" : Strings.AiConsentRetention).TrimEnd();
}
