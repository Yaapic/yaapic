using Yaapic.Core.Import;
using Yaapic.Core.Import.Curl;
using Yaapic.Domain.Http;
using Yaapic.Localization;

namespace Yaapic.Core.Ai;

/// <summary>Prepares "New request from description": a pasted cURL command is converted locally, other text goes to the provider (ADR 0035).</summary>
/// <param name="context">The context builder that redacts the text.</param>
public sealed class AiRequestGenerator(AiContextBuilder context)
{
    /// <summary>The longest text that may be sent, in characters.</summary>
    public const int MaxTextLength = 200_000;

    private static readonly CurlImporter Importer = new();

    /// <summary>Converts a pasted cURL command into a request without any AI call.</summary>
    /// <param name="text">The pasted text.</param>
    /// <param name="request">The request, or <see langword="null"/> when this is not exactly one valid cURL command.</param>
    /// <param name="notes">The importer's report lines (empty when <paramref name="request"/> is <see langword="null"/>).</param>
    /// <returns><see langword="true"/> when the text was a single cURL command.</returns>
    public bool TryLocal(string text, out HttpRequestDefinition? request, out IReadOnlyList<string> notes)
    {
        request = null;
        notes = [];
        var trimmed = text.Trim();
        if (!trimmed.StartsWith("curl ", StringComparison.Ordinal) && !trimmed.StartsWith("curl.exe ", StringComparison.Ordinal))
        {
            return false;
        }

        ImportBundle bundle;
        try
        {
            bundle = Importer.Import(ImportInput.FromText("cmd.sh", trimmed), ImportContext.Create());
        }
        catch (ImportException)
        {
            return false;
        }

        if (bundle.UnfiledRequests.Count != 1)
        {
            return false;
        }

        var found = bundle.UnfiledRequests[0];
        request = string.IsNullOrWhiteSpace(found.Name) ? found with { Name = Strings.AiGenerateCurlName } : found;
        notes = [.. bundle.Report.Entries.Select(e => e.Message)];
        return true;
    }

    /// <summary>Builds the context parts of a generation request: the redacted text and the variable names.</summary>
    /// <param name="text">The description.</param>
    /// <param name="variableNames">The names of the variables in scope.</param>
    /// <returns>The parts.</returns>
    /// <exception cref="ArgumentException">The text is longer than <see cref="MaxTextLength"/>.</exception>
    public IReadOnlyList<AiContextPart> Parts(string text, IEnumerable<string> variableNames)
    {
        if (text.Length > MaxTextLength)
        {
            throw new ArgumentException(Strings.AiGenerateTextTooLong, nameof(text));
        }

        return [context.ForUserText(text), context.ForVariables(variableNames)];
    }
}
