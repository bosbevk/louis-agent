namespace LouisAgent.Abstractions.Tools.Processes;

/// <summary>How the wait for a program and everything it started came out.</summary>
internal enum TreeEnd
{
    /// <summary>The program ended by itself, in time.</summary>
    Ended,

    /// <summary>It was stopped, and nothing it started is known to run on.</summary>
    Stopped,

    /// <summary>It was to be stopped, but it or a program it started may still run.</summary>
    MayStillRun,
}
