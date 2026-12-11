using System.Text.RegularExpressions;

namespace Yaapic.Architecture.Tests;

// A source-text scan, not a compiler check: it flags a literal that reads like an English sentence (a capitalised
// word followed by another word) in Yaapic.ViewModels and Yaapic.Core. User-visible text must come from Strings.
// Exception messages are developer-facing and stay English; comments and script samples (yaapic. and yaapic.) are skipped.
public partial class LocalizationRulesTests
{
    // Texts that are deliberately not translated: they are returned to scripts (script API) or emitted as comments in
    // generated source code (code generation notes).
    private static readonly string[] Allowed =
    [
        "Request failed",
        "Digest authentication must be computed by the caller (RFC 7616).",
        "AWS Signature v4 must be computed by the caller.",
        "Base Environment", // the fixed name Insomnia gives to the base environment of an export
        "No Content", "Moved Permanently", "Not Modified", "Bad Request", "Not Found", "Method Not Allowed", // HTTP reason phrases
        "Unsupported Media Type", "Unprocessable Entity", "Too Many Requests", "Internal Server Error", // sent on the wire
        "No mock route matches", // body of the mock server 404 (ADR 0020), sent on the wire
        "Message too big", "Normal closure", // WebSocket close reasons, sent on the wire (ADR 0026)
        "Not Implemented", "Bad Gateway", "Service Unavailable", "Gateway Timeout", // (ReasonPhrases), never shown as UI text
        "You help users of Yaapic, an API client.", // AI prompts are sent to the model in English (M9-68), never shown as UI text
        "Create a request from this description.", "Explain this response.", "Write tests for this request.", "Write documentation for this.",
    ];

    [GeneratedRegex("""\$?"[A-Z][a-z]+ [A-Za-z.'{}]+""")]
    private static partial Regex Sentence();

    [Fact]
    public void View_model_and_core_texts_come_from_the_catalogue()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "Yaapic.sln")))
            dir = dir.Parent;
        var src = Path.Combine(dir?.FullName ?? throw new InvalidOperationException("Yaapic.sln not found"), "src");

        var offenders = new List<string>();
        foreach (var project in new[] { "Yaapic.ViewModels", "Yaapic.Core" })
        {
            foreach (var file in Directory.GetFiles(Path.Combine(src, project), "*.cs", SearchOption.AllDirectories))
            {
                if (file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
                    continue;

                var lines = File.ReadAllLines(file);
                for (var i = 0; i < lines.Length; i++)
                {
                    var line = lines[i];
                    if (line.TrimStart().StartsWith("//", StringComparison.Ordinal)
                        || line.Contains("Exception(", StringComparison.Ordinal)
                        || line.Contains("nameof(", StringComparison.Ordinal)
                        || line.Contains("yaapic.", StringComparison.Ordinal) || line.Contains("yaapic.", StringComparison.Ordinal)
                        || Allowed.Any(a => line.Contains($"\"{a}\"", StringComparison.Ordinal)))
                        continue;

                    if (Sentence().IsMatch(line))
                        offenders.Add($"{Path.GetRelativePath(src, file)}:{i + 1}: {line.Trim()}");
                }
            }
        }

        Assert.True(offenders.Count == 0, "Hard-coded sentences (use Strings):\n" + string.Join('\n', offenders));
    }
}
