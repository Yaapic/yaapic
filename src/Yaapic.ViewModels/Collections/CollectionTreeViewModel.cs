using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Yaapic.Core.Storage;
using Yaapic.Domain.Collections;
using Yaapic.Domain.Http;
using Yaapic.Localization;
using Yaapic.UI.Abstractions;
using Yaapic.ViewModels.Protocols;
using Yaapic.ViewModels.Tabs;
using Yaapic.ViewModels.Vault;

namespace Yaapic.ViewModels.Collections;

/// <summary>The sidebar tree of collections, folders and requests: load, expand, filter and open.</summary>
public sealed partial class CollectionTreeViewModel : ObservableObject
{
    private readonly ICollectionStore _collections;
    private readonly TabsViewModel _tabs;
    private readonly HashSet<Guid> _expanded = [];
    private IReadOnlyList<CollectionNode> _tree = [];
    private bool _applying;

    [ObservableProperty]
    private string _filterText = "";

    [ObservableProperty]
    private bool _isEmpty = true;

    [ObservableProperty]
    private string? _lastError;

    [ObservableProperty]
    private FolderSettingsViewModel? _settingsEditor;

    private readonly IVaultStateSource? _vaultState;

    /// <summary>Creates the tree.</summary>
    /// <param name="collections">Where the tree is loaded from.</param>
    /// <param name="requests">Where requests are saved; used by the request commands.</param>
    /// <param name="tabs">The open tabs; a save there refreshes this tree and requests open in it.</param>
    /// <param name="dialogs">Asks the user to confirm deletions; used by the folder and request commands.</param>
    /// <param name="vaultState">The vault state, handed to the settings editors so secret rows follow it.</param>
    public CollectionTreeViewModel(ICollectionStore collections, IRequestStore requests, TabsViewModel tabs, IDialogService dialogs, IVaultStateSource? vaultState = null)
    {
        ArgumentNullException.ThrowIfNull(collections);
        ArgumentNullException.ThrowIfNull(requests);
        ArgumentNullException.ThrowIfNull(tabs);
        ArgumentNullException.ThrowIfNull(dialogs);
        _collections = collections;
        Requests = requests;
        _tabs = tabs;
        Dialogs = dialogs;
        _vaultState = vaultState;
        tabs.RequestSaved += (_, _) => _ = RefreshAsync();
    }

    /// <summary>Occurs after the tree was reloaded from the store.</summary>
    public event EventHandler? Refreshed;

    /// <summary>Gets the nodes matching <see cref="FilterText"/>, in store order.</summary>
    public ObservableCollection<CollectionNodeViewModel> Roots { get; } = [];

    internal IRequestStore Requests { get; }

    internal IDialogService Dialogs { get; }

    /// <summary>Reloads the tree from the store, keeping the expansion of folders that still exist, and applies the filter.</summary>
    /// <returns>A task that completes when the tree is up to date.</returns>
    public async Task RefreshAsync()
    {
        try
        {
            _tree = await _collections.LoadTreeAsync(CancellationToken.None);
            LastError = null;
        }
        catch (StorageException ex)
        {
            LastError = ex.Message;
            return;
        }

        IsEmpty = _tree.Count == 0;
        _expanded.IntersectWith(CollectionNode.Flatten(_tree).Where(static n => n.Kind == CollectionNodeKind.Folder).Select(static n => n.Id));
        ApplyFilter();
        Refreshed?.Invoke(this, EventArgs.Empty);
    }

    partial void OnFilterTextChanged(string value) => ApplyFilter();

    [RelayCommand]
    private void Open(CollectionNodeViewModel node)
    {
        ArgumentNullException.ThrowIfNull(node);
        if (node.IsFolder)
            node.IsExpanded = !node.IsExpanded;
        else
            _tabs.Open(node.Node.Request!);
    }

    [RelayCommand]
    private async Task NewCollectionAsync()
    {
        if (await PromptNameAsync(Strings.CollectionsNewCollection, Strings.CollectionsNewCollectionName) is not { } name) return;
        await RunAsync(() => _collections.SaveFolderAsync(FolderDefinition.Create(name), null, CancellationToken.None));
    }

