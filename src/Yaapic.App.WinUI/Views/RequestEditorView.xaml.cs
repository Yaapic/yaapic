using System.ComponentModel;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Yaapic.App.WinUI.Presentation;
using Yaapic.Domain.Http;
using Yaapic.Localization;
using Yaapic.ViewModels.Protocols;
using Yaapic.ViewModels.Requests;

namespace Yaapic.App.WinUI.Views;

/// <summary>Editor of one request tab: name, method, URL, send, params, headers and body.</summary>
public sealed partial class RequestEditorView : UserControl
{
    /// <summary>Identifies the <see cref="ViewModel"/> dependency property.</summary>
    public static readonly DependencyProperty ViewModelProperty = DependencyProperty.Register(
        nameof(ViewModel), typeof(RequestEditorViewModel), typeof(RequestEditorView),
        new PropertyMetadata(null, (d, _) => ((RequestEditorView)d).OnViewModelChanged()));

    /// <summary>Raised when the user asks to save the request from the header button.</summary>
    public event RoutedEventHandler? SaveRequested;

    /// <summary>Raised when a variable popup asks to open the editor of the scope that holds the variable.</summary>
    public event EventHandler<VariableScopeOpenRequest>? VariableScopeOpenRequested;

    /// <summary>Initializes the view.</summary>
    public RequestEditorView()
    {
        InitializeComponent();
        foreach (var method in RequestEditorViewModel.Methods)
        {
            var item = new MenuFlyoutItem
            {
                Text = method.ToText(),
                Tag = method.ToText(),
                Foreground = BrushMap.Method(method),
                FontFamily = (FontFamily)Application.Current.Resources["YaapicMonoFont"],
                FontWeight = Microsoft.UI.Text.FontWeights.Bold,
                FontSize = 12,
            };
            item.Click += OnMethodClick;
            MethodFlyout.Items.Add(item);
        }

        // The brushes depend on the window theme, which can change after construction: refresh them whenever the menu opens.
        MethodFlyout.Opening += (_, _) =>
        {
            for (var i = 0; i < RequestEditorViewModel.Methods.Count; i++)
            {
                ((MenuFlyoutItem)MethodFlyout.Items[i]).Foreground = BrushMap.Method(RequestEditorViewModel.Methods[i]);
            }
        };
        foreach (var protocol in RequestEditorViewModel.Protocols)
        {
            ProtocolBox.Items.Add(new ComboBoxItem { Content = protocol.DisplayName() });
        }

        SectionTabs.SizeChanged += (_, _) => UpdateTabOverflow();
        ActualThemeChanged += (_, _) =>
        {
            BrushMap.IsLight = ActualTheme == ElementTheme.Light;
            Bindings?.Update();
        };
    }

    private static readonly string[] ContentTypeNames = ["JSON", "Text", "XML", "HTML", "JavaScript"];

    /// <summary>Gets or sets the edited request.</summary>
    public RequestEditorViewModel? ViewModel
    {
        get => (RequestEditorViewModel?)GetValue(ViewModelProperty);
        set => SetValue(ViewModelProperty, value);
    }

    private VariableContext? _variables;

    private PaneLayoutViewModel? _layout;

    private RequestEditorViewModel? _subscribed;

    private static bool _codeDialogOpen;

    private async void OnCodeGenerationRequested(object? sender, EventArgs e)
    {
        if (_subscribed is not { } vm || _codeDialogOpen || XamlRoot is null)
        {
            return;
        }

        _codeDialogOpen = true;
        try
        {
            var generation = vm.CreateCodeGeneration();
            await generation.InitializeAsync();
            await new CodeGenerationDialog(generation) { XamlRoot = XamlRoot, RequestedTheme = ActualTheme }.ShowAsync();
        }
        finally
        {
            _codeDialogOpen = false;
        }
    }

