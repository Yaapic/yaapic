using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Yaapic.Domain.Http;

namespace Yaapic.App.WinUI.Presentation;

/// <summary>Colors a <see cref="TextBlock"/> with the brush of an HTTP method and keeps it in step with the element theme.</summary>
public static class MethodBrush
{
    /// <summary>Identifies the attached <c>Method</c> property: an <see cref="HttpMethodKind"/> or a verb string, or null for the default.</summary>
    public static readonly DependencyProperty MethodProperty =
        DependencyProperty.RegisterAttached("Method", typeof(object), typeof(MethodBrush), new PropertyMetadata(null, OnMethodChanged));

    /// <summary>Gets the method of an element.</summary>
    /// <param name="element">The element.</param>
    /// <returns>The method, boxed, or null.</returns>
    public static object? GetMethod(DependencyObject element) => element.GetValue(MethodProperty);

    /// <summary>Sets the method of an element.</summary>
    /// <param name="element">The element.</param>
    /// <param name="value">The method, boxed, or null.</param>
    public static void SetMethod(DependencyObject element, object? value) => element.SetValue(MethodProperty, value);

    /// <summary>Identifies the attached <c>IsProtocol</c> property: true when the label shows a protocol badge, which uses the neutral protocol brush.</summary>
    public static readonly DependencyProperty IsProtocolProperty =
        DependencyProperty.RegisterAttached("IsProtocol", typeof(bool), typeof(MethodBrush), new PropertyMetadata(false, OnMethodChanged));

    /// <summary>Gets whether an element shows a protocol badge.</summary>
    /// <param name="element">The element.</param>
    /// <returns><see langword="true"/> for a protocol badge.</returns>
    public static bool GetIsProtocol(DependencyObject element) => (bool)element.GetValue(IsProtocolProperty);

    /// <summary>Sets whether an element shows a protocol badge.</summary>
    /// <param name="element">The element.</param>
    /// <param name="value">Whether the label is a protocol badge.</param>
    public static void SetIsProtocol(DependencyObject element, bool value) => element.SetValue(IsProtocolProperty, value);

    private static readonly List<WeakReference<TextBlock>> Labels = [];

    private static void OnMethodChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not TextBlock text)
        {
            return;
        }

        if (!Labels.Exists(w => w.TryGetTarget(out var t) && ReferenceEquals(t, text)))
        {
            Labels.Add(new WeakReference<TextBlock>(text));
        }

        Apply(text);
    }

    /// <summary>Resolves the brush of every live label again, after the window theme changed.</summary>
    public static void RefreshAll()
    {
        Labels.RemoveAll(w => !w.TryGetTarget(out _));
        foreach (var w in Labels)
        {
            if (w.TryGetTarget(out var text))
            {
                Apply(text);
            }
        }
    }

    // A code lookup cannot see the element theme, so the window theme (BrushMap.IsLight) is used and RefreshAll follows changes.
    private static void Apply(TextBlock text) =>
        text.Foreground = GetIsProtocol(text) ? BrushMap.ProtocolBadge() : BrushMap.Method(GetMethod(text) switch
        {
            HttpMethodKind kind => kind,
            string verb when HttpMethodKindExtensions.TryParse(verb, out var parsed) => parsed,
            _ => HttpMethodKind.Get,
        });
}