    [RelayCommand]
    private async Task NewFolderAsync(CollectionNodeViewModel parent)
    {
        ArgumentNullException.ThrowIfNull(parent);
        if (!parent.IsFolder || await PromptNameAsync(Strings.CollectionsNewFolder, Strings.CollectionsNewFolderName) is not { } name) return;
        await RunAsync(() => _collections.SaveFolderAsync(FolderDefinition.Create(name), parent.Id, CancellationToken.None),
            () => _expanded.Add(parent.Id));
    }

    [RelayCommand]
    private async Task RenameFolderAsync(CollectionNodeViewModel folder)
    {
        ArgumentNullException.ThrowIfNull(folder);
        if (!folder.IsFolder || await PromptNameAsync(Strings.CommonRename, folder.Name) is not { } name || name == folder.Name) return;
        await RunAsync(() => _collections.SaveFolderAsync(folder.Node.Folder! with { Name = name }, null, CancellationToken.None));
    }

    [RelayCommand]
    private void EditSettings(CollectionNodeViewModel folder)
    {
        ArgumentNullException.ThrowIfNull(folder);
        if (!folder.IsFolder) return;
        SettingsEditor = NewSettingsEditor(folder.Node.Folder!, folder.IsCollection, folder.Node);
    }

    /// <summary>Opens the settings editor of the collection that contains a request.</summary>
    /// <param name="requestId">The request identifier.</param>
    /// <returns><see langword="true"/> when the request belongs to a collection and its editor was opened.</returns>
    public bool OpenCollectionSettings(Guid requestId)
    {
        var root = _tree.FirstOrDefault(r => r.Kind == CollectionNodeKind.Folder && r.Descendants().Any(n => n.Id == requestId && n.Kind == CollectionNodeKind.Request));
        if (root?.Folder is not { } folder)
        {
            return false;
        }

        SettingsEditor = NewSettingsEditor(folder, true, root);
        return true;
    }

    /// <summary>Gets or sets the AI assistant entry points given to the folder settings editors; <see langword="null"/> hides the AI action.</summary>
    public Ai.AssistantEntryPoints? Assistant { get; set; }

    private FolderSettingsViewModel NewSettingsEditor(FolderDefinition folder, bool isCollection, CollectionNode node)
    {
        var editor = new FolderSettingsViewModel(folder, isCollection, _collections, _vaultState)
        {
            Children = [.. node.Descendants().Where(n => n.Request is not null).Select(n => n.Request!)],
            Assistant = Assistant,
        };
        editor.Saved += (_, _) => _ = RefreshAsync();
        return editor;
    }

    /// <summary>Opens the saved request with the given id in a tab.</summary>
    /// <param name="id">The request identifier; an id that is not in the loaded tree is ignored.</param>
    public void OpenRequest(Guid id)
    {
        var node = CollectionNode.Flatten(_tree).FirstOrDefault(n => n.Kind == CollectionNodeKind.Request && n.Id == id);
        if (node?.Request is { } request)
        {
            _tabs.Open(request);
        }
    }

    internal IReadOnlyList<CollectionNode> Tree => _tree;

    [RelayCommand]
    private void CloseSettings() => SettingsEditor = null;

    /// <summary>Gets the variables of the collection (top-level folder) that contains a request.</summary>
    /// <param name="requestId">The request identifier.</param>
    /// <returns>The saved variables of the collection in the loaded tree; empty for an unfiled or unknown request. Unsaved edits are not included.</returns>
    public IReadOnlyList<KeyValueEntry> FindCollectionVariables(Guid requestId) => FindCollection(requestId)?.Variables ?? [];

    /// <summary>Gets the collection (top-level folder) that contains a request.</summary>
    /// <param name="requestId">The request identifier.</param>
    /// <returns>The saved collection in the loaded tree; <see langword="null"/> for an unfiled or unknown request.</returns>
    public FolderDefinition? FindCollection(Guid requestId) => FindCollectionNode(requestId)?.Folder;

    /// <summary>Gets the collection node (top-level folder with its children) that contains a request.</summary>
    /// <param name="requestId">The request identifier.</param>
    /// <returns>The node in the loaded tree; <see langword="null"/> for an unfiled or unknown request.</returns>
    public CollectionNode? FindCollectionNode(Guid requestId) =>
        _tree.FirstOrDefault(root => root.Kind == CollectionNodeKind.Folder && root.Descendants().Any(n => n.Id == requestId && n.Kind == CollectionNodeKind.Request));

