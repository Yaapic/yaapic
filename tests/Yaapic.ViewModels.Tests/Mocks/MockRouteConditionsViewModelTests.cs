using Yaapic.Core.Mocks;
using Yaapic.Domain.Mocks;
using Yaapic.Localization;
using Yaapic.TestDoubles;
using Yaapic.UI.Abstractions;
using Yaapic.ViewModels.Mocks;

namespace Yaapic.ViewModels.Tests.Mocks;

public sealed class MockRouteConditionsViewModelTests
{
    private readonly InMemoryMockServerStore _store = new();
    private readonly MockServersViewModel _vm;

    public MockRouteConditionsViewModelTests()
    {
        var service = new MockServerService(_store, new FakeMockHttpHost(), new ManualTimeProvider(DateTimeOffset.UnixEpoch));
        _vm = new MockServersViewModel(service, new FakeDialogService());
    }

    private async Task LoadedAsync(params MockCondition[] conditions)
    {
        var route = MockRoute.Create("r") with { Path = "/r", Conditions = conditions };
        await _store.SaveAsync(MockServerDefinition.Create("a", 4000) with { Routes = [route] }, CancellationToken.None);
        await _vm.LoadAsync();
    }

    private async Task<MockRoute> StoredRouteAsync() => (await _store.ListAsync(CancellationToken.None))[0].Routes[0];

    [Fact]
    public async Task Conditions_are_loaded_and_summarized()
    {
        await LoadedAsync(new MockCondition("header", "X-A", "equals", "1"), new MockCondition("query", "q", "exists", "", false));

        var route = _vm.Routes[0];
        Assert.Equal(2, route.Conditions.Count);
        Assert.True(route.HasConditions);
        Assert.Equal(Strings.MockConditionCount(1), route.ConditionsSummary);
        Assert.False(_vm.IsDirty);
    }

    [Fact]
    public async Task Add_edit_and_delete_mark_dirty_and_save_stores_them_and_revert_restores()
    {
        await LoadedAsync();
        var route = _vm.Routes[0];
        Assert.Equal("", route.ConditionsSummary);

        route.AddConditionCommand.Execute(null);
        Assert.True(_vm.IsDirty);
        route.Conditions[0].Name = "X-Id";
        route.Conditions[0].Value = "7";
        await _vm.SaveCommand.ExecuteAsync(null);

        Assert.Equal([new MockCondition("header", "X-Id", "equals", "7")], (await StoredRouteAsync()).Conditions);
        Assert.False(_vm.IsDirty);

        route.Conditions[0].Value = "8";
        Assert.True(_vm.IsDirty);
        _vm.RevertCommand.Execute(null);
        Assert.Equal("7", _vm.Routes[0].Conditions[0].Value);

        _vm.Routes[0].DeleteConditionCommand.Execute(_vm.Routes[0].Conditions[0]);
        Assert.True(_vm.IsDirty);
        Assert.False(_vm.Routes[0].HasConditions);
        await _vm.SaveCommand.ExecuteAsync(null);
        Assert.Empty((await StoredRouteAsync()).Conditions);
    }

    [Fact]
    public void Value_use_and_name_placeholder_follow_operator_and_source()
    {
        var c = new MockConditionViewModel(new("header", "", "equals", ""));
        Assert.True(c.UsesValue);
        Assert.Equal(Strings.MockConditionNameHeader, c.NamePlaceholder);

        c.Operator = "exists";
        Assert.False(c.UsesValue);
        c.Operator = "missing";
        Assert.False(c.UsesValue);

        c.Source = "query";
        Assert.Equal(Strings.MockConditionNameQuery, c.NamePlaceholder);
        c.Source = "body";
        Assert.Equal(Strings.MockConditionNameBody, c.NamePlaceholder);
        c.Source = "param";
        Assert.Equal(Strings.MockConditionNameParam, c.NamePlaceholder);
    }

    [Fact]
    public void Error_text_is_live_for_a_bad_regex_and_a_bad_path()
    {
        var c = new MockConditionViewModel(new("header", "X", "regex", "("));
        Assert.False(MockConditionRules.TryValidateRegex("(", out var message));
        Assert.Contains(message!, c.ErrorText);

        c.Value = "a+";
        Assert.Equal("", c.ErrorText);

        c.Value = "(";
        c.Enabled = false;
        Assert.Equal("", c.ErrorText);

        c.Enabled = true;
        c.Operator = "equals";
        c.Source = "body";
        c.Name = "a[";
        Assert.Equal(Strings.MockConditionPathError, c.ErrorText);
        c.Name = "user.id";
        Assert.Equal("", c.ErrorText);
    }

    [Fact]
    public async Task Saving_a_bad_regex_shows_the_issue_and_stores_nothing()
    {
        await LoadedAsync(new MockCondition("header", "X", "equals", "1"));
        _store.ResetSaveCount();

        _vm.Routes[0].Conditions[0].Operator = "regex";
        _vm.Routes[0].Conditions[0].Value = "(";
        await _vm.SaveCommand.ExecuteAsync(null);

        Assert.Equal([Strings.MockIssueRouteConditionRegexInvalid], _vm.ValidationErrors);
        Assert.Equal(Strings.MockIssueRouteConditionRegexInvalid, _vm.Routes[0].IssueText);
        Assert.Equal(0, _store.SaveCount);
    }

    [Fact]
    public async Task Duplicate_copies_the_conditions()
    {
        await LoadedAsync(new MockCondition("query", "q", "contains", "x"));

        _vm.DuplicateRouteCommand.Execute(null);

        Assert.Equal(2, _vm.Routes.Count);
        Assert.Equal([new MockCondition("query", "q", "contains", "x")], _vm.Routes[1].ToRoute().Conditions);
    }

    [Fact]
    public async Task An_unknown_operator_round_trips_unchanged()
    {
        await LoadedAsync(new MockCondition("header", "X", "weird", "1"));

        Assert.Equal("weird", _vm.Routes[0].ToRoute().Conditions[0].Operator);
        Assert.False(_vm.IsDirty);
    }
}
