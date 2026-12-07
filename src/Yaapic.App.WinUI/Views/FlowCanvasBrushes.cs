using Microsoft.UI.Xaml.Media;
using Yaapic.App.WinUI.Presentation;

namespace Yaapic.App.WinUI.Views;

/// <summary>The design-token brushes of the flow canvas for one theme.</summary>
internal sealed record FlowCanvasBrushes(
    Brush Background, Brush Dots, Brush Card, Brush Border, Brush Accent, Brush Muted, Brush Ok, Brush Error, Brush Warning,
    Brush OkBackground, Brush ErrorBackground)
{
    public static FlowCanvasBrushes For(bool light) => new(
        BrushMap.Themed("YaapicSurfaceBaseBrush", light),
        BrushMap.Themed("YaapicBorderDefaultBrush", light),
        BrushMap.Themed("YaapicSurfaceRaisedBrush", light),
        BrushMap.Themed("YaapicBorderDefaultBrush", light),
        BrushMap.Themed("YaapicAccentFillBrush", light),
        BrushMap.Themed("YaapicTextSecondaryBrush", light),
        BrushMap.Themed("YaapicSuccessBrush", light),
        BrushMap.Themed("YaapicDangerBrush", light),
        BrushMap.Themed("YaapicWarningBrush", light),
        BrushMap.Themed("YaapicSuccessBackgroundBrush", light),
        BrushMap.Themed("YaapicDangerBackgroundBrush", light));
}
