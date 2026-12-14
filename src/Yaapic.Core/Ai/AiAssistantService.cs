using Yaapic.Core.Secrets;
using Yaapic.Domain.Scripting;

namespace Yaapic.Core.Ai;

/// <summary>
/// The only path from the UI to an AI provider: it enforces readiness, sends exactly the previewed object and never retries
/// (ADR 0035, ADR 0036). Events are raised on the caller's thread.
/// </summary>
public sealed class AiAssistantService
{
    private readonly IAiSettingsStore _settings;
    private readonly AiKeyStore _keys;
    private readonly ISecretVault _vault;
    private readonly IAiProviderFactory _providers;

    /// <summary>Initializes a new instance.</summary>
    /// <param name="settings">The settings store.</param>
    /// <param name="keys">The API key store.</param>
    /// <param name="vault">The secret vault.</param>
    /// <param name="providers">The provider factory.</param>
    /// <param name="time">The clock (kept for the callers' wiring; no call is timed yet).</param>
    public AiAssistantService(IAiSettingsStore settings, AiKeyStore keys, ISecretVault vault, IAiProviderFactory providers, TimeProvider time)
    {
        _settings = settings;
        _keys = keys;
        _vault = vault;
        _providers = providers;
        Readiness = Evaluate();
        vault.StateChanged += (_, _) => Recompute();
    }

    /// <summary>Raised when <see cref="Readiness"/> changed.</summary>
    public event EventHandler? ReadinessChanged;

    /// <summary>Gets the settings in effect.</summary>
    public AiSettings Settings { get; private set; } = AiSettings.Default;

    /// <summary>Gets the readiness, recomputed when the settings are reloaded and when the vault state changes.</summary>
    public AiReadinessState Readiness { get; private set; }

    /// <summary>Gets a value indicating whether a send is in flight.</summary>
    public bool IsBusy { get; private set; }

    /// <summary>Loads the settings again.</summary>
    /// <param name="ct">The cancellation token.</param>
    /// <returns>The settings.</returns>
    public async Task<AiSettings> ReloadSettingsAsync(CancellationToken ct)
    {
        Settings = await _settings.LoadAsync(ct).ConfigureAwait(false);
        Recompute();
        return Settings;
    }

    /// <summary>Tells whether the next message must be previewed.</summary>
    /// <param name="c">The conversation.</param>
    /// <returns><see langword="true"/> when every message is previewed or nothing was sent yet.</returns>
    public bool MustPreview(AiConversation c) =>
        Settings.PreviewEachMessage || !c.Entries.Any(e => e.Role == AiRole.User);

    /// <summary>Builds what would be sent, without calling any provider.</summary>
    /// <param name="c">The conversation.</param>
    /// <param name="task">The feature.</param>
    /// <param name="userText">What the user typed.</param>
    /// <param name="parts">The redacted context parts.</param>
    /// <param name="language">The script language of the active request.</param>
    /// <param name="uiLanguageName">The name of the interface language.</param>
    /// <returns>The preview.</returns>
    /// <exception cref="AiNotReadyException">The assistant is not ready.</exception>
    public AiOutboundPreview Prepare(
        AiConversation c, AiTask task, string userText, IReadOnlyList<AiContextPart> parts, ScriptLanguage language, string uiLanguageName)
    {
        EnsureReady();
        var s = Settings;
        return new AiOutboundPreview(
            s.Provider,
            new Uri(s.EffectiveBaseUrl).Host,
            s.Model,
            AiPromptBuilder.System(task, language, uiLanguageName),
            c.HistoryForNextTurn(),
            AiPromptBuilder.TaskText(task, userText),
            parts,
            new HashSet<int>());
    }

