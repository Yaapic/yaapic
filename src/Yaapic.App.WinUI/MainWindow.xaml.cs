using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.System;
using Yaapic.Core.Preferences;
using Yaapic.Localization;
using Yaapic.ViewModels.Collections;
using Yaapic.ViewModels.Protocols;
using Yaapic.ViewModels.Requests;
using Yaapic.ViewModels.Shell;
using Yaapic.ViewModels.Tabs;

namespace Yaapic.App.WinUI;

/// <summary>The themed main window, bound to the <see cref="ShellViewModel"/>.</summary>
public sealed partial class MainWindow : Window
{
    private const int MinWidth = 900;
    private const int MinHeight = 600;

    private ShellViewModel? _viewModel;
    private bool _closeConfirmed;
    private bool _closePending;
    private bool _dialogOpen;
    private bool _aiSettingsOpen;
    private Views.DetachedViewWindow? _monitorsWindow;
    private const double ConsoleReservedHeight = 300;
    private const VirtualKey ConsoleToggleKey = (VirtualKey)0xC0;

    /// <summary>Initializes the window.</summary>
    public MainWindow()
    {
        InitializeComponent();
        _ = new Views.ColumnResizer(Body, Sidebar, SidebarSplitter, PaneId.Sidebar, ((App)Application.Current).Panes, 48 + 400); // the rail and a usable editor
        _ = new Views.ColumnResizer(Body, AssistantHost, AssistantSplitter, PaneId.Assistant, ((App)Application.Current).Panes, 48 + 272 + 360, fromRight: true);
        // Mica is applied to the title bar only: the content grid paints an opaque surface.
        ExtendsContentIntoTitleBar = true;
        SetTitleBar(TitleBar);
        // Tall caption buttons (48 px) match the 48 px title bar; the standard 32 px ones look undersized.
        AppWindow.TitleBar.PreferredHeightOption = TitleBarHeightOption.Tall;
        AppWindow.Resize(new Windows.Graphics.SizeInt32(MinWidth, MinHeight));
        if (AppWindow.Presenter is OverlappedPresenter presenter)
        {
            presenter.PreferredMinimumWidth = MinWidth;
            presenter.PreferredMinimumHeight = MinHeight;
        }

        AppWindow.Closing += OnClosing;
        Activated += (_, e) =>
        {
            if (e.WindowActivationState != WindowActivationState.Deactivated)
            {
                ((App)Application.Current).DialogOwner = this;
            }
        };
        Root.ActualThemeChanged += (_, _) => ApplyCaptionButtonColors();
        ApplyCaptionButtonColors();
        // Ctrl+` (the OEM 3 key, 0xC0 on a US layout) has no named VirtualKey and no KeyboardAccelerator match: handle the key.
        Root.KeyDown += OnRootKeyDown;
        // The console never takes the whole window: the request area keeps at least 300 dips (title bar, tabs and status bar included).
        Root.SizeChanged += (_, e) => ConsolePanel.MaxHeight = Math.Max(ShellViewModel.MinConsoleHeight, e.NewSize.Height - ConsoleReservedHeight);
    }

    // The caption buttons follow the OS theme, not the element theme forced by --theme or the Settings menu: colour them
    // from the tokens (text.primary / text.secondary, overlay.hover) so they stay visible on both surfaces.
    private void ApplyCaptionButtonColors()
    {
        var light = Root.ActualTheme == ElementTheme.Light;
        Presentation.BrushMap.IsLight = light;
        Presentation.MethodBrush.RefreshAll();
        Bindings?.Update(); // the rail brushes come from BrushMap and are bound once
        Presentation.CaptionColors.Apply(AppWindow.TitleBar, light);
    }