    /// <summary>Gets the folders that contain a request, outermost (the collection) first.</summary>
    /// <param name="requestId">The request identifier.</param>
    /// <returns>The saved folders in the loaded tree; empty for an unfiled or unknown request.</returns>
    public IReadOnlyList<FolderDefinition> FindFolderPath(Guid requestId)
    {
        foreach (var root in _tree)
        {
            if (FindPath(root, requestId) is { } path) return path;
        }

        return [];
    }

    private static List<FolderDefinition>? FindPath(CollectionNode node, Guid requestId)
    {
        if (node.Kind != CollectionNodeKind.Folder) return null;
        if (node.Children.Any(c => c.Kind == CollectionNodeKind.Request && c.Id == requestId)) return [node.Folder!];
        foreach (var child in node.Children)
        {
            if (FindPath(child, requestId) is not { } path) continue;
            path.Insert(0, node.Folder!);
            return path;
        }

        return null;
    }

    /// <summary>Gets the store the collections are saved to, for view models that edit a collection outside the tree.</summary>
    internal ICollectionStore Store => _collections;

    [RelayCommand]
    private async Task DeleteFolderAsync(CollectionNodeViewModel folder)
    {
        ArgumentNullException.ThrowIfNull(folder);
        if (!folder.IsFolder) return;
        var requests = folder.Node.Descendants().Where(static n => n.Kind == CollectionNodeKind.Request).Select(static n => n.Id).ToList();
        var label = requests.Count == 0 ? folder.Name : Strings.CollectionsFolderAndRequests(folder.Name, requests.Count);
        if (!await Dialogs.ConfirmDeleteAsync(label)) return;
        foreach (var id in requests)
            _tabs.CloseWithoutPrompt(id);
        await RunAsync(() => _collections.DeleteFolderAsync(folder.Id, CancellationToken.None));
    }

    [RelayCommand]
    private async Task NewRequestAsync(CollectionNodeViewModel? parent)
    {
        var folderId = parent is { IsFolder: true } ? parent.Id : (Guid?)null;
        var definition = HttpRequestDefinition.Create(Strings.RequestNewName);
        await RunAsync(
            async () =>
            {
                await Requests.SaveAsync(definition, CancellationToken.None);
                if (folderId is { } id) await _collections.MoveAsync(definition.Id, id, CancellationToken.None);
            },
            () =>
            {
                if (folderId is { } id) _expanded.Add(id);
                _tabs.Open(definition);
            });
    }

    [RelayCommand]
    private async Task NewRequestOfKindAsync(NewRequestArgs args)
    {
        ArgumentNullException.ThrowIfNull(args);
        if (await PromptNameAsync(NewRequestFactory.Title(args.Kind), Strings.RequestNewName) is not { } name) return;
        var folderId = args.Parent is { IsFolder: true } ? args.Parent.Id : (Guid?)null;
        var definition = NewRequestFactory.Create(args.Kind, name);
        await RunAsync(
            async () =>
            {
                await Requests.SaveAsync(definition, CancellationToken.None);
                if (folderId is { } id) await _collections.MoveAsync(definition.Id, id, CancellationToken.None);
            },
            () =>
            {
                if (folderId is { } id) _expanded.Add(id);
                _tabs.Open(definition);
            });
    }

    [RelayCommand]
    private async Task RenameRequestAsync(CollectionNodeViewModel node)
    {
        ArgumentNullException.ThrowIfNull(node);
        if (node.IsFolder || await PromptNameAsync(Strings.CommonRename, node.Name) is not { } name || name == node.Name) return;
        if (_tabs.Tabs.FirstOrDefault(t => t.Id == node.Id) is { } tab)
        {
            var wasClean = !tab.IsDirty;
            tab.Name = name;
            // A dirty tab keeps the new name unsaved; the user saves it with the rest of their edits.
            if (wasClean && !await _tabs.SaveAsync(tab))
            {
                LastError = _tabs.LastError;
                return;
            }

            await RefreshAsync();
            return;
        }

        await RunAsync(() => Requests.SaveAsync(node.Node.Request! with { Name = name }, CancellationToken.None));
    }

    [RelayCommand]
    private async Task DuplicateRequestAsync(CollectionNodeViewModel node)
    {
        ArgumentNullException.ThrowIfNull(node);
        if (node.IsFolder) return;
        var copy = node.Node.Request! with { Id = Guid.NewGuid(), Name = Strings.CommonCopyName(node.Name) };
        var folderId = node.Parent?.Id;
        await RunAsync(
            async () =>
            {
                await Requests.SaveAsync(copy, CancellationToken.None);
                if (folderId is { } id) await _collections.MoveAsync(copy.Id, id, CancellationToken.None);
            },
            () => _tabs.Open(copy));
    }