    /// <summary>Sends the previewed object and streams the answer into the conversation.</summary>
    /// <param name="c">The conversation.</param>
    /// <param name="preview">The preview to send, as the user saw it.</param>
    /// <param name="language">The script language of the active request.</param>
    /// <param name="phase">The default script phase of a proposal.</param>
    /// <param name="ct">The cancellation token; cancelling stops the answer and keeps the partial text.</param>
    /// <returns>A task that completes when the answer ended; provider failures are recorded in the entry.</returns>
    /// <exception cref="AiNotReadyException">The assistant is not ready.</exception>
    /// <exception cref="InvalidOperationException">A call is already in flight.</exception>
    public async Task SendAsync(AiConversation c, AiOutboundPreview preview, ScriptLanguage language, ScriptPhase phase, CancellationToken ct)
    {
        EnsureReady();
        if (IsBusy)
        {
            throw new InvalidOperationException("An AI call is already in flight.");
        }

        IsBusy = true;
        AiChatEntry? answer = null;
        try
        {
            var s = Settings;
            var key = _keys.TryGet(s.Provider, out var k) ? k : null;
            var provider = _providers.Create(s.Provider, new Uri(s.EffectiveBaseUrl), key);
            c.Add(new AiChatEntry { Role = AiRole.User, Text = preview.UserText });
            answer = new AiChatEntry { Role = AiRole.Assistant, State = AiEntryState.Streaming };
            c.Add(answer);
            await StreamIntoAsync(provider, preview.ToRequest(s.MaxOutputTokens), answer, ct).ConfigureAwait(false);
            answer.Segments = AiProposalParser.Parse(answer.Text, language, phase);
            answer.State = AiEntryState.Done;
        }
        catch (OperationCanceledException) when (answer is not null)
        {
            answer.Segments = AiProposalParser.Parse(answer.Text, language, phase);
            answer.State = AiEntryState.Stopped;
        }
        catch (AiProviderException ex) when (answer is not null)
        {
            answer.Error = ex;
            answer.State = AiEntryState.Failed;
        }
        finally
        {
            if (answer is { State: AiEntryState.Streaming })
            {
                answer.State = AiEntryState.Failed;
            }

            IsBusy = false;
        }
    }

    /// <summary>Lists the models of a provider, for the settings screen. It works while the assistant is off.</summary>
    /// <param name="draft">The settings being edited.</param>
    /// <param name="key">The API key typed, or <see langword="null"/>.</param>
    /// <param name="ct">The cancellation token.</param>
    /// <returns>The model ids.</returns>
    /// <exception cref="ArgumentException">The draft is not valid.</exception>
    /// <exception cref="AiProviderException">The provider failed.</exception>
    public Task<IReadOnlyList<string>> ListModelsAsync(AiSettings draft, string? key, CancellationToken ct) =>
        CreateForDraft(draft, key).ListModelsAsync(ct);

    /// <summary>Checks the connection with a one-token chat, for the settings screen. It works while the assistant is off.</summary>
    /// <param name="draft">The settings being edited.</param>
    /// <param name="key">The API key typed, or <see langword="null"/>.</param>
    /// <param name="ct">The cancellation token.</param>
    /// <returns>A task that completes when the provider answered.</returns>
    /// <exception cref="ArgumentException">The draft is not valid.</exception>
    /// <exception cref="AiProviderException">The provider failed.</exception>
    public async Task TestConnectionAsync(AiSettings draft, string? key, CancellationToken ct)
    {
        var provider = CreateForDraft(draft, key);
        var request = new AiChatRequest(draft.Model, "", [new AiMessage(AiRole.User, "ping")], 16);
        await foreach (var _ in provider.StreamAsync(request, ct).ConfigureAwait(false))
        {
            // Draining the stream is the test.
        }
    }

    private IAiProvider CreateForDraft(AiSettings draft, string? key)
    {
        // The model is only required to turn the assistant on, not to look for models.
        var errors = AiSettingsValidator.Validate(draft with { Enabled = false });
        return errors.Count > 0
            ? throw new ArgumentException(string.Join(' ', errors), nameof(draft))
            : _providers.Create(draft.Provider, new Uri(draft.EffectiveBaseUrl), string.IsNullOrWhiteSpace(key) ? null : key);
    }

    private static async Task StreamIntoAsync(IAiProvider provider, AiChatRequest request, AiChatEntry answer, CancellationToken ct)
    {
        await foreach (var e in provider.StreamAsync(request, ct).ConfigureAwait(false))
        {
            switch (e)
            {
                case AiTextDelta d:
                    answer.Text += d.Text;
                    break;
                case AiUsage u:
                    answer.InputTokens = u.InputTokens;
                    answer.OutputTokens = u.OutputTokens;
                    break;
                case AiCompleted done:
                    answer.StopReason = done.Reason;
                    break;
            }
        }
    }

    private void EnsureReady()
    {
        Recompute();
        if (Readiness != AiReadinessState.Ready)
        {
            throw new AiNotReadyException(Readiness);
        }
    }

    private AiReadinessState Evaluate()
    {
        var s = Settings;
        var locked = _vault.State != VaultState.Unlocked;
        // A locked vault is reported as such, not as a missing key it merely hides.
        var hasKey = locked || _keys.HasKey(s.Provider);
        return AiReadiness.Evaluate(s, !s.IsLoopback, hasKey, _vault.State);
    }

    private void Recompute()
    {
        var state = Evaluate();
        if (state != Readiness)
        {
            Readiness = state;
            ReadinessChanged?.Invoke(this, EventArgs.Empty);
        }
    }
}
