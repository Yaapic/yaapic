using System.Text;
using System.Text.Json;

namespace Yaapic.Core.Mocks;

/// <summary>The body of one request, decoded as text and parsed as JSON at most once.</summary>
public sealed class MockRequestBody : IDisposable
{
    private readonly byte[] _bytes;
    private JsonDocument? _document;
    private bool _parsed;

    /// <summary>Creates the body wrapper.</summary>
    /// <param name="bytes">The raw body.</param>
    public MockRequestBody(byte[] bytes)
    {
        _bytes = bytes;
        Text = bytes.Length == 0 ? null : Encoding.UTF8.GetString(bytes);
    }

    /// <summary>The body decoded as UTF-8 (invalid bytes replaced), or <see langword="null"/> when empty.</summary>
    public string? Text { get; }

    /// <summary>The parsed JSON root, or <see langword="null"/> when the body is empty or not valid JSON.</summary>
    public JsonElement? Root
    {
        get
        {
            if (!_parsed)
            {
                _parsed = true;
                if (_bytes.Length > 0)
                {
                    try
                    {
                        _document = JsonDocument.Parse(_bytes);
                    }
                    catch (JsonException)
                    {
                        _document = null;
                    }
                }
            }

            return _document?.RootElement;
        }
    }

    /// <inheritdoc/>
    public void Dispose() => _document?.Dispose();
}
