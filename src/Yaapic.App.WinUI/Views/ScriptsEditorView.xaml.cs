using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Yaapic.Domain.Scripting;
using Yaapic.Localization;
using Yaapic.UI.Abstractions.Editing;
using Yaapic.ViewModels.Scripting;

namespace Yaapic.App.WinUI.Views;

/// <summary>Phase switch, language picker and code editor of a <see cref="ScriptsEditorViewModel"/>.</summary>
public sealed partial class ScriptsEditorView : UserControl
{
    /// <summary>Identifies the <see cref="ViewModel"/> dependency property.</summary>
    public static readonly DependencyProperty ViewModelProperty = DependencyProperty.Register(
        nameof(ViewModel), typeof(ScriptsEditorViewModel), typeof(ScriptsEditorView),
        new PropertyMetadata(null, (d, _) => ((ScriptsEditorView)d).OnViewModelChanged()));

    /// <summary>Identifies the <see cref="HintText"/> dependency property.</summary>
    public static readonly DependencyProperty HintTextProperty = DependencyProperty.Register(
        nameof(HintText), typeof(string), typeof(ScriptsEditorView),
        new PropertyMetadata("Variables, tests and requests: yaapic.* (JavaScript and Lua)", (d, e) => ((ScriptsEditorView)d).Hint.Text = (string)e.NewValue));

    /// <summary>Identifies the <see cref="GenerateTestsCommand"/> dependency property.</summary>
    public static readonly DependencyProperty GenerateTestsCommandProperty = DependencyProperty.Register(
        nameof(GenerateTestsCommand), typeof(System.Windows.Input.ICommand), typeof(ScriptsEditorView),
        new PropertyMetadata(null, (d, _) => ((ScriptsEditorView)d).RefreshGenerateTests()));

    /// <summary>Identifies the <see cref="IsGenerateTestsVisible"/> dependency property.</summary>
    public static readonly DependencyProperty IsGenerateTestsVisibleProperty = DependencyProperty.Register(
        nameof(IsGenerateTestsVisible), typeof(bool), typeof(ScriptsEditorView),
        new PropertyMetadata(false, (d, _) => ((ScriptsEditorView)d).RefreshGenerateTests()));

    private bool _syncing;

    /// <summary>Initializes the view.</summary>
    public ScriptsEditorView()
    {
        InitializeComponent();
        Hint.Text = HintText;
        ScriptEditor.SnippetPhaseSource = CurrentPhase;
        foreach (var choice in ScriptBlockEditorViewModel.Languages)
        {
            ScriptLanguageBox.Items.Add(new ComboBoxItem { Content = choice.Label });
        }
    }

    /// <summary>Gets or sets the edited scripts.</summary>
    public ScriptsEditorViewModel? ViewModel
    {
        get => (ScriptsEditorViewModel?)GetValue(ViewModelProperty);
        set => SetValue(ViewModelProperty, value);
    }

    /// <summary>Gets or sets the one-line hint shown next to the pickers.</summary>
    public string HintText
    {
        get => (string)GetValue(HintTextProperty);
        set => SetValue(HintTextProperty, value);
    }

    /// <summary>Gets or sets the "Generate tests" command; the button shows only when <see cref="IsGenerateTestsVisible"/> is set.</summary>
    public System.Windows.Input.ICommand? GenerateTestsCommand
    {
        get => (System.Windows.Input.ICommand?)GetValue(GenerateTestsCommandProperty);
        set => SetValue(GenerateTestsCommandProperty, value);
    }

    /// <summary>Gets or sets a value indicating whether the "Generate tests" button is shown.</summary>
    public bool IsGenerateTestsVisible
    {
        get => (bool)GetValue(IsGenerateTestsVisibleProperty);
        set => SetValue(IsGenerateTestsVisibleProperty, value);
    }

    private void RefreshGenerateTests()
    {
        GenerateTestsButton.Command = GenerateTestsCommand;
        GenerateTestsButton.Visibility = IsGenerateTestsVisible && GenerateTestsCommand is not null ? Visibility.Visible : Visibility.Collapsed;
    }

    private ScriptSnippetPhase CurrentPhase() =>
        ViewModel?.SelectedPhase == ScriptPhase.PostResponse ? ScriptSnippetPhase.PostResponse : ScriptSnippetPhase.PreRequest;

    // The menu lists the snippets of the language and phase being edited; a pick is inserted at the caret.
    private void OnSnippetsOpening(object sender, object e)
    {
        if (ViewModel is not { } vm)
        {
            return;
        }

        SnippetsMenu.Items.Clear();
        var lua = vm.Selected.Language == ScriptLanguage.Lua;
        foreach (var snippet in ScriptSnippetCatalogue.For(lua, CurrentPhase()))
        {
            var template = snippet.Template(lua)!;
            var item = new MenuFlyoutItem { Text = snippet.Name };
            item.Click += (_, _) => ScriptEditor.InsertSnippet(template);
            SnippetsMenu.Items.Add(item);
        }

        if (SnippetsMenu.Items.Count == 0)
        {
            SnippetsMenu.Items.Add(new MenuFlyoutItem { Text = Strings.ScriptSnippetsEmpty, IsEnabled = false });
        }
    }

    private async void OnConvertClick(object sender, RoutedEventArgs e)
    {
        if (ViewModel is not { } vm)
        {
            return;
        }

        var dialog = new ConvertScriptDialog(vm.Selected.Language) { XamlRoot = XamlRoot, RequestedTheme = ActualTheme };
        await dialog.ShowAsync();
        if (!string.IsNullOrEmpty(dialog.Result))
        {
            var current = vm.Selected.Source;
            vm.Selected.Source = current.Length == 0 ? dialog.Result : current.TrimEnd() + "\n" + dialog.Result;
        }
    }

    private void OnViewModelChanged()
    {
        Bindings?.Update();
        SyncPickers();
    }

    // Both pickers are index based (enums cannot cross into XAML under Native AOT) and follow the selected block.
    private void SyncPickers()
    {
        if (ViewModel is not { } vm)
        {
            return;
        }

        _syncing = true;
        try
        {
            ScriptPhases.SelectedIndex = vm.SelectedPhase == ScriptPhase.PostResponse ? 1 : 0;
            ScriptLanguageBox.SelectedIndex = LanguageIndex(vm.Selected.Language);
        }
        finally
        {
            _syncing = false;
        }
    }

    private static int LanguageIndex(ScriptLanguage language)
    {
        for (var i = 0; i < ScriptBlockEditorViewModel.Languages.Count; i++)
        {
            if (ScriptBlockEditorViewModel.Languages[i].Language == language)
            {
                return i;
            }
        }

        return 0;
    }

    private void OnScriptPhaseChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_syncing && ViewModel is { } vm && ScriptPhases.SelectedIndex >= 0)
        {
            vm.SelectedPhase = ScriptPhases.SelectedIndex == 1 ? ScriptPhase.PostResponse : ScriptPhase.PreRequest;
            // The editor now shows the other block (x:Bind re-targets Selected); its undo history starts over.
            SyncPickers();
        }
    }

    private void OnScriptLanguageChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_syncing && ViewModel is { } vm && ScriptLanguageBox.SelectedIndex >= 0)
        {
            vm.Selected.Language = ScriptBlockEditorViewModel.Languages[ScriptLanguageBox.SelectedIndex].Language;
        }
    }
}