    private void OnViewModelChanged()
    {
        Bindings?.Update();
        if (_subscribed is not null)
        {
            _subscribed.CodeGenerationRequested -= OnCodeGenerationRequested;
        }

        if (_subscribed is not null)
        {
            _subscribed.PropertyChanged -= OnEditorPropertyChanged;
        }

        _subscribed = ViewModel;
        if (_subscribed is not null)
        {
            _subscribed.CodeGenerationRequested += OnCodeGenerationRequested;
            _subscribed.PropertyChanged += OnEditorPropertyChanged;
        }

        ApplyProtocol();

        if (_layout is not null)
        {
            _layout.PropertyChanged -= OnLayoutChanged;
        }

        _layout = ViewModel?.Layout;
        if (_layout is not null)
        {
            _layout.PropertyChanged += OnLayoutChanged;
        }

        ApplyLayout();
        if (_variables is not null)
        {
            _variables.OpenRequested -= OnVariableOpenRequested;
        }

        _variables = ViewModel?.Variables;
        if (_variables is not null)
        {
            _variables.OpenRequested += OnVariableOpenRequested;
        }

        if (ViewModel is not { } vm)
        {
            return;
        }

        // The pickers are index based: boxed managed enums cannot cross into XAML under Native AOT.
        BodyNone.IsChecked = vm.BodyKind == BodyKind.None;
        BodyRaw.IsChecked = vm.BodyKind == BodyKind.Raw;
        BodyGraphQl.IsChecked = vm.BodyKind == BodyKind.GraphQl;
        BodyUrlEncoded.IsChecked = vm.BodyKind == BodyKind.UrlEncoded;
        BodyFormData.IsChecked = vm.BodyKind == BodyKind.FormData;
        BodyBinary.IsChecked = vm.BodyKind == BodyKind.Binary;
        ContentTypeLabel.Text = ContentTypeNames[IndexOf(RequestEditorViewModel.ContentTypes, vm.BodyContentType)];
        TimeoutBox.Value = vm.TimeoutSeconds;

        // Items are built here: ComboBoxItem.IsEnabled cannot be bound from a plain list.
        _syncingVersion = true;
        HttpVersionBox.Items.Clear();
        foreach (var choice in vm.HttpVersionChoices)
        {
            HttpVersionBox.Items.Add(new ComboBoxItem { Content = choice.Label, IsEnabled = choice.IsAvailable });
        }

        HttpVersionBox.SelectedIndex = IndexOfVersion(vm);
        _syncingVersion = false;
    }

    private bool _syncingProtocol;

    /// <summary>Gets the WebSocket session of the request, or null.</summary>
    public WebSocketSessionViewModel? WebSocketSession => ViewModel?.Session as WebSocketSessionViewModel;

    /// <summary>Gets the Socket.IO session of the request, or null.</summary>
    public SocketIoSessionViewModel? SocketIoSession => ViewModel?.Session as SocketIoSessionViewModel;

    /// <summary>Gets the MQTT session of the request, or null.</summary>
    public MqttSessionViewModel? MqttSession => ViewModel?.Session as MqttSessionViewModel;

    /// <summary>Gets the gRPC session of the request, or null.</summary>
    public GrpcSessionViewModel? GrpcSession => ViewModel?.Session as GrpcSessionViewModel;

    /// <summary>Gets the SSE session of the request, or null.</summary>
    public SseSessionViewModel? SseSession => ViewModel?.Session as SseSessionViewModel;

    // Builds the panes of the current session (once per session) and shows the protocol fields of the Settings tab.
    private void ApplySessionPanes(RequestEditorViewModel vm)
    {
        if (!ReferenceEquals(_panesSession, vm.Session))
        {
            _panesSession = vm.Session;
            WebSocketPane.Content = WebSocketSession is { } ws ? new WebSocketPane(ws) : null;
            SocketIoPane.Content = SocketIoSession is { } sio ? new SocketIoPane(sio) : null;
            MqttPane.Content = MqttSession is { } mqtt ? new MqttPane(mqtt) : null;
            GrpcPane.Content = GrpcSession is { } grpc ? new GrpcPane(grpc) : null;
            GrpcPicker.Content = GrpcSession is { } picker ? new GrpcMethodPicker(picker) : null;
            GrpcResponse.Content = GrpcSession is { } response ? new GrpcResponseView(response) : null;
            Bindings?.Update();
        }

        WebSocketSettings.Visibility = Show(WebSocketSession is not null);
        SocketIoSettings.Visibility = Show(SocketIoSession is not null);
    }

