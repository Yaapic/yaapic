using Yaapic.Core.Scripting;

namespace Yaapic.Core.Flows;

/// <summary>The options of a flow run.</summary>
/// <param name="PersistVariables">Whether environment, collection and globals changes are saved.</param>
/// <param name="Limits">The script limits, or <see langword="null"/> for the defaults.</param>
/// <param name="Flows">Finds the flows that <c>flow</c> nodes call, or <see langword="null"/> when every called flow is missing.</param>
public sealed record FlowRunOptions(bool PersistVariables = true, ScriptLimits? Limits = null, IFlowResolver? Flows = null);
