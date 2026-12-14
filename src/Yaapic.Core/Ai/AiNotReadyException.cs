using Yaapic.Localization;

namespace Yaapic.Core.Ai;

/// <summary>Thrown when the assistant is used while it is not <see cref="AiReadinessState.Ready"/>.</summary>
public sealed class AiNotReadyException : Exception
{
    /// <summary>Initializes a new instance.</summary>
    /// <param name="state">The readiness state that refused the call.</param>
    public AiNotReadyException(AiReadinessState state)
        : base(MessageFor(state))
    {
        State = state;
    }

    /// <summary>Gets the readiness state that refused the call.</summary>
    public AiReadinessState State { get; }

    private static string MessageFor(AiReadinessState state) => state switch
    {
        AiReadinessState.Off => Strings.AiNotReadyOff,
        AiReadinessState.NeedsConsent => Strings.AiNotReadyNeedsConsent,
        AiReadinessState.NeedsModel => Strings.AiNotReadyNeedsModel,
        AiReadinessState.NeedsKey => Strings.AiNotReadyNeedsKey,
        AiReadinessState.VaultLocked => Strings.AiNotReadyVaultLocked,
        _ => Strings.AiNotReadyInvalid,
    };
}