    /// <summary>Gets or sets the shell the window displays; setting it refreshes every binding.</summary>
    public ShellViewModel? ViewModel
    {
        get => _viewModel;
        set
        {
            if (_viewModel is not null)
            {
                _viewModel.Collections.PropertyChanged -= OnCollectionsChanged;
                _viewModel.EnvironmentsRequested -= OnEnvironmentsRequested;
                _viewModel.CertificatesRequested -= OnCertificatesRequested;
                _viewModel.JwtDecoderRequested -= OnJwtDecoderRequested;
                _viewModel.AiSettingsRequested -= OnAiSettingsRequested;
                _viewModel.NewRequestFromTextRequested -= OnNewRequestFromTextRequested;
                _viewModel.ImportRequested -= OnImportRequested;
                _viewModel.ExportRequested -= OnExportRequested;
                _viewModel.Vault.SetupRequested -= OnVaultRequested;
                _viewModel.Vault.UnlockRequested -= OnVaultRequested;
                _viewModel.Updates.SettingsRequested -= OnUpdatesRequested;
                _viewModel.DetachedWindowRequested -= OnDetachedWindowRequested;
                _viewModel.Redocked -= OnRedocked;
            }

            _viewModel = value;
            Bindings.Update();
            if (_viewModel is not null)
            {
                _viewModel.Collections.PropertyChanged += OnCollectionsChanged;
                _viewModel.EnvironmentsRequested += OnEnvironmentsRequested;
                _viewModel.CertificatesRequested += OnCertificatesRequested;
                _viewModel.JwtDecoderRequested += OnJwtDecoderRequested;
                _viewModel.AiSettingsRequested += OnAiSettingsRequested;
                _viewModel.NewRequestFromTextRequested += OnNewRequestFromTextRequested;
                if (_viewModel.AssistantDialogs is { } dialogs)
                {
                    dialogs.Target = new Services.WinUIAssistantDialogs(() => Root.XamlRoot, () => Root.RequestedTheme, new Services.WinUIDialogService(() => this));
                }
                _viewModel.ImportRequested += OnImportRequested;
                _viewModel.ExportRequested += OnExportRequested;
                _viewModel.Vault.SetupRequested += OnVaultRequested;
                _viewModel.Vault.UnlockRequested += OnVaultRequested;
                _viewModel.Updates.SettingsRequested += OnUpdatesRequested;
                _viewModel.DetachedWindowRequested += OnDetachedWindowRequested;
                _viewModel.Redocked += OnRedocked;
            }
        }
    }

    private async void OnClosing(AppWindow sender, AppWindowClosingEventArgs args)
    {
        if (_closeConfirmed || _viewModel is null)
        {
            return;
        }

        args.Cancel = true;
        // A second click on the caption close button while the save prompt is open must not open a second dialog
        // (WinUI allows one ContentDialog at a time and throws otherwise).
        if (_closePending)
        {
            return;
        }

        _closePending = true;
        try
        {
            if (await _viewModel.RequestCloseAsync())
            {
                _closeConfirmed = true;
                if (_monitorsWindow is { } detached)
                {
                    _monitorsWindow = null;
                    detached.ClosingForShutdown = true;
                    detached.Close();
                }

                Close();
            }
        }
        finally
        {
            _closePending = false;
        }
    }

    private void OnDetachedWindowRequested(object? sender, ShellSection section)
    {
        if (section != ShellSection.Monitors || _viewModel is not { } shell)
        {
            return;
        }

        if (_monitorsWindow is null)
        {
            var view = new Views.MonitorsView { ViewModel = shell.Monitors, FocusListOnLoad = true };
            AutomationProperties.SetName(view, Strings.MonitorTitle);
            var window = new Views.DetachedViewWindow($"{Strings.MonitorTitle} - Yaapic", view, shell.RedockMonitorsCommand, Root.RequestedTheme);
            window.Activated += (_, e) =>
            {
                if (e.WindowActivationState != WindowActivationState.Deactivated)
                {
                    ((App)Application.Current).DialogOwner = window;
                }
            };
            window.Closed += (_, _) =>
            {
                ((App)Application.Current).DialogOwner = this;
                if (ReferenceEquals(_monitorsWindow, window))
                {
                    _monitorsWindow = null;
                    if (!window.ClosingForShutdown)
                    {
                        shell.Redock(ShellSection.Monitors, show: false);
                    }
                }
            };
            _monitorsWindow = window;
        }

        // Set before Activate(): the Activated event may arrive after a dialog (the close prompt) is already requested.
        ((App)Application.Current).DialogOwner = _monitorsWindow;
        _monitorsWindow.Activate();
    }

