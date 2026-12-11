using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using Yaapic.Core.Import;
using Yaapic.Core.Runner;
using Yaapic.Domain.Http;
using Yaapic.Domain.Monitors;
using Yaapic.ViewModels.Console;
using Yaapic.ViewModels.Responses;
using Yaapic.ViewModels.Shell;
using Yaapic.ViewModels.Tools;

namespace Yaapic.App.WinUI.Presentation;

/// <summary>Maps domain values to the generated <c>Yaapic*</c> brushes; used through <c>x:Bind</c> function binding.</summary>
public static class BrushMap
{
    /// <summary>Gets the brush that colors an HTTP method label.</summary>
    /// <param name="method">The HTTP method.</param>
    /// <returns>The method brush from the application resources.</returns>
    public static Brush Method(HttpMethodKind method) => Method(method, IsLight);

    /// <summary>Gets the brush that colors an HTTP method label in a given theme.</summary>
    /// <param name="method">The HTTP method.</param>
    /// <param name="light">Whether the element shows the light theme.</param>
    /// <returns>The method brush of that theme.</returns>
    public static Brush Method(HttpMethodKind method, bool light) => Get(method switch
    {
        HttpMethodKind.Get => "YaapicMethodGetBrush",
        HttpMethodKind.Post => "YaapicMethodPostBrush",
        HttpMethodKind.Put => "YaapicMethodPutBrush",
        HttpMethodKind.Patch => "YaapicMethodPatchBrush",
        HttpMethodKind.Delete => "YaapicMethodDeleteBrush",
        HttpMethodKind.Head => "YaapicMethodHeadBrush",
        HttpMethodKind.Options => "YaapicMethodOptionsBrush",
        _ => "YaapicMethodCustomBrush",
    }, light);

    /// <summary>Gets the neutral brush that colors the badge of a protocol request (WS, SSE, SIO, MQTT, gRPC).</summary>
    /// <returns>The secondary text brush of the window theme.</returns>
    public static Brush ProtocolBadge() => Get("YaapicTextSecondaryBrush");

    /// <summary>Gets a value indicating whether a protocol shows a protocol badge instead of an HTTP method.</summary>
    /// <param name="protocol">The protocol of the request.</param>
    /// <returns><see langword="true"/> for every protocol but HTTP.</returns>
    public static bool IsProtocol(RequestProtocol protocol) => protocol != RequestProtocol.Http;

    /// <summary>Gets the brush of the JWT status chip.</summary>
    /// <param name="kind">The expiry state of the token.</param>
    /// <returns>The brush from the application resources.</returns>
    public static Brush JwtStatus(JwtStatusKind kind) => Get(kind switch
    {
        JwtStatusKind.Valid => "YaapicSuccessBrush",
        JwtStatusKind.Expired => "YaapicDangerBrush",
        JwtStatusKind.NotYetValid => "YaapicWarningBrush",
        _ => "YaapicTextSecondaryBrush",
    });

    /// <summary>Gets the text brush of an import report severity chip.</summary>
    /// <param name="severity">The severity of the entry.</param>
    /// <returns>Neutral for a note, amber for a warning, red for a skipped item.</returns>
    public static Brush Severity(ImportSeverity severity) => Get(severity switch
    {
        ImportSeverity.Warning => "YaapicWarningBrush",
        ImportSeverity.Skipped => "YaapicDangerBrush",
        _ => "YaapicTextSecondaryBrush",
    });

    /// <summary>Gets the background brush of an import report severity chip.</summary>
    /// <param name="severity">The severity of the entry.</param>
    /// <returns>The matching background brush, or a transparent brush for a note.</returns>
    public static Brush SeverityBackground(ImportSeverity severity) => severity switch
    {
        ImportSeverity.Warning => Get("YaapicWarningBackgroundBrush"),
        ImportSeverity.Skipped => Get("YaapicDangerBackgroundBrush"),
        _ => new SolidColorBrush(Microsoft.UI.Colors.Transparent),
    };

    /// <summary>Gets the text brush of the status chip.</summary>
    /// <param name="category">The class of the status code.</param>
    /// <returns>The brush from the application resources.</returns>
    public static Brush StatusForeground(StatusCategory category) => Get(category switch
    {
        StatusCategory.Success => "YaapicSuccessBrush",
        StatusCategory.Redirect => "YaapicInfoBrush",
        StatusCategory.ClientError => "YaapicWarningBrush",
        StatusCategory.ServerError => "YaapicDangerBrush",
        _ => "YaapicTextSecondaryBrush",
    });

