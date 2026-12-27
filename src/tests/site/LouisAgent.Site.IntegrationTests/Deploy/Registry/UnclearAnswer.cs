namespace LouisAgent.Site.IntegrationTests.Deploy.Registry;

/// <summary>The ways an answer from Azure can be no answer.</summary>
public enum UnclearAnswer
{
    /// <summary>The command ends with an error, though it printed the right answer.</summary>
    Fails,

    /// <summary>The command ends well and prints nothing.</summary>
    SaysNothing,

    /// <summary>It prints words where JSON should be.</summary>
    IsNotJson,

    /// <summary>The right answer stops after one of its items, which a lenient reader takes for its end.</summary>
    IsCutShort,

    /// <summary>It is JSON, but a list where one thing was asked for, or the other way round.</summary>
    HasAnotherShape
}
