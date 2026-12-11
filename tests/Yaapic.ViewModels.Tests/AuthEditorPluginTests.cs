using Yaapic.Core.Plugins;
using Yaapic.Core.Plugins.Manifest;
using Yaapic.Domain.Http;
using Yaapic.Localization;
using Yaapic.TestDoubles;
using Yaapic.ViewModels.Requests;

namespace Yaapic.ViewModels.Tests;

public sealed class AuthEditorPluginTests
{
    private static readonly AuthMethodContribution Hmac = new("hmac", "HMAC", "sign",
    [
        new("key", "Key id", PluginFieldKind.Text, "default-key", []),
        new("secret", "Secret", PluginFieldKind.Secret, "", []),
        new("mode", "Mode", PluginFieldKind.Choice, "", ["a", "b"]),
    ]);

    private readonly FakePluginContributions _plugins = new() { AuthMethods = [new("acme", "Acme", Hmac)] };
    private readonly AuthEditorViewModel _vm;
    private int _changes;

    public AuthEditorPluginTests()
    {
        Localizer.Use(UiLanguage.English);
        _vm = new AuthEditorViewModel(_plugins);
        _vm.Changed += (_, _) => _changes++;
    }

    private static RequestAuth Saved(params KeyValueEntry[] fields) =>
        RequestAuth.None with { Kind = AuthKind.Plugin, Plugin = new PluginAuthSettings("acme", "hmac", fields) };

    [Fact]
    public void Choices_list_built_ins_then_plugin_methods_and_refresh_on_change()
    {
        Assert.Equal(AuthEditorViewModel.Kinds.Count + 1, _vm.Choices.Count);
        Assert.Equal("HMAC (Acme)", _vm.Choices[^1].Text);
        Assert.True(_vm.Choices[^1].IsPlugin);
        Assert.False(_vm.Choices[0].IsPlugin);

        _plugins.AuthMethods = [];
        _plugins.Raise();

        Assert.Equal(AuthEditorViewModel.Kinds.Count, _vm.Choices.Count);
        Assert.Equal(0, _changes);
    }

    [Fact]
    public void Choosing_a_method_creates_the_fields_with_defaults_and_marks_dirty()
    {
        _vm.SelectedChoice = _vm.Choices[^1];

        Assert.Equal(AuthKind.Plugin, _vm.Kind);
        Assert.Equal(["default-key", "", "a"], _vm.Plugin!.Fields.Select(f => f.Value));
        Assert.True(_changes > 0);
        Assert.Same(_vm.Choices[^1], _vm.SelectedChoice);
    }

    [Fact]
    public void Switching_away_and_back_restores_the_typed_values()
    {
        _vm.SelectedChoice = _vm.Choices[^1];
        _vm.Plugin!.Fields[0].Value = "typed";
        _vm.Kind = AuthKind.Bearer;
        Assert.Null(_vm.Plugin);

        _vm.SelectedChoice = _vm.Choices[^1];

        Assert.Equal("typed", _vm.Plugin!.Fields[0].Value);
    }

    [Fact]
    public void Values_round_trip_and_unknown_saved_fields_are_kept()
    {
        var auth = Saved(new KeyValueEntry("secret", "s"), new("old", "x"), new("key", "k"));
        _vm.Load(auth);

        Assert.Equal(["key", "secret", "mode"], _vm.Plugin!.Fields.Select(f => f.Name));
        Assert.Equal(["k", "s", "a"], _vm.Plugin.Fields.Select(f => f.Value));
        Assert.Equal(0, _changes);
        Assert.Equal(
            new KeyValueEntry[] { new("key", "k"), new("secret", "s"), new("mode", "a"), new("old", "x") },
            _vm.ToAuth().Plugin!.Fields);
    }

    [Fact]
    public void Unchanged_plugin_auth_is_equal_to_the_loaded_one()
    {
        var auth = Saved(new KeyValueEntry("key", "k"), new("secret", "s"), new("mode", "b"));
        _vm.Load(auth);

        Assert.Equal(auth, _vm.ToAuth());
    }

    [Fact]
    public void Editing_a_field_marks_dirty()
    {
        _vm.Load(Saved(new KeyValueEntry("key", "k")));

        _vm.Plugin!.Fields[0].Value = "z";

        Assert.Equal(1, _changes);
        Assert.Equal("z", _vm.ToAuth().Plugin!.Fields[0].Value);
    }

    [Fact]
    public void Unavailable_plugin_selects_a_placeholder_and_keeps_the_values()
    {
        _plugins.AuthMethods = [];
        _vm.Load(Saved(new KeyValueEntry("key", "k"), new("token", "t")));

        Assert.False(_vm.Plugin!.IsAvailable);
        Assert.Equal("The plugin acme that signs this request is not installed or not enabled.", _vm.Plugin.UnavailableText);
        Assert.Equal("Unavailable: acme/hmac", _vm.SelectedChoice!.Text);
        Assert.Equal(["key", "token"], _vm.Plugin.Fields.Select(f => f.Label));

        _vm.Plugin.Fields[1].Value = "u";

        Assert.Equal(new KeyValueEntry[] { new("key", "k"), new("token", "u") }, _vm.ToAuth().Plugin!.Fields);
    }

    [Fact]
    public void Secret_fields_toggle_their_reveal()
    {
        _vm.SelectedChoice = _vm.Choices[^1];
        var secret = _vm.Plugin!.Fields[1];

        Assert.True(secret.IsSecret);
        Assert.False(secret.IsRevealed);
        Assert.Equal("Reveal", secret.RevealText);
        secret.RevealCommand.Execute(null);
        Assert.True(secret.IsRevealed);
        Assert.Equal("Hide", secret.RevealText);
    }

    [Fact]
    public void A_choice_field_only_accepts_its_choices()
    {
        _vm.SelectedChoice = _vm.Choices[^1];
        var mode = _vm.Plugin!.Fields[2];

        Assert.True(mode.IsChoice);
        mode.Value = "zzz";
        Assert.Equal("a", mode.Value);
        mode.Value = "b";
        Assert.Equal("b", mode.Value);
    }

    [Fact]
    public void Disabling_the_plugin_while_its_form_is_open_marks_it_unavailable_and_keeps_the_values()
    {
        _vm.SelectedChoice = _vm.Choices[^1];
        _vm.Plugin!.Fields[0].Value = "typed";

        _plugins.AuthMethods = [];
        _plugins.Raise();

        Assert.False(_vm.Plugin!.IsAvailable);
        Assert.NotEmpty(_vm.Plugin.UnavailableText);
        Assert.True(_vm.SelectedChoice!.IsUnavailable);
        Assert.Contains(_vm.Plugin.Fields, f => f.Name == "key" && f.Value == "typed");
        Assert.Contains(_vm.ToAuth().Plugin!.Fields, f => f.Key == "key" && f.Value == "typed");
    }
}
