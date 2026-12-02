using System.ComponentModel;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Yaapic.App.WinUI.Presentation;
using Yaapic.Domain.Http;
using Yaapic.ViewModels.Protocols;

namespace Yaapic.App.WinUI.Views;

/// <summary>The sections of the <see cref="MqttPane"/>.</summary>
public enum MqttPaneSection
{
    /// <summary>The publish composer.</summary>
    Publish,

    /// <summary>The subscriptions table.</summary>
    Subscriptions,

    /// <summary>The connection options.</summary>
    Connection,
}

/// <summary>The request side of an MQTT request: publish composer, subscriptions and connection options.</summary>
public sealed partial class MqttPane : UserControl
{
    private bool _syncing;

    /// <summary>Initializes the pane.</summary>
    /// <param name="viewModel">The session of the request.</param>
    public MqttPane(MqttSessionViewModel viewModel)
    {
        ViewModel = viewModel;
        InitializeComponent();
        FormatBox.ItemsSource = ListMap.MessageFormats(WebSocketSessionViewModel.MessageFormats);
        VersionBox.ItemsSource = ListMap.Lines(MqttSessionViewModel.Versions);
        SyncFields();
        viewModel.PropertyChanged += OnViewModelChanged;
        Unloaded += (_, _) => viewModel.PropertyChanged -= OnViewModelChanged;
    }

    /// <summary>Gets the session the pane edits.</summary>
    public MqttSessionViewModel ViewModel { get; }

    /// <summary>Shows one section of the pane.</summary>
    /// <param name="section">The section to show.</param>
    public void ShowSection(MqttPaneSection section)
    {
        PublishSection.Visibility = section == MqttPaneSection.Publish ? Visibility.Visible : Visibility.Collapsed;
        SubscriptionsSection.Visibility = section == MqttPaneSection.Subscriptions ? Visibility.Visible : Visibility.Collapsed;
        ConnectionSection.Visibility = section == MqttPaneSection.Connection ? Visibility.Visible : Visibility.Collapsed;
    }

    private void OnViewModelChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(MqttSessionViewModel.PayloadFormat) or nameof(MqttSessionViewModel.Version)
            or nameof(MqttSessionViewModel.KeepAliveSeconds))
        {
            SyncFields();
        }
    }

    private void SyncFields()
    {
        _syncing = true;
        FormatBox.SelectedIndex = WebSocketSessionViewModel.MessageFormats.ToList().FindIndex(o => o.Format == ViewModel.PayloadFormat);
        VersionBox.SelectedItem = ViewModel.Version;
        KeepAliveBox.Value = ViewModel.KeepAliveSeconds;
        _syncing = false;
        PayloadEditor.EditorLanguage = ViewModel.PayloadFormat == MessageFormat.Json ? "json" : "text";
    }

    private void OnFormatChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_syncing && FormatBox.SelectedItem is MessageFormatOption option)
        {
            ViewModel.PayloadFormat = option.Format;
        }
    }

    private void OnVersionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_syncing && VersionBox.SelectedItem is string version)
        {
            ViewModel.Version = version;
        }
    }

    private void OnKeepAliveChanged(NumberBox sender, NumberBoxValueChangedEventArgs args)
    {
        if (!_syncing && !double.IsNaN(args.NewValue))
        {
            ViewModel.KeepAliveSeconds = (int)args.NewValue;
        }
    }

    // Leaving the topic or QoS field applies the row to the broker (the session ignores it while disconnected).
    private void OnRowLostFocus(object sender, RoutedEventArgs e)
    {
        if (((FrameworkElement)sender).Tag is MqttSubscriptionRowViewModel row)
        {
            ViewModel.CommitSubscriptionCommand.Execute(row);
        }
    }

    private void OnRemoveRow(object sender, RoutedEventArgs e)
    {
        if (((FrameworkElement)sender).Tag is MqttSubscriptionRowViewModel row)
        {
            ViewModel.RemoveSubscriptionCommand.Execute(row);
        }
    }
}