    /// <summary>Gets the text brush of an HTTP status code, by its class.</summary>
    /// <param name="status">The status code.</param>
    /// <returns>The brush from the application resources.</returns>
    public static Brush StatusCode(int status) => StatusForeground((status / 100) switch
    {
        2 => StatusCategory.Success,
        3 => StatusCategory.Redirect,
        4 => StatusCategory.ClientError,
        5 => StatusCategory.ServerError,
        _ => StatusCategory.Informational,
    });

    /// <summary>Gets the brush of the running dot of a mock server.</summary>
    /// <param name="isRunning">Whether the server runs.</param>
    /// <returns>The success brush when it runs, else a muted one.</returns>
    public static Brush RunningDot(bool isRunning) => Get(isRunning ? "YaapicSuccessBrush" : "YaapicTextDisabledBrush");

    /// <summary>Gets the brush of a gRPC status.</summary>
    /// <param name="ok">Whether the status is OK.</param>
    /// <returns>The success brush for OK, else the danger brush.</returns>
    public static Brush GrpcStatus(bool ok) => Get(ok ? "YaapicSuccessBrush" : "YaapicDangerBrush");

    /// <summary>Gets the background brush of the status chip; informational statuses have none.</summary>
    /// <param name="category">The class of the status code.</param>
    /// <returns>The brush from the application resources, or a transparent brush.</returns>
    public static Brush StatusBackground(StatusCategory category) => category switch
    {
        StatusCategory.Success => Get("YaapicSuccessBackgroundBrush"),
        StatusCategory.Redirect => Get("YaapicInfoBackgroundBrush"),
        StatusCategory.ClientError => Get("YaapicWarningBackgroundBrush"),
        StatusCategory.ServerError => Get("YaapicDangerBackgroundBrush"),
        _ => new SolidColorBrush(Microsoft.UI.Colors.Transparent),
    };

    /// <summary>Gets the text brush of a history row status.</summary>
    /// <param name="category">The class of the status code.</param>
    /// <param name="isFailed">Whether the send produced no response.</param>
    /// <returns>The danger brush for a failed send, else the status brush.</returns>
    public static Brush HistoryStatus(StatusCategory category, bool isFailed) =>
        isFailed ? Get("YaapicDangerBrush") : StatusForeground(category);

    /// <summary>Gets the symbol brush of a console line.</summary>
    /// <param name="kind">The kind of line.</param>
    /// <returns>The brush from the application resources.</returns>
    public static Brush ConsoleKind(ConsoleLineKind kind) => Get(kind switch
    {
        ConsoleLineKind.Warn => "YaapicWarningBrush",
        ConsoleLineKind.Error or ConsoleLineKind.TestFailed => "YaapicDangerBrush",
        ConsoleLineKind.TestPassed => "YaapicSuccessBrush",
        ConsoleLineKind.Info => "YaapicInfoBrush",
        ConsoleLineKind.Header => "YaapicTextSecondaryBrush",
        _ => "YaapicTextTertiaryBrush",
    });

    /// <summary>Gets the message brush of a console line; group headers are secondary.</summary>
    /// <param name="kind">The kind of line.</param>
    /// <returns>The brush from the application resources.</returns>
    public static Brush ConsoleMessage(ConsoleLineKind kind) =>
        Get(kind == ConsoleLineKind.Header ? "YaapicTextSecondaryBrush" : "YaapicTextPrimaryBrush");

    /// <summary>Gets the row background of a console line.</summary>
    /// <param name="isError">Whether the line counts as an error.</param>
    /// <returns>The error background brush, or a transparent brush.</returns>
    public static Brush ConsoleRow(bool isError) =>
        isError ? Get("YaapicDangerBackgroundBrush") : new SolidColorBrush(Microsoft.UI.Colors.Transparent);

    /// <summary>Gets the text brush of the status bar Console toggle.</summary>
    /// <param name="isOpen">Whether the console panel is open.</param>
    /// <returns>The accent text brush when open, else the secondary text brush.</returns>
    public static Brush ConsoleToggle(bool isOpen) => Get(isOpen ? "YaapicAccentTextBrush" : "YaapicTextSecondaryBrush");

