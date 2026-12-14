namespace Yaapic.ViewModels;

// Registry events come from whichever thread changed the plugins; view model state belongs to the UI context.
// Without a context (tests, headless hosts) the action runs inline.
internal static class UiPost
{
    public static Action Capture(Action action)
    {
        var context = SynchronizationContext.Current;
        return context is null ? action : () => context.Post(_ => action(), null);
    }
}