    private ProtocolSessionViewModel? _panesSession;

    private void OnEditorPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(RequestEditorViewModel.Protocol) or nameof(RequestEditorViewModel.Session))
        {
            ApplyProtocol();
        }
    }

    private void OnProtocolChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_syncingProtocol && ViewModel is { } vm && ProtocolBox.SelectedIndex >= 0)
        {
            // The view model refuses the change while a session is active; ApplyProtocol then puts the picker back.
            vm.Protocol = RequestEditorViewModel.Protocols[ProtocolBox.SelectedIndex];
            ApplyProtocol();
        }
    }

    // Shows the request tabs, the protocol tab and the response area of the current protocol.
    private void ApplyProtocol()
    {
        if (ViewModel is not { } vm)
        {
            return;
        }

        _syncingProtocol = true;
        ProtocolBox.SelectedIndex = IndexOf(RequestEditorViewModel.Protocols, vm.Protocol);
        _syncingProtocol = false;

        ProtocolTab.Visibility = vm.Protocol is RequestProtocol.WebSocket or RequestProtocol.SocketIo or RequestProtocol.Mqtt or RequestProtocol.Grpc
            ? Visibility.Visible : Visibility.Collapsed;
        ProtocolTabLabel.Text = vm.IsMqtt ? Strings.RequestTabPublish : Strings.RequestTabMessage;
        SubscriptionsTab.Visibility = Show(vm.IsMqtt);
        ConnectionTab.Visibility = Show(vm.IsMqtt);
        ServiceTab.Visibility = Show(vm.IsGrpc);
        HeadersTabLabel.Text = vm.IsGrpc ? Strings.RequestTabMetadata : Strings.RequestTabHeaders;
        ParamsTab.Visibility = Show(vm.ShowsParams);
        HeadersTab.Visibility = Show(vm.ShowsHeaders);
        BodyTab.Visibility = Show(vm.ShowsBody);
        AuthTab.Visibility = Show(vm.ShowsAuth);
        ScriptsTab.Visibility = Show(vm.ShowsScripts);

        ApplySessionPanes(vm);
        ResponseView.Visibility = Show(vm.IsHttp);
        LogView.Visibility = Show(vm.Protocol.IsSessionBased() && vm.Session is not null && !vm.IsGrpc);
        GrpcResponse.Visibility = Show(vm.IsGrpc && vm.Session is not null);
        UnavailableText.Visibility = Show(vm.ProtocolUnavailable);

        // A tab that is no longer offered gives way to the first one that is; a new protocol opens on its own tab.
        var changed = vm.Protocol != _appliedProtocol;
        _appliedProtocol = vm.Protocol;
        var current = Sections.FirstOrDefault(t => t.Tab.IsChecked == true).Tab;
        var target = !changed && current is { Visibility: Visibility.Visible }
            ? current
            : Sections.First(t => t.Tab.Visibility == Visibility.Visible).Tab;
        OnTabClick(target, new RoutedEventArgs());
        _compactTabs = false;
        TabStrip.Visibility = Visibility.Visible;
        UpdateTabOverflow();
    }

    private RequestProtocol _appliedProtocol = RequestProtocol.Http;

    private static Visibility Show(bool visible) => visible ? Visibility.Visible : Visibility.Collapsed;

    private void OnVariableOpenRequested(object? sender, Yaapic.Core.Variables.VariableScopeKind scope)
    {
        if (ViewModel is { } vm)
        {
            VariableScopeOpenRequested?.Invoke(this, new VariableScopeOpenRequest(vm.Id, scope));
        }
    }

    private bool _syncingVersion;

    private static int IndexOfVersion(RequestEditorViewModel vm)
    {
        var choices = vm.HttpVersionChoices;
        for (var i = 0; i < choices.Count; i++)
        {
            if (choices[i].Value == vm.HttpVersion)
            {
                return i;
            }
        }

        return 0;
    }

    private void OnHttpVersionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_syncingVersion && ViewModel is { } vm && HttpVersionBox.SelectedIndex >= 0)
        {
            vm.HttpVersion = vm.HttpVersionChoices[HttpVersionBox.SelectedIndex].Value;
        }
    }

    private void OnTimeoutChanged(NumberBox sender, NumberBoxValueChangedEventArgs args)
    {
        if (ViewModel is not null)
        {
            // An emptied box reports NaN; it means "use the default".
            ViewModel.TimeoutSeconds = double.IsNaN(args.NewValue) ? 0 : (int)args.NewValue;
        }
    }

    private void OnSaveClick(object sender, RoutedEventArgs e) => SaveRequested?.Invoke(this, e);

    private void OnCancelAccelerator(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        // Escape only cancels a send in flight; otherwise it stays available to the focused control.
        if (ViewModel is { IsSending: true } vm && vm.CancelCommand.CanExecute(null))
        {
            vm.CancelCommand.Execute(null);
            args.Handled = true;
        }
    }

    private void OnUrlBarGotFocus(object sender, RoutedEventArgs e) => SetUrlBarFocused(true);

    private void OnUrlBarLostFocus(object sender, RoutedEventArgs e) => SetUrlBarFocused(false);

    private void SetUrlBarFocused(bool focused)
    {
        // A 2 px focus border replaces the 1 px one; the negative content margin keeps the text from moving.
        UrlBar.BorderBrush = BrushMap.Themed(focused ? "YaapicFocusRingBrush" : "YaapicBorderControlBrush");
        UrlBar.BorderThickness = new Thickness(focused ? 2 : 1);
        UrlBarContent.Margin = new Thickness(focused ? -1 : 0);
    }

    private void OnMethodClick(object sender, RoutedEventArgs e)
    {
        if (ViewModel is not null)
        {
            // The flyout is built from Methods in order, so the item index is the method index.
            ViewModel.Method = RequestEditorViewModel.Methods[MethodFlyout.Items.IndexOf((MenuFlyoutItem)sender)];
        }
    }

    private void OnContentTypeClick(object sender, RoutedEventArgs e)
    {
        if (ViewModel is not null)
        {
            var index = int.Parse((string)((MenuFlyoutItem)sender).Tag, System.Globalization.CultureInfo.InvariantCulture);
            ViewModel.BodyContentType = RequestEditorViewModel.ContentTypes[index];
            ContentTypeLabel.Text = ContentTypeNames[index];
        }
    }

    private void OnBodyKindChecked(object sender, RoutedEventArgs e)
    {
        if (ViewModel is not null)
        {
            ViewModel.BodyKind = ReferenceEquals(sender, BodyRaw) ? BodyKind.Raw
                : ReferenceEquals(sender, BodyGraphQl) ? BodyKind.GraphQl
                : ReferenceEquals(sender, BodyUrlEncoded) ? BodyKind.UrlEncoded
                : ReferenceEquals(sender, BodyFormData) ? BodyKind.FormData
                : ReferenceEquals(sender, BodyBinary) ? BodyKind.Binary
                : BodyKind.None;
        }
    }

    private void OnSendAccelerator(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        // Non-HTTP requests have no Send: Ctrl+Enter sends the WebSocket message or emits the Socket.IO event.
        System.Windows.Input.ICommand? command = WebSocketSession?.SendCommand;
        command ??= SocketIoSession?.EmitCommand;
        command ??= MqttSession?.PublishCommand;
        command ??= GrpcSession?.PrimaryCommand;
        command ??= ViewModel?.SendCommand;
        if (command?.CanExecute(null) == true)
        {
            command.Execute(null);
        }

        args.Handled = true;
    }

    private void OnTabClick(object sender, RoutedEventArgs e)
    {
        ParamsTab.IsChecked = ReferenceEquals(sender, ParamsTab);
        HeadersTab.IsChecked = ReferenceEquals(sender, HeadersTab);
        BodyTab.IsChecked = ReferenceEquals(sender, BodyTab);
        AuthTab.IsChecked = ReferenceEquals(sender, AuthTab);
        SettingsTab.IsChecked = ReferenceEquals(sender, SettingsTab);
        ScriptsTab.IsChecked = ReferenceEquals(sender, ScriptsTab);
        ProtocolTab.IsChecked = ReferenceEquals(sender, ProtocolTab);
        SubscriptionsTab.IsChecked = ReferenceEquals(sender, SubscriptionsTab);
        ConnectionTab.IsChecked = ReferenceEquals(sender, ConnectionTab);
        ServiceTab.IsChecked = ReferenceEquals(sender, ServiceTab);
        var protocol = ViewModel?.Protocol;
        if (MqttPane.Content is MqttPane mqtt)
        {
            mqtt.ShowSection(SubscriptionsTab.IsChecked == true ? MqttPaneSection.Subscriptions
                : ConnectionTab.IsChecked == true ? MqttPaneSection.Connection : MqttPaneSection.Publish);
        }

        WebSocketPane.Visibility = Show(ProtocolTab.IsChecked == true && protocol == RequestProtocol.WebSocket);
        SocketIoPane.Visibility = Show(ProtocolTab.IsChecked == true && protocol == RequestProtocol.SocketIo);
        MqttPane.Visibility = Show((ProtocolTab.IsChecked == true || SubscriptionsTab.IsChecked == true || ConnectionTab.IsChecked == true)
            && protocol == RequestProtocol.Mqtt);
        if (GrpcPane.Content is GrpcPane grpc)
        {
            grpc.ShowSection(ServiceTab.IsChecked == true ? GrpcPaneSection.Service : GrpcPaneSection.Message);
        }

        GrpcPane.Visibility = Show((ProtocolTab.IsChecked == true || ServiceTab.IsChecked == true) && protocol == RequestProtocol.Grpc);
        ScriptsPane.Visibility = ScriptsTab.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        ScriptsBadge.Style = BadgeStyle(ScriptsTab);
        AuthPane.Visibility = AuthTab.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        SettingsPane.Visibility = SettingsTab.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        AuthBadge.Style = BadgeStyle(AuthTab);
        ParamsPane.Visibility = ParamsTab.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        HeadersPane.Visibility = HeadersTab.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        BodyPane.Visibility = BodyTab.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        ParamsBadge.Style = BadgeStyle(ParamsTab);
        HeadersBadge.Style = BadgeStyle(HeadersTab);
        BodyBadge.Style = BadgeStyle(BodyTab);
        UpdateTabOverflowLabel();
    }

    private double _stripWidth;
    private bool _compactTabs;

    // The sections the drop-down lists, in strip order: the tab, its label and its count badge.
    private (ToggleButton Tab, string Label, TextBlock? Badge)[] Sections =>
    [
        (ProtocolTab, ProtocolTabLabel.Text, null),
        (SubscriptionsTab, Strings.MqttSubscriptions, null),
        (ConnectionTab, Strings.MqttConnection, null),
        (ServiceTab, Strings.GrpcService, null),
        (ParamsTab, Strings.RequestTabParams, ParamsBadge),
        (HeadersTab, HeadersTabLabel.Text, HeadersBadge),
        (BodyTab, Strings.RequestTabBody, BodyBadge),
        (AuthTab, Strings.RequestTabAuth, AuthBadge),
        (ScriptsTab, Strings.RequestTabScripts, ScriptsBadge),
        (SettingsTab, Strings.SettingsTitle, null),
    ];


    // Swaps the tab strip for a drop-down when the strip is wider than the room (a narrow request column).
    // The strip width is measured while the strip is shown and kept, so the swap back needs no hidden measure.
    private void UpdateTabOverflow()
    {
        if (!_compactTabs)
        {
            TabStrip.Measure(new Windows.Foundation.Size(double.PositiveInfinity, double.PositiveInfinity));
            _stripWidth = TabStrip.DesiredSize.Width;
        }

        var available = SectionTabs.ActualWidth - SectionTabs.Padding.Left - SectionTabs.Padding.Right;
        if (available <= 0)
        {
            return;
        }

        _compactTabs = _stripWidth > available;
        TabStrip.Visibility = _compactTabs ? Visibility.Collapsed : Visibility.Visible;
        TabOverflow.Visibility = _compactTabs ? Visibility.Visible : Visibility.Collapsed;
        UpdateTabOverflowLabel();
    }

    private void UpdateTabOverflowLabel() =>
        TabOverflowLabel.Text = Sections.FirstOrDefault(s => s.Tab.IsChecked == true && s.Tab.Visibility == Visibility.Visible).Label ?? Strings.RequestTabParams;

    private void OnTabOverflowOpening(object? sender, object e)
    {
        TabOverflowMenu.Items.Clear();
        foreach (var (tab, label, badge) in Sections)
        {
            if (tab.Visibility != Visibility.Visible)
            {
                continue;
            }

            var text = badge is { Visibility: Visibility.Visible } ? $"{label} {badge.Text}" : label;
            var item = new RadioMenuFlyoutItem { Text = text, GroupName = "sections", IsChecked = tab.IsChecked == true };
            item.Click += (_, _) => OnTabClick(tab, new RoutedEventArgs());
            TabOverflowMenu.Items.Add(item);
        }
    }

    private bool Horizontal => _layout?.IsHorizontal == true;

    private void OnLayoutChanged(object? sender, PropertyChangedEventArgs e) => ApplyLayout();

    // Stacked: everything spans the three columns and the response is in row 5. Side by side: the header and URL bar keep the full width,
    // the section tabs and editor take the left column, and the splitter and response sit in the other two columns next to them.
    private void ApplyLayout()
    {
        var horizontal = Horizontal;
        var span = horizontal ? 1 : 3;
        Grid.SetColumnSpan(SectionTabs, span);
        Grid.SetColumnSpan(EditorContent, span);
        RequestColumn.Width = new GridLength(1, GridUnitType.Star);
        RequestColumn.MinWidth = horizontal ? 280 : 0;
        SplitterColumn.Width = horizontal ? GridLength.Auto : new GridLength(0);
        ResponseColumn.Width = horizontal ? new GridLength(1, GridUnitType.Star) : new GridLength(0);
        ResponseColumn.MinWidth = horizontal ? 280 : 0;
        ResponseRow.MinHeight = horizontal ? 0 : 120;
        Grid.SetRow(ResponseHost, horizontal ? 2 : 5);
        Grid.SetRowSpan(ResponseHost, horizontal ? 2 : 1);
        Grid.SetColumn(ResponseHost, horizontal ? 2 : 0);
        Grid.SetColumnSpan(ResponseHost, horizontal ? 1 : 3);
        Grid.SetRow(SplitterHost, horizontal ? 2 : 4);
        Grid.SetRowSpan(SplitterHost, horizontal ? 2 : 1);
        Grid.SetColumn(SplitterHost, horizontal ? 1 : 0);
        Grid.SetColumnSpan(SplitterHost, horizontal ? 1 : 3);
        SplitterHost.Height = horizontal ? double.NaN : 5;
        SplitterHost.Width = horizontal ? 5 : double.NaN;
        Splitter.SetVertical(horizontal);
        ResetSplitter();
        UpdateSplitterLine();
    }

    private const double SplitterStep = 16;
    private bool _splitterDragging;

    private double _splitterLast;

    private void OnSplitterPointerPressed(object sender, PointerRoutedEventArgs e)
    {
        if (Splitter.CapturePointer(e.Pointer))
        {
            _splitterDragging = true;
            _splitterLast = Position(e);
            Splitter.Focus(FocusState.Pointer);
            UpdateSplitterLine();
        }
    }

    private void OnSplitterPointerMoved(object sender, PointerRoutedEventArgs e)
    {
        if (_splitterDragging)
        {
            var position = Position(e);
            MoveSplitter(position - _splitterLast);
            _splitterLast = position;
        }
    }

    private double Position(PointerRoutedEventArgs e) => Horizontal ? e.GetCurrentPoint(this).Position.X : e.GetCurrentPoint(this).Position.Y;

    private void OnSplitterPointerReleased(object sender, PointerRoutedEventArgs e)
    {
        _splitterDragging = false;
        Splitter.ReleasePointerCaptures();
        UpdateSplitterLine();
    }

    private void OnSplitterDoubleTapped(object sender, DoubleTappedRoutedEventArgs e) => ResetSplitter();

    private void OnSplitterKeyDown(object sender, KeyRoutedEventArgs e)
    {
        switch (e.Key)
        {
            case Windows.System.VirtualKey.Up when !Horizontal:
            case Windows.System.VirtualKey.Left when Horizontal:
                MoveSplitter(-SplitterStep);
                break;
            case Windows.System.VirtualKey.Down when !Horizontal:
            case Windows.System.VirtualKey.Right when Horizontal:
                MoveSplitter(SplitterStep);
                break;
            case Windows.System.VirtualKey.Home: ResetSplitter(); break;
            default: return;
        }

        e.Handled = true;
    }

    private void OnSplitterPointerEntered(object sender, PointerRoutedEventArgs e) => UpdateSplitterLine(hovered: true);

    private void OnSplitterPointerExited(object sender, PointerRoutedEventArgs e) => UpdateSplitterLine();

    private void OnSplitterFocusChanged(object sender, RoutedEventArgs e) => UpdateSplitterLine();

    private void UpdateSplitterLine(bool hovered = false)
    {
        var active = hovered || _splitterDragging || Splitter.FocusState != FocusState.Unfocused;
        var thickness = _splitterDragging ? 2 : 1;
        SplitterLine.Height = Horizontal ? double.NaN : thickness;
        SplitterLine.Width = Horizontal ? thickness : double.NaN;
        SplitterLine.HorizontalAlignment = Horizontal ? HorizontalAlignment.Center : HorizontalAlignment.Stretch;
        SplitterLine.VerticalAlignment = Horizontal ? VerticalAlignment.Stretch : VerticalAlignment.Center;
        SplitterLine.Fill = BrushMap.Themed(active ? "YaapicAccentFillBrush" : "YaapicBorderSubtleBrush");
    }

    private void MoveSplitter(double delta)
    {
        // The request side switches from a star to a pixel size; the response side keeps the rest.
        if (Horizontal)
        {
            var total = RequestColumn.ActualWidth + ResponseColumn.ActualWidth;
            RequestColumn.Width = new GridLength(Math.Clamp(RequestColumn.ActualWidth + delta, RequestColumn.MinWidth, Math.Max(RequestColumn.MinWidth, total - ResponseColumn.MinWidth)));
            ResponseColumn.Width = new GridLength(1, GridUnitType.Star);
            return;
        }

        var totalHeight = RequestRow.ActualHeight + ResponseRow.ActualHeight;
        var height = Math.Clamp(RequestRow.ActualHeight + delta, RequestRow.MinHeight, Math.Max(RequestRow.MinHeight, totalHeight - ResponseRow.MinHeight));
        RequestRow.Height = new GridLength(height);
        ResponseRow.Height = new GridLength(1, GridUnitType.Star);
    }

    private void ResetSplitter()
    {
        if (Horizontal)
        {
            RequestColumn.Width = new GridLength(1, GridUnitType.Star);
            ResponseColumn.Width = new GridLength(1, GridUnitType.Star);
            RequestRow.Height = new GridLength(1, GridUnitType.Star);
            ResponseRow.Height = new GridLength(0);
            return;
        }

        RequestRow.Height = new GridLength(3, GridUnitType.Star);
        ResponseRow.Height = new GridLength(2, GridUnitType.Star);
    }

    private static Style BadgeStyle(ToggleButton tab) =>
        (Style)Application.Current.Resources[tab.IsChecked == true ? "YaapicCountBadgeActiveTextStyle" : "YaapicCountBadgeTextStyle"];

    private static int IndexOf<T>(IReadOnlyList<T> items, T value)
    {
        for (var i = 0; i < items.Count; i++)
        {
            if (EqualityComparer<T>.Default.Equals(items[i], value))
            {
                return i;
            }
        }

        return 0;
    }
}

/// <summary>A request to open the editor of a variable scope.</summary>
/// <param name="RequestId">The request whose variable was shown.</param>
/// <param name="Scope">The scope to open.</param>
public sealed record VariableScopeOpenRequest(Guid RequestId, Yaapic.Core.Variables.VariableScopeKind Scope);
