using Yaapic.Core.Ai;
using Yaapic.Core.Secrets;
using Yaapic.TestDoubles;

namespace Yaapic.Core.Tests;

public class AiKeyStoreTests
{
    static readonly CancellationToken Ct = CancellationToken.None;

    static async Task<(InMemorySecretVault Vault, AiKeyStore Store)> Unlocked()
    {
        var vault = new InMemorySecretVault();
        await vault.CreateAsync("passphrase", "pw", Ct);
        return (vault, new AiKeyStore(vault));
    }

    [Fact]
    public void For_uses_the_ai_provider_owner_and_the_provider_id()
    {
        var key = AiKeyStore.For(AiProviderKind.OpenAiCompatible);
        Assert.Equal((SecretOwnerKind.AiProvider, Guid.Empty, "openai-compatible"), (key.Kind, key.OwnerId, key.Name));
    }

    [Fact]
    public async Task Set_get_overwrite_and_remove()
    {
        var (_, store) = await Unlocked();
        Assert.False(store.HasKey(AiProviderKind.Anthropic));

        await store.SetAsync(AiProviderKind.Anthropic, "  sk-first  ", Ct);
        Assert.True(store.TryGet(AiProviderKind.Anthropic, out var key));
        Assert.Equal("sk-first", key);

        await store.SetAsync(AiProviderKind.Anthropic, "sk-second", Ct);
        Assert.True(store.TryGet(AiProviderKind.Anthropic, out key));
        Assert.Equal("sk-second", key);

        await store.RemoveAsync(AiProviderKind.Anthropic, Ct);
        Assert.False(store.HasKey(AiProviderKind.Anthropic));
    }

    [Fact]
    public async Task Empty_key_removes()
    {
        var (_, store) = await Unlocked();
        await store.SetAsync(AiProviderKind.Anthropic, "sk-first", Ct);
        await store.SetAsync(AiProviderKind.Anthropic, "   ", Ct);
        Assert.False(store.HasKey(AiProviderKind.Anthropic));
    }

    [Fact]
    public async Task Kinds_are_independent()
    {
        var (_, store) = await Unlocked();
        await store.SetAsync(AiProviderKind.Anthropic, "sk-anthropic", Ct);
        await store.SetAsync(AiProviderKind.OpenAiCompatible, "sk-openai", Ct);
        await store.RemoveAsync(AiProviderKind.Anthropic, Ct);

        Assert.False(store.HasKey(AiProviderKind.Anthropic));
        Assert.True(store.TryGet(AiProviderKind.OpenAiCompatible, out var key));
        Assert.Equal("sk-openai", key);
    }

    [Fact]
    public async Task Locked_vault_reads_nothing_and_writes_throw()
    {
        var (vault, store) = await Unlocked();
        await store.SetAsync(AiProviderKind.Anthropic, "sk-first", Ct);
        vault.Lock();

        Assert.False(store.TryGet(AiProviderKind.Anthropic, out var key));
        Assert.Equal("", key);
        await Assert.ThrowsAsync<VaultException>(() => store.SetAsync(AiProviderKind.Anthropic, "sk-x", Ct));
        await Assert.ThrowsAsync<VaultException>(() => store.RemoveAsync(AiProviderKind.Anthropic, Ct));
    }

    [Fact]
    public async Task Redactor_masks_a_stored_key()
    {
        var (vault, store) = await Unlocked();
        await store.SetAsync(AiProviderKind.Anthropic, "sk-ant-abcdef", Ct);

        var text = new SecretRedactor(vault).Redact("Authorization: sk-ant-abcdef");

        Assert.DoesNotContain("sk-ant-abcdef", text);
        Assert.Equal("Authorization: ••••", text);
    }
}
