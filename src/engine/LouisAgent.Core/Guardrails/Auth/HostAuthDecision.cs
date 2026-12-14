namespace LouisAgent.Core.Guardrails.Auth;

/// <summary>What a host does at start-up with its auth mode and key.</summary>
public enum HostAuthDecision
{
    /// <summary>A key is set: start, and check it on every request.</summary>
    Start,

    /// <summary>No key, and the host's Auth set off on purpose: start, with a warning.</summary>
    StartOpen,

    /// <summary>No key, and nothing said it may be open: don't start.</summary>
    Refuse,

    /// <summary>
    /// No key and the host's Auth off, but a lasting hash key set: don't start, since the values of a caller the host
    /// names no one would hash under a key that outlives the run.
    /// </summary>
    RefuseOpenWithLastingHashKey,
}