    /// <summary>Gets the brush of a test badge or test row symbol.</summary>
    /// <param name="passed">Whether the tests passed.</param>
    /// <returns>The success brush when passed, else the danger brush.</returns>
    public static Brush TestOutcome(bool passed) => Get(passed ? "YaapicSuccessBrush" : "YaapicDangerBrush");

    /// <summary>Gets the brush of a Runner outcome badge.</summary>
    /// <param name="outcome">How the request ended.</param>
    /// <returns>Success for passed, danger for failed or error, else the secondary text brush.</returns>
    public static Brush RunOutcome(RunRequestOutcome outcome) => Get(outcome switch
    {
        RunRequestOutcome.Passed => "YaapicSuccessBrush",
        RunRequestOutcome.Failed or RunRequestOutcome.Error => "YaapicDangerBrush",
        _ => "YaapicTextSecondaryBrush",
    });

    /// <summary>Gets the brush of a monitor run status dot or badge.</summary>
    /// <param name="status">How the run ended, or <see langword="null"/> when the monitor never ran.</param>
    /// <returns>Success for passed, danger for failed or error, else the secondary text brush.</returns>
    public static Brush MonitorStatus(MonitorRunStatus? status) => Get(status switch
    {
        MonitorRunStatus.Passed => "YaapicSuccessBrush",
        MonitorRunStatus.Failed or MonitorRunStatus.Error => "YaapicDangerBrush",
        _ => "YaapicTextSecondaryBrush",
    });

    /// <summary>Gets the brush of a plugin state badge.</summary>
    /// <param name="state">The plugin state.</param>
    /// <returns>Success for enabled, warning for needs review, danger for invalid or incompatible, else the secondary text brush.</returns>
    public static Brush PluginState(Yaapic.Core.Plugins.Catalog.PluginState state) => Get(state switch
    {
        Yaapic.Core.Plugins.Catalog.PluginState.Enabled => "YaapicSuccessBrush",
        Yaapic.Core.Plugins.Catalog.PluginState.NeedsReview => "YaapicWarningBrush",
        Yaapic.Core.Plugins.Catalog.PluginState.Invalid or Yaapic.Core.Plugins.Catalog.PluginState.Incompatible => "YaapicDangerBrush",
        _ => "YaapicTextSecondaryBrush",
    });

    /// <summary>Gets the icon brush of a rail entry.</summary>
    /// <param name="selected">Whether the entry is selected.</param>
    /// <returns>The on-accent brush when selected, else the secondary text brush.</returns>
    public static Brush RailSelected(bool selected) => Rail(selected);

    private static Brush Rail(bool selected) => Get(selected ? "YaapicAccentOnBrush" : "YaapicTextSecondaryBrush");

    /// <summary>Gets or sets whether the window shows the light theme; set by the main window, which owns the element theme.</summary>
    public static bool IsLight { get; set; }

    // A code lookup in Application.Resources only sees the application theme (dark), so the theme dictionary of the
    // window theme is searched first. Elements already bound keep their brush until their binding is evaluated again.
    /// <summary>Gets a brush by resource key from the dictionary of the window theme.</summary>
    /// <param name="key">The resource key, such as <c>YaapicSuccessBrush</c>.</param>
    /// <returns>The brush of the current window theme.</returns>
    public static Brush Themed(string key) => Get(key, IsLight);

    /// <summary>Gets a brush by resource key from the dictionary of a given theme.</summary>
    /// <param name="key">The resource key, such as <c>YaapicSyntaxKeyBrush</c>.</param>
    /// <param name="light">Whether to read the light theme.</param>
    /// <returns>The brush of that theme.</returns>
    public static Brush Themed(string key, bool light) => Get(key, light);

    private static Brush Get(string key) => Get(key, IsLight);

    private static Brush Get(string key, bool light) =>
        FindThemed(Application.Current.Resources, light ? "Light" : "Dark", key) ?? (Brush)Application.Current.Resources[key];

    private static Brush? FindThemed(ResourceDictionary dictionary, string theme, string key)
    {
        if (dictionary.ThemeDictionaries.TryGetValue(theme, out var themed)
            && themed is ResourceDictionary colors
            && colors.TryGetValue(key, out var value)
            && value is Brush brush)
        {
            return brush;
        }

        foreach (var merged in dictionary.MergedDictionaries)
        {
            if (FindThemed(merged, theme, key) is { } found)
            {
                return found;
            }
        }

        return null;
    }
}
