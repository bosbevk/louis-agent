namespace LouisAgent.Site.IntegrationTests.Deploy.Registry;

/// <summary>What one look at a website's images asks Azure, in the order it asks.</summary>
public enum AzQuestion
{
    /// <summary>Which versions run.</summary>
    Online,

    /// <summary>Every tag.</summary>
    Tags,

    /// <summary>Every manifest.</summary>
    Manifests,

    /// <summary>What a kept version is made of.</summary>
    Parts
}
