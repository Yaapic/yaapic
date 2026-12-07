using Yaapic.Domain.Flows;
using Yaapic.Localization;
using Yaapic.ViewModels.Flows;

namespace Yaapic.ViewModels.Tests.Flows;

// The language is process-wide: this class shares the collection of the localizer tests so it never runs beside them.
[Collection("Localizer")]
public sealed class FlowSubFlowFrenchTests : IDisposable
{
    public void Dispose() => Localizer.Use(UiLanguage.English);

    [Fact]
    public void The_unmapped_choice_and_headers_are_french()
    {
        Localizer.Use(UiLanguage.French);
        var input = new FlowInput("user", "alice");
        var row = new FlowInputMappingViewModel("user", input, null, _ => { }, _ => { });
        var required = new FlowInputMappingViewModel("password", new FlowInput("password", null), null, _ => { }, _ => { });

        Assert.Equal("Par défaut : alice", row.SourceChoices[0].Text);
        Assert.Equal("Non associé", required.SourceChoices[0].Text);
        Assert.Equal("Entrées (2)", Strings.FlowsInspectorInputsCount(2));
        Assert.Equal("Sorties (1)", Strings.FlowsInspectorOutputsCount(1));
    }
}
