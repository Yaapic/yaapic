using Yaapic.Core.Ai;
using Yaapic.ViewModels.Ai;

namespace Yaapic.ViewModels.Tests.Ai;

public sealed class AiOutboundPreviewViewModelTests
{
    private static AiOutboundPreview Preview() => new(
        AiProviderKind.Anthropic, "api.example.com", "m1", "system", [new AiMessage(AiRole.User, "earlier")], "question",
        [new AiContextPart(AiContextKind.Request, "Request", "GET http://a", 0), new AiContextPart(AiContextKind.Response, "Response", "body secret-masked", 3)],
        new HashSet<int>());

    [Fact]
    public void Shows_header_parts_and_summary()
    {
        var vm = new AiOutboundPreviewViewModel(Preview());

        Assert.Contains("api.example.com", vm.HeaderText);
        Assert.Equal(2, vm.Parts.Count);
        Assert.All(vm.Parts, p => Assert.True(p.IsIncluded));
        Assert.Contains("3", vm.SummaryText);
        Assert.NotEqual("", vm.HistoryCountText);
    }

    [Fact]
    public void Unticking_a_part_updates_the_summary_and_the_result()
    {
        var vm = new AiOutboundPreviewViewModel(Preview());
        var before = vm.SummaryText;

        vm.Parts[1].IsIncluded = false;

        Assert.NotEqual(before, vm.SummaryText);
        Assert.Equal(0, vm.Result.Redactions);
        Assert.DoesNotContain("body secret-masked", vm.Result.ComposeUserMessage());
        vm.Parts[1].IsIncluded = true;
        Assert.Equal(before, vm.SummaryText);
    }

    [Fact]
    public void Send_returns_the_result_and_cancel_returns_null()
    {
        var vm = new AiOutboundPreviewViewModel(Preview());
        vm.Parts[0].IsIncluded = false;
        vm.SendCommand.Execute(null);
        Assert.Equal(vm.Result, vm.Outcome);
        Assert.Contains(0, vm.Outcome!.Excluded);

        vm.CancelCommand.Execute(null);
        Assert.Null(vm.Outcome);
    }
}
