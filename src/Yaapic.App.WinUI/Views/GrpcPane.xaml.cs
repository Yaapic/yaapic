using System.ComponentModel;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Yaapic.Domain.Http;
using Yaapic.Localization;
using Yaapic.ViewModels.Protocols;

namespace Yaapic.App.WinUI.Views;

/// <summary>The sections of the <see cref="GrpcPane"/>.</summary>
public enum GrpcPaneSection
{
    /// <summary>The request message composer.</summary>
    Message,

    /// <summary>The service definition source (reflection or <c>.proto</c> files).</summary>
    Service,
}

/// <summary>The request side of a gRPC request: the message composer and the service definition source.</summary>
public sealed partial class GrpcPane : UserControl
{
    private bool _syncing;

    /// <summary>Initializes the pane.</summary>
    /// <param name="viewModel">The session of the request.</param>
    public GrpcPane(GrpcSessionViewModel viewModel)
    {
        ViewModel = viewModel;
        InitializeComponent();
        SyncFields();
        viewModel.PropertyChanged += OnViewModelChanged;
        Unloaded += (_, _) => viewModel.PropertyChanged -= OnViewModelChanged;
    }

    /// <summary>Gets the session the pane edits.</summary>
    public GrpcSessionViewModel ViewModel { get; }

    /// <summary>Shows one section of the pane.</summary>
    /// <param name="section">The section to show.</param>
    public void ShowSection(GrpcPaneSection section)
    {
        MessageSection.Visibility = section == GrpcPaneSection.Message ? Visibility.Visible : Visibility.Collapsed;
        ServiceSection.Visibility = section == GrpcPaneSection.Service ? Visibility.Visible : Visibility.Collapsed;
    }

    private void OnViewModelChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(GrpcSessionViewModel.Source) or nameof(GrpcSessionViewModel.Schema))
        {
            SyncFields();
        }
    }

    private void SyncFields()
    {
        _syncing = true;
        ReflectionRadio.IsChecked = ViewModel.Source == GrpcSchemaSource.Reflection;
        FilesRadio.IsChecked = ViewModel.Source == GrpcSchemaSource.Files;
        _syncing = false;
        FilesPanel.Visibility = ViewModel.Source == GrpcSchemaSource.Files ? Visibility.Visible : Visibility.Collapsed;
        LoadButton.Content = ViewModel.Schema is null ? Strings.GrpcLoadSchema : Strings.GrpcReload;
    }

    private void OnSourceChecked(object sender, RoutedEventArgs e)
    {
        if (!_syncing)
        {
            ViewModel.Source = ReferenceEquals(sender, FilesRadio) ? GrpcSchemaSource.Files : GrpcSchemaSource.Reflection;
        }
    }

    private void OnRemoveProto(object sender, RoutedEventArgs e)
    {
        if (((FrameworkElement)sender).Tag is string path)
        {
            ViewModel.RemoveProtoFileCommand.Execute(path);
        }
    }

    private void OnRemoveImportPath(object sender, RoutedEventArgs e)
    {
        if (((FrameworkElement)sender).Tag is string path)
        {
            ViewModel.RemoveImportPathCommand.Execute(path);
        }
    }
}
