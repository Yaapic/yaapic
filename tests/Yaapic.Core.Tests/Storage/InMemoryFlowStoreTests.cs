using Yaapic.Domain.Flows;
using Yaapic.TestDoubles;

namespace Yaapic.Core.Tests.Storage;

public sealed class InMemoryFlowStoreTests
{
    [Fact]
    public async Task SaveReplacesByIdListIsSortedAndDeleteIsNoOpForUnknownId()
    {
        var store = new InMemoryFlowStore();
        var b = FlowDefinition.Create("b");
        await store.SaveAsync(b, CancellationToken.None);
        await store.SaveAsync(FlowDefinition.Create("A"), CancellationToken.None);
        await store.SaveAsync(b with { Name = "c" }, CancellationToken.None);
        await store.DeleteAsync(Guid.NewGuid(), CancellationToken.None);

        var list = await store.ListAsync(CancellationToken.None);
        Assert.Equal(["A", "c"], list.Flows.Select(f => f.Name));

        await store.DeleteAsync(b.Id, CancellationToken.None);
        Assert.Single((await store.ListAsync(CancellationToken.None)).Flows);
    }
}
