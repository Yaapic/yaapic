using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Yaapic.Core.Ai;
using Yaapic.Domain.Scripting;
using Yaapic.Localization;
using Yaapic.ViewModels.Tabs;

namespace Yaapic.ViewModels.Ai;

/// <summary>
/// The "New request from description" dialog: a pasted cURL command is converted locally and opened in a tab with no provider call;
/// any other text goes through the assistant (preview first), and the proposal is reviewed in the panel (ADR 0035).
/// </summary>
public sealed partial class NewRequestFromTextViewModel : ObservableObject
{
    private readonly AiRequestGenerator _generator;
    private readonly TabsViewModel _tabs;
    private readonly AssistantPanelViewModel _panel;
    private readonly Func<AiEditorState> _state;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(GenerateCommand))]
    private string _text = "";

    [ObservableProperty]
    private string _message = "";

    [ObservableProperty]
    private IReadOnlyList<string> _notes = [];

    /// <summary>Initializes a new instance.</summary>
    /// <param name="generator">The generator that converts cURL and builds the context.</param>
    /// <param name="tabs">The tabs a converted request opens in.</param>
    /// <param name="panel">The assistant panel that sends the description.</param>
    /// <param name="state">Gives the editor state, for the variables in scope.</param>
    public NewRequestFromTextViewModel(AiRequestGenerator generator, TabsViewModel tabs, AssistantPanelViewModel panel, Func<AiEditorState> state)
    {
        ArgumentNullException.ThrowIfNull(generator);
        ArgumentNullException.ThrowIfNull(tabs);
        ArgumentNullException.ThrowIfNull(panel);
        ArgumentNullException.ThrowIfNull(state);
        (_generator, _tabs, _panel, _state) = (generator, tabs, panel, state);
    }

    /// <summary>Raised when the dialog should close.</summary>
    public event EventHandler? CloseRequested;

    private bool CanGenerate() => !string.IsNullOrWhiteSpace(Text);

    [RelayCommand(CanExecute = nameof(CanGenerate))]
    private async Task GenerateAsync()
    {
        if (_generator.TryLocal(Text, out var request, out var notes) && request is not null)
        {
            _tabs.OpenAsNew(request);
            Message = Strings.AiGenerateConvertedLocally;
            Notes = notes;
            return;
        }

        AiTaskPlan plan;
        try
        {
            plan = new AiTaskPlan(AiTask.GenerateRequest, _generator.Parts(Text, _state().VariableNames), ScriptLanguage.JavaScript, ScriptPhase.PostResponse);
        }
        catch (ArgumentException)
        {
            Message = Strings.AiGenerateTextTooLong;
            Notes = [];
            return;
        }

        // The description travels as a redacted context part, so the message text stays empty.
        CloseRequested?.Invoke(this, EventArgs.Empty);
        await _panel.RunAsync(plan, "");
    }
}
