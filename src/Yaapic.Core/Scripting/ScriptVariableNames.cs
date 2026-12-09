using System.Text.RegularExpressions;

namespace Yaapic.Core.Scripting;

/// <summary>Finds variable names in script text, without running it: the names a script sets, and the name being typed in a call.</summary>
public static partial class ScriptVariableNames
{
    /// <summary>Lists the names a script sets with <c>yaapic.variables.set("name", ...)</c> (or <c>pm.</c>), which a flow keeps as flow variables.</summary>
    /// <param name="source">The script source, JavaScript or Lua.</param>
    /// <returns>The names written as string literals, each once, in order of appearance.</returns>
    /// <remarks>
    /// shortcut: a text scan, so a name built at run time (a variable, a concatenation) is missed and a call inside a comment or a
    /// string counts; upgrade to a parser-based scan if users report wrong suggestions.
    /// </remarks>
    public static IReadOnlyList<string> FindSets(string? source)
    {
        if (string.IsNullOrEmpty(source))
        {
            return [];
        }

        List<string> names = [];
        foreach (Match match in SetCall().Matches(source))
        {
            var name = match.Groups["name"].Value.Trim();
            if (name.Length > 0 && !names.Contains(name))
            {
                names.Add(name);
            }
        }

        return names;
    }

    /// <summary>Finds the variable name being typed as the first string argument of a variable call, such as <c>yaapic.variables.get("to</c>.</summary>
    /// <param name="textBeforeCaret">The script text up to the caret; only the last line matters.</param>
    /// <param name="prefix">What is typed after the opening quote, possibly empty.</param>
    /// <returns><see langword="true"/> when the caret is inside such an argument.</returns>
    public static bool TryGetNamePrefix(string textBeforeCaret, out string prefix)
    {
        ArgumentNullException.ThrowIfNull(textBeforeCaret);
        var match = OpenNameArgument().Match(textBeforeCaret[(textBeforeCaret.LastIndexOf('\n') + 1)..]);
        prefix = match.Success ? match.Groups["prefix"].Value : "";
        return match.Success;
    }

    // Lua may call with ':' and uses the snake_case scope names.
    [GeneratedRegex("""\b(?:pm|yaapic)\s*\.\s*variables\s*[.:]\s*set\s*\(\s*(?<q>["'`])(?<name>[^"'`\r\n]+)\k<q>""")]
    private static partial Regex SetCall();

    [GeneratedRegex("""\b(?:pm|yaapic)\s*\.\s*(?:variables|iterationData|iteration_data|environment|collectionVariables|collection_variables|globals)\s*[.:]\s*(?:get|set|has|unset)\s*\(\s*["'`](?<prefix>[^"'`]*)$""")]
    private static partial Regex OpenNameArgument();
}
