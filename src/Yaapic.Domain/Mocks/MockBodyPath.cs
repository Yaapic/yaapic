namespace Yaapic.Domain.Mocks;

/// <summary>One step of a JSON path.</summary>
/// <param name="Property">The property name, or <see langword="null"/> for an array index.</param>
/// <param name="Index">The array index, meaningful when <paramref name="Property"/> is null.</param>
public readonly record struct MockBodyPathSegment(string? Property, int Index);

/// <summary>Parser of the JSON path syntax of ADR 0028.</summary>
public static class MockBodyPath
{
    /// <summary>Parses a path in a single pass; never throws.</summary>
    /// <param name="path">The path, such as <c>$.items[0].sku</c>.</param>
    /// <param name="segments">The segments; empty for <c>$</c> and the empty string.</param>
    /// <returns><see langword="true"/> when the path is valid.</returns>
    public static bool TryParse(string path, out IReadOnlyList<MockBodyPathSegment> segments)
    {
        var list = new List<MockBodyPathSegment>();
        segments = list;
        var i = path.StartsWith('$') ? 1 : 0;
        var first = i == 0;
        while (i < path.Length)
        {
            var c = path[i];
            if (c == '[')
            {
                i++;
                if (i >= path.Length) return false;
                if (path[i] is '\'' or '"')
                {
                    var quote = path[i];
                    var end = path.IndexOf(quote, i + 1);
                    if (end < 0 || end + 1 >= path.Length || path[end + 1] != ']') return false;
                    list.Add(new(path[(i + 1)..end], 0));
                    i = end + 2;
                }
                else
                {
                    var end = path.IndexOf(']', i);
                    if (end <= i) return false;
                    var digits = path.AsSpan(i, end - i);
                    foreach (var d in digits) if (!char.IsAsciiDigit(d)) return false;
                    if (!int.TryParse(digits, out var n)) return false;
                    list.Add(new(null, n));
                    i = end + 1;
                }
            }
            else
            {
                if (c == '.') { if (first) return false; i++; }
                else if (!first) return false;
                var start = i;
                while (i < path.Length && path[i] is not ('.' or '[')) i++;
                if (i == start) return false;
                list.Add(new(path[start..i], 0));
            }
            first = false;
        }
        return true;
    }
}
