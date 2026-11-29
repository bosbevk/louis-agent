namespace LouisAgent.Web.Framework.Content.Parts;

/// <summary>The layers a request to the model goes through, outermost first, as How it works tells them.</summary>
public enum TurnLayer
{
    ToolLoop,
    ToolsKept,
    Budgets,
    Usage,
    CutOffCalls,
    Trace,
    Replay
}