    private void OnRedocked(object? sender, ShellSection section)
    {
        if (section == ShellSection.Monitors && _monitorsWindow is { } window)
        {
            _monitorsWindow = null;
            window.Close();
        }
    }

    private void OnRootKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == ConsoleToggleKey
            && Microsoft.UI.Input.InputKeyboardSource.GetKeyStateForCurrentThread(VirtualKey.Control).HasFlag(Windows.UI.Core.CoreVirtualKeyStates.Down))
        {
            _viewModel?.ToggleConsoleCommand.Execute(null);
            e.Handled = true;
        }
    }

    private void OnNewTab(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        _viewModel?.Tabs.NewTab();
        args.Handled = true;
    }

    private void OnCloseTab(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        if (_viewModel is { IsRequestsSection: true })
        {
            _viewModel.Tabs.CloseActiveCommand.Execute(null);
        }

        args.Handled = true;
    }

    private void OnSaveTab(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        if (_viewModel is { IsRequestsSection: true })
        {
            _viewModel.Tabs.SaveActiveCommand.Execute(null);
        }
        else if (_viewModel is { IsFlowsSection: true })
        {
            _viewModel.Flows?.HandleShortcut(Yaapic.ViewModels.Flows.FlowKey.S, Yaapic.ViewModels.Flows.FlowModifiers.Control);
        }

        args.Handled = true;
    }

    private void OnEditorSaveRequested(object sender, RoutedEventArgs e) => _viewModel?.Tabs.SaveActiveCommand.Execute(null);

    private void OnAddTab(object sender, RoutedEventArgs e) => _viewModel?.Tabs.NewTab();

    // The drop-down next to "+": one entry per kind of request, in the same order as the folder menu.
    private void OnNewTabMenuOpening(object? sender, object e)
    {
        var menu = (MenuFlyout)sender!;
        menu.Items.Clear();
        foreach (var choice in Enum.GetValues<NewRequestChoice>())
        {
            var kind = choice;
            var item = new MenuFlyoutItem { Text = NewRequestFactory.Title(kind) };
            item.Click += (_, _) => _viewModel?.Tabs.NewTab(kind);
            menu.Items.Add(item);
        }

        if (_viewModel is { IsAiReady: true } shell)
        {
            menu.Items.Add(new MenuFlyoutSeparator());
            var fromText = new MenuFlyoutItem { Text = Strings.AiGenerateTitle + "..." };
            fromText.Click += (_, _) => shell.RequestNewRequestFromText();
            menu.Items.Add(fromText);
        }
    }

    private void OnTabCloseRequested(TabView sender, TabViewTabCloseRequestedEventArgs args)
    {
        if (_viewModel is not null && args.Item is RequestEditorViewModel tab)
        {
            _ = _viewModel.Tabs.CloseAsync(tab);
        }
    }

    private void OnNodeInvoked(TreeView sender, TreeViewItemInvokedEventArgs args)
    {
        if (args.InvokedItem is CollectionNodeViewModel node)
        {
            _viewModel?.Collections.OpenCommand.Execute(node);
        }
    }

    private void OnNodeContextRequested(UIElement sender, ContextRequestedEventArgs args)
    {
        if (_viewModel is null || NodeAt(args.OriginalSource as DependencyObject) is not { } node)
        {
            return;
        }

        var tree = _viewModel.Collections;
        var menu = new MenuFlyout();
        if (node.IsFolder)
        {
            var newMenu = new MenuFlyoutSubItem { Text = Strings.RequestNewMenu };
            foreach (var choice in Enum.GetValues<NewRequestChoice>())
            {
                AddItem(newMenu.Items, NewRequestFactory.Title(choice), tree.NewRequestOfKindCommand, new NewRequestArgs(node, choice));
            }

            menu.Items.Add(newMenu);
            AddItem(menu, Strings.CollectionsNewFolder, tree.NewFolderCommand, node);
            AddItem(menu, Strings.CommonRename, tree.RenameFolderCommand, node);
            AddItem(menu, Strings.SettingsTitle, tree.EditSettingsCommand, node);
            AddItem(menu, Strings.CommonDelete, tree.DeleteFolderCommand, node);
            if (node.IsCollection)
            {
                AddItem(menu, Strings.CollectionsExport, _viewModel.ExportCollectionCommand, node);
            }

            menu.Items.Add(new MenuFlyoutSeparator());
            AddItem(menu, Strings.CollectionsRunFolder, _viewModel.RunFolderCommand, node);
            AddItem(menu, Strings.CollectionsLoadTest, _viewModel.LoadTestFolderCommand, node);
            AddItem(menu, Strings.CollectionsCreateMock, _viewModel.MockFromFolderCommand, node);
            AddItem(menu, Strings.CollectionsMonitorFolder, _viewModel.MonitorFolderCommand, node);
        }
        else
        {
            AddItem(menu, Strings.CommonRename, tree.RenameRequestCommand, node);
            AddItem(menu, Strings.CommonDuplicate, tree.DuplicateRequestCommand, node);
            AddItem(menu, Strings.CommonDelete, tree.DeleteRequestCommand, node);
        }

        var targets = tree.GetMoveTargets(node);
        if (targets.Count > 0)
        {
            var moveTo = new MenuFlyoutSubItem { Text = Strings.CollectionsMoveTo };
            foreach (var target in targets)
            {
                AddItem(moveTo.Items, target.Path, tree.MoveCommand, new MoveRequest(node, target));
            }

            menu.Items.Add(moveTo);
        }

        args.Handled = true;
        if (args.TryGetPosition((UIElement)sender, out var point))
        {
            menu.ShowAt((UIElement)sender, point);
        }
        else
        {
            menu.ShowAt((FrameworkElement)args.OriginalSource);
        }
    }

    private static void AddItem(MenuFlyout menu, string text, System.Windows.Input.ICommand command, object parameter) =>
        AddItem(menu.Items, text, command, parameter);

    private static void AddItem(IList<MenuFlyoutItemBase> items, string text, System.Windows.Input.ICommand command, object parameter) =>
        items.Add(new MenuFlyoutItem { Text = text, Command = command, CommandParameter = parameter });

    private static CollectionNodeViewModel? NodeAt(DependencyObject? element)
    {
        for (; element is not null; element = VisualTreeHelper.GetParent(element))
        {
            if (element is FrameworkElement { DataContext: CollectionNodeViewModel node })
            {
                return node;
            }

            if (element is TreeViewItem { Content: CollectionNodeViewModel content })
            {
                return content;
            }
        }

        return null;
    }

    private void OnTreeKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (_viewModel is null || CollectionTree.SelectedItem is not CollectionNodeViewModel node)
        {
            return;
        }

        var tree = _viewModel.Collections;
        var command = e.Key switch
        {
            VirtualKey.F2 => node.IsFolder ? tree.RenameFolderCommand : tree.RenameRequestCommand,
            VirtualKey.Delete => node.IsFolder ? tree.DeleteFolderCommand : tree.DeleteRequestCommand,
            _ => null,
        };
        if (command is not null)
        {
            command.Execute(node);
            e.Handled = true;
        }
    }

    private void OnEnvironmentMenuOpening(object? sender, object e)
    {
        if (_viewModel is null)
        {
            return;
        }

        var environments = _viewModel.Environments;
        EnvironmentMenu.Items.Clear();
        foreach (var environment in environments.GetAvailable())
        {
            var item = new RadioMenuFlyoutItem
            {
                Text = environment.Name,
                GroupName = "Environment",
                IsChecked = environment == environments.ActiveEnvironment,
            };
            item.Click += (_, _) => environments.ActiveEnvironment = environment;
            EnvironmentMenu.Items.Add(item);
        }

        var none = new RadioMenuFlyoutItem
        {
            Text = Strings.PaletteNoEnvironment,
            GroupName = "Environment",
            IsChecked = environments.ActiveEnvironment is null,
        };
        none.Click += (_, _) => environments.ActiveEnvironment = null;
        EnvironmentMenu.Items.Add(none);
        EnvironmentMenu.Items.Add(new MenuFlyoutSeparator());
        var manage = new MenuFlyoutItem { Text = Strings.EnvironmentsManage };
        manage.Click += OnManageEnvironments;
        EnvironmentMenu.Items.Add(manage);
    }

    private void OnEnvironmentsShortcut(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        OnManageEnvironments(sender, new RoutedEventArgs());
        args.Handled = true;
    }

    private void OnPaletteShortcut(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        _viewModel?.OpenPaletteCommand.Execute(null);
        args.Handled = true;
    }

    private void OnAssistantShortcut(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        _viewModel?.ToggleAssistantCommand.Execute(null);
        args.Handled = true;
    }

    private void OnNextTabShortcut(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        _viewModel?.Tabs.NextTabCommand.Execute(null);
        args.Handled = true;
    }

    private void OnPreviousTabShortcut(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        _viewModel?.Tabs.PreviousTabCommand.Execute(null);
        args.Handled = true;
    }

    private void OnEnvironmentsRequested(object? sender, EventArgs e) => OnManageEnvironments(this, new RoutedEventArgs());

    private void OnFilterShortcut(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        FilterBox.Focus(FocusState.Keyboard);
        args.Handled = true;
    }

    private async void OnCollectionsChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(CollectionTreeViewModel.SettingsEditor) || _viewModel?.Collections is not { SettingsEditor: { } editor } tree)
        {
            return;
        }

        // One ContentDialog at a time: drop the request while another dialog is open.
        if (_dialogOpen)
        {
            tree.CloseSettingsCommand.Execute(null);
            return;
        }

        _dialogOpen = true;
        try
        {
            await Views.FolderSettingsDialog.RunAsync(editor, Root.XamlRoot, Root.RequestedTheme);
        }
        finally
        {
            _dialogOpen = false;
            tree.CloseSettingsCommand.Execute(null);
        }
    }

    private void OnVariableScopeOpenRequested(object? sender, Views.VariableScopeOpenRequest request)
    {
        if (_viewModel is null)
        {
            return;
        }

        if (request.Scope == Yaapic.Core.Variables.VariableScopeKind.Collection)
        {
            // The settings dialog opens through OnCollectionsChanged once the editor is set.
            _viewModel.Collections.OpenCollectionSettings(request.RequestId);
            return;
        }

        var environments = _viewModel.Environments;
        if (request.Scope == Yaapic.Core.Variables.VariableScopeKind.Globals)
        {
            environments.IsEditingGlobals = true;
        }
        else if (environments.ActiveEnvironment is { } active)
        {
            environments.EditedEnvironment = active;
        }

        OnManageEnvironments(this, new RoutedEventArgs());
    }

    private async void OnManageEnvironments(object sender, RoutedEventArgs e)
    {
        // One ContentDialog at a time: ignore the shortcut / rail click while a dialog is already open.
        if (_viewModel is not null && !_dialogOpen)
        {
            _dialogOpen = true;
            try
            {
                await new Views.EnvironmentsDialog(_viewModel.Environments, _viewModel.Globals) { XamlRoot = Root.XamlRoot, RequestedTheme = Root.RequestedTheme }.ShowAsync();
            }
            finally
            {
                _dialogOpen = false;
            }
        }
    }

    private async void OnVaultRequested(object? sender, EventArgs e)
    {
        if (_viewModel is null || (_dialogOpen && !_aiSettingsOpen))
        {
            return;
        }

        _dialogOpen = true;
        try
        {
            await ShowVaultDialogAsync(_viewModel);
        }
        finally
        {
            _dialogOpen = _aiSettingsOpen;
        }
    }

    private Task ShowVaultDialogAsync(ShellViewModel shell) =>
        Services.WinUIDialogService.NestedAsync(
            () => new Views.VaultDialog(shell.Vault) { XamlRoot = Root.XamlRoot, RequestedTheme = Root.RequestedTheme }.ShowAsync().AsTask());

    private async void OnCertificatesRequested(object? sender, EventArgs e)
    {
        if (_viewModel is not { } shell || _dialogOpen)
        {
            return;
        }

        _dialogOpen = true;
        try
        {
            var certificates = shell.CreateCertificates();
            await certificates.LoadAsync();
            await Views.CertificatesDialog.RunAsync(
                certificates, new Services.WinUIDialogService(() => this), () => ShowVaultDialogAsync(shell), Root.XamlRoot, Root.RequestedTheme);
        }
        finally
        {
            _dialogOpen = false;
        }
    }

    private async void OnJwtDecoderRequested(object? sender, EventArgs e)
    {
        if (_viewModel is not { } shell || _dialogOpen)
        {
            return;
        }

        _dialogOpen = true;
        try
        {
            await new Views.JwtDecoderDialog(shell.CreateJwtDecoder()) { XamlRoot = Root.XamlRoot, RequestedTheme = Root.RequestedTheme }.ShowAsync();
        }
        finally
        {
            _dialogOpen = false;
        }
    }

    private void OnImportClick(object sender, RoutedEventArgs e) => _viewModel?.RequestImport();

    private async void OnImportRequested(object? sender, EventArgs e)
    {
        if (_viewModel is not { } shell || _dialogOpen)
        {
            return;
        }

        _dialogOpen = true;
        try
        {
            await new Views.ImportDialog(shell.CreateImport()) { XamlRoot = Root.XamlRoot, RequestedTheme = Root.RequestedTheme }.ShowAsync();
        }
        finally
        {
            _dialogOpen = false;
        }
    }

    private async void OnExportRequested(object? sender, Guid? collectionId)
    {
        if (_viewModel is not { } shell || _dialogOpen)
        {
            return;
        }

        _dialogOpen = true;
        try
        {
            var export = shell.CreateExport();
            await export.LoadAsync(collectionId);
            await new Views.ExportDialog(export) { XamlRoot = Root.XamlRoot, RequestedTheme = Root.RequestedTheme }.ShowAsync();
        }
        finally
        {
            _dialogOpen = false;
        }
    }

    private void OnUpdatesClick(object sender, RoutedEventArgs e) => OnUpdatesRequested(sender, EventArgs.Empty);

    private async void OnAiSettingsRequested(object? sender, EventArgs e)
    {
        if (_viewModel is not { } shell || _dialogOpen)
        {
            return;
        }

        _dialogOpen = true;
        _aiSettingsOpen = true;
        try
        {
            var settings = shell.CreateAiSettings();
            await settings.LoadAsync(CancellationToken.None);
            await Views.AiSettingsDialog.RunAsync(settings, Root.XamlRoot, Root.RequestedTheme);
        }
        finally
        {
            _aiSettingsOpen = false;
            _dialogOpen = false;
        }
    }

    private async void OnNewRequestFromTextRequested(object? sender, EventArgs e)
    {
        if (_viewModel is not { } shell || _dialogOpen)
        {
            return;
        }

        _dialogOpen = true;
        try
        {
            await Views.NewRequestFromTextDialog.ShowAsync(shell.CreateNewRequestFromText(), Root.XamlRoot, Root.RequestedTheme);
        }
        finally
        {
            _dialogOpen = false;
        }
    }

    private async void OnUpdatesRequested(object? sender, EventArgs e)
    {
        if (_viewModel is null || _dialogOpen)
        {
            return;
        }

        _dialogOpen = true;
        try
        {
            await new Views.UpdatesDialog(_viewModel.Updates, ((App)Application.Current).Settings, ((App)Application.Current).Restart) { XamlRoot = Root.XamlRoot, RequestedTheme = Root.RequestedTheme }.ShowAsync();
        }
        finally
        {
            _dialogOpen = false;
        }
    }

    private void OnThemeDark(object sender, RoutedEventArgs e) => SetTheme(ElementTheme.Dark);

    private void OnThemeLight(object sender, RoutedEventArgs e) => SetTheme(ElementTheme.Light);

    // High contrast follows the OS setting: ElementTheme cannot force it.
    private void OnThemeSystem(object sender, RoutedEventArgs e) => SetTheme(ElementTheme.Default);

    /// <summary>Applies a theme, shared by the Settings menu and the <c>--theme</c> command-line option.</summary>
    /// <param name="theme">The element theme to apply.</param>
    internal void SetTheme(ElementTheme theme)
    {
        Root.RequestedTheme = theme;
        _monitorsWindow?.SetTheme(theme);
    }
}
