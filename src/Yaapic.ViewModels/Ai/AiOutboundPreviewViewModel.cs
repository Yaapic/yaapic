using Yaapic.Core.Ai;

namespace Yaapic.ViewModels.Ai;

/// <summary>The view model of the outbound preview dialog (the tick boxes and the summary are added by M9-79).</summary>
/// <param name="preview">What is about to be sent.</param>
public sealed class AiOutboundPreviewViewModel(AiOutboundPreview preview)
{
    /// <summary>Gets what is about to be sent.</summary>
    public AiOutboundPreview Preview { get; } = preview;
}
