using Yaapic.Core.Ai;
using Yaapic.Domain.Collections;
using Yaapic.Domain.Http;
using Yaapic.Domain.Scripting;
using Yaapic.ViewModels.Ai;

namespace Yaapic.ViewModels.Tests.Ai;

public sealed class ProposalReviewViewModelTests
{
    private readonly FakeProposalTarget _target = new() { ActiveRequest = HttpRequestDefinition.Create("Active") with { Url = "http://a" } };

    private static RequestProposal Proposal(string url = "http://b/{{host}}") =>
        new(HttpRequestDefinition.Create("New") with { Url = url }, ["note"]);

    [Fact]
    public void Request_lists_fields_notes_and_unknown_variables()
    {
        var vm = new ProposalReviewViewModel(Proposal(), _target);

        Assert.Contains(vm.Fields, f => f.Before == "http://a" && f.After == "http://b/{{host}}" && f.Lines.Count > 0);
        Assert.Equal(["note"], vm.Notes);
        Assert.Contains("host", vm.UnknownVariables);
        _target.VariableNames = ["host"];
        Assert.Equal("", new ProposalReviewViewModel(Proposal(), _target).UnknownVariables);
    }

    [Fact]
    public void Request_opens_as_new_and_closes()
    {
        var vm = new ProposalReviewViewModel(Proposal(), _target);
        var closed = 0;
        vm.CloseRequested += (_, _) => closed++;

        vm.OpenAsNewCommand.Execute(null);

        Assert.Single(_target.Opened);
        Assert.Empty(_target.Replaced);
        Assert.Equal(1, closed);
    }

    [Fact]
    public void Request_applies_to_the_active_draft_keeping_its_id()
    {
        var vm = new ProposalReviewViewModel(Proposal(), _target);

        Assert.True(vm.ApplyToActiveCommand.CanExecute(null));
        vm.ApplyToActiveCommand.Execute(null);

        var applied = Assert.Single(_target.Replaced);
        Assert.Equal(_target.ActiveRequest!.Id, applied.Id);
        Assert.Equal("http://b/{{host}}", applied.Url);
        Assert.Empty(_target.Opened);
    }

    [Fact]
    public void Websocket_active_request_disables_apply()
    {
        _target.ActiveRequest = HttpRequestDefinition.Create("ws", RequestProtocol.WebSocket);
        var vm = new ProposalReviewViewModel(Proposal(), _target);

        Assert.False(vm.ApplyToActiveCommand.CanExecute(null));
        vm.ApplyToActiveCommand.Execute(null);
        Assert.Empty(_target.Replaced);
    }

    [Fact]
    public void Script_replaces_and_appends()
    {
        _target.Scripts[ScriptPhase.PostResponse] = "a();";
        var p = new ScriptProposal(ScriptLanguage.JavaScript, ScriptPhase.PostResponse, "b();", ["warn"]);
        var vm = new ProposalReviewViewModel(p, _target);

        Assert.NotEmpty(vm.DiffLines);
        Assert.Equal(["warn"], vm.Warnings());
        vm.AppendCommand.Execute(null);
        Assert.Equal("a();\n\nb();", _target.Scripts[ScriptPhase.PostResponse]);
        vm.ReplaceCommand.Execute(null);
        Assert.Equal("b();", _target.Scripts[ScriptPhase.PostResponse]);
    }

    [Fact]
    public async Task Documentation_applies_to_the_folder_and_copies()
    {
        var p = new DocumentationProposal("# Docs");
        var noFolder = new ProposalReviewViewModel(p, _target);
        Assert.False(noFolder.ApplyCommand.CanExecute(null));

        _target.TargetFolder = FolderDefinition.Create("F");
        var vm = new ProposalReviewViewModel(p, _target);
        Assert.NotEmpty(vm.DiffLines);
        vm.ApplyCommand.Execute(null);
        await vm.CopyCommand.ExecuteAsync(null);

        Assert.Equal("# Docs", _target.FolderDescription);
        Assert.Equal("# Docs", _target.Clipboard);
    }
}

internal static class ReviewExtensions
{
    public static IReadOnlyList<string> Warnings(this ProposalReviewViewModel vm) => vm.Notes;
}
