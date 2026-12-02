namespace LouisAgent.Web.Framework.Content.Start.Parts;

/// <summary>
/// The steps from a fresh clone to the coding agent answering, in the order Getting started tells them.
/// </summary>
public enum RunStep
{
    /// <summary>The model's key, in the developer's user secrets.</summary>
    SetYourKey,

    /// <summary>A local model instead, named by its profile.</summary>
    OrALocalModel,

    /// <summary>The program run from its folder.</summary>
    RunIt
}
