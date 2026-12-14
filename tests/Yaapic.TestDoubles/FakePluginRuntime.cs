using Yaapic.Core.Plugins.Runtime;
using Yaapic.Domain.Scripting;

namespace Yaapic.TestDoubles;

/// <summary>An <see cref="IPluginRuntime"/> that returns scripted results per function name and records the calls.</summary>
public sealed class FakePluginRuntime : IPluginRuntime
{
    private readonly Dictionary<string, PluginCallResult> _results = new(StringComparer.Ordinal);
    private readonly List<PluginCall> _calls = [];

    /// <summary>Gets or sets the reason reported by <see cref="IsAvailable"/>; <see langword="null"/> means available.</summary>
    public string? UnavailableReason { get; set; }

    /// <summary>Gets the calls received so far, in order.</summary>
    public IReadOnlyList<PluginCall> Calls => _calls;

    /// <summary>Scripts the result of a function.</summary>
    /// <param name="function">The function name.</param>
    /// <param name="result">The result to return.</param>
    /// <returns>This runtime.</returns>
    public FakePluginRuntime When(string function, PluginCallResult result)
    {
        _results[function] = result;
        return this;
    }

    /// <summary>Scripts a successful result of a function.</summary>
    /// <param name="function">The function name.</param>
    /// <param name="resultJson">The JSON result.</param>
    /// <returns>This runtime.</returns>
    public FakePluginRuntime Returns(string function, string resultJson) =>
        When(function, new PluginCallResult(PluginCallStatus.Succeeded, resultJson, null, [], TimeSpan.Zero));

    /// <inheritdoc/>
    public bool IsAvailable(ScriptLanguage language, out string? reason)
    {
        reason = UnavailableReason;
        return reason is null;
    }

    /// <inheritdoc/>
    public Task<PluginCallResult> CallAsync(PluginCall call, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(call);
        _calls.Add(call);
        return Task.FromResult(_results.TryGetValue(call.Function, out var result)
            ? result
            : new PluginCallResult(PluginCallStatus.Failed, null, $"No scripted result for \"{call.Function}\".", [], TimeSpan.Zero));
    }
}
