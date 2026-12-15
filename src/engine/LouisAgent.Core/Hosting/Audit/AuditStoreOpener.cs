using LouisAgent.Core.Audit.Sinks;
using LouisAgent.Core.Config;
using LouisAgent.Core.Config.Choices;
using LouisAgent.Core.Config.Limits;

namespace LouisAgent.Core.Hosting.Audit;

/// <summary>
/// How a library outside core opens one kind of audit store from the host's settings and limits, so core names no
/// database: the host composes it on its builder and the setting <c>Agent:AuditStore</c> picks it.
/// </summary>
/// <remarks>
/// A Strategy kept by the kind it answers to, as the model providers are by their names (ADR 0003).
/// </remarks>
/// <param name="Kind">The kind of store it opens, which the setting names.</param>
/// <param name="Open">Opens the store from the host's settings and limits, one writer's turn at a time.</param>
public sealed record AuditStoreOpener(AuditStoreKind Kind, Func<AgentOptions, HostLimits, IAuditStore> Open);