    [RelayCommand]
    private async Task DeleteRequestAsync(CollectionNodeViewModel node)
    {
        ArgumentNullException.ThrowIfNull(node);
        if (node.IsFolder || !await Dialogs.ConfirmDeleteAsync(node.Name)) return;
        _tabs.CloseWithoutPrompt(node.Id);
        await RunAsync(() => Requests.DeleteAsync(node.Id, CancellationToken.None));
    }

    /// <summary>Lists where <paramref name="node"/> can be moved: the top level, then every folder in tree order.</summary>
    /// <param name="node">The folder or request to move.</param>
    /// <returns>The targets, excluding the current parent and, for a folder, itself and its descendants.</returns>
    public IReadOnlyList<FolderOption> GetMoveTargets(CollectionNodeViewModel node)
    {
        ArgumentNullException.ThrowIfNull(node);
        List<FolderOption> options = [];
        if (node.Parent is not null) options.Add(new FolderOption(null, Strings.CollectionsTopLevel));
        AddTargets(_tree, "", node, options);
        return options;
    }

    [RelayCommand]
    private async Task MoveAsync(MoveRequest move)
    {
        ArgumentNullException.ThrowIfNull(move);
        await RunAsync(
            () => _collections.MoveAsync(move.Node.Id, move.Target.Id, CancellationToken.None),
            () =>
            {
                if (move.Target.Id is { } id) _expanded.Add(id);
            });
    }

    private static void AddTargets(IEnumerable<CollectionNode> nodes, string prefix, CollectionNodeViewModel moved, List<FolderOption> options)
    {
        foreach (var folder in nodes.Where(static n => n.Kind == CollectionNodeKind.Folder))
        {
            if (moved.IsFolder && folder.Id == moved.Id) continue;
            var path = prefix.Length == 0 ? folder.Name : $"{prefix} / {folder.Name}";
            if (folder.Id != moved.Parent?.Id) options.Add(new FolderOption(folder.Id, path));
            AddTargets(folder.Children, path, moved, options);
        }
    }

    // A blank answer counts as a cancel.
    private async Task<string?> PromptNameAsync(string title, string initial) =>
        (await Dialogs.PromptTextAsync(title, Strings.CommonName, initial))?.Trim() is { Length: > 0 } name ? name : null;

    private async Task RunAsync(Func<Task> action, Action? onSuccess = null)
    {
        try
        {
            await action();
        }
        catch (StorageException ex)
        {
            LastError = ex.Message;
            return;
        }

        onSuccess?.Invoke();
        await RefreshAsync();
    }

    private void ApplyFilter()
    {
        var filter = FilterText.Trim();
        _applying = true;
        try
        {
            Roots.Clear();
            foreach (var node in _tree)
                if (Build(node, null, filter, false) is { } vm)
                    Roots.Add(vm);
        }
        finally
        {
            _applying = false;
        }
    }

    private CollectionNodeViewModel? Build(CollectionNode node, CollectionNodeViewModel? parent, string filter, bool showAll)
    {
        var self = filter.Length == 0 || node.Name.Contains(filter, StringComparison.OrdinalIgnoreCase)
            || (node.Request is { } r && r.Url.Contains(filter, StringComparison.OrdinalIgnoreCase));
        var vm = new CollectionNodeViewModel(node, parent);
        var childrenShown = showAll || (self && node.Kind == CollectionNodeKind.Folder);
        foreach (var child in node.Children)
            if (Build(child, vm, filter, childrenShown) is { } c)
                vm.Children.Add(c);

        if (!showAll && !self && vm.Children.Count == 0)
            return null;

        vm.IsExpanded = node.Kind == CollectionNodeKind.Folder && (filter.Length == 0 ? _expanded.Contains(node.Id) : vm.Children.Count > 0);
        vm.ExpansionChanged = OnExpansionChanged;
        return vm;
    }

    private void OnExpansionChanged(CollectionNodeViewModel node)
    {
        if (_applying) return;
        if (node.IsExpanded) _expanded.Add(node.Id);
        else _expanded.Remove(node.Id);
    }
}
