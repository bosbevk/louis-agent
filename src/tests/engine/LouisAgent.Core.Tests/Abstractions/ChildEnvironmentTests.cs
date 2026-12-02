using LouisAgent.Abstractions.Tools;

namespace LouisAgent.Core.Tests.Abstractions;

/// <summary>
/// A child process the agent starts never sees the host's settings, the cloud's secrets or a variable named for a
/// key, and keeps what its tools need to run.
/// </summary>
public class ChildEnvironmentTests
{
    /// <summary>Every host setting, a cloud secret and a variable named for a secret are withheld.</summary>
    [TestCase("Api__ApiKey")]
    [TestCase("Llm__Profiles__anthropic__ApiKey")]
    [TestCase("Api__Sessions__Url")]
    [TestCase("Agent__PeerKeys__self")]
    [TestCase("CUSTOMCONNSTR_Mongo")]
    [TestCase("APPSETTING_Api__AdminKey")]
    [TestCase("IDENTITY_HEADER")]
    [TestCase("OTEL_EXPORTER_OTLP_HEADERS")]
    [TestCase("OTEL_EXPORTER_OTLP_TRACES_HEADERS")]
    [TestCase("MY_TOKEN")]
    [TestCase("GITHUB_API_KEY")]
    [TestCase("db_password")]
    public void ASecret_IsWithheld(string name) =>
        Assert.That(ChildEnvironment.IsWithheld(name), Is.True);

    /// <summary>What the tools a child runs read stays: the path, the home, git's settings and dotnet's own.</summary>
    [TestCase("PATH")]
    [TestCase("HOME")]
    [TestCase("USERPROFILE")]
    [TestCase("GIT_CONFIG_COUNT")]
    [TestCase("GIT_CONFIG_KEY_0")]
    [TestCase("GIT_CONFIG_VALUE_0")]
    [TestCase("DOTNET_NOLOGO")]
    [TestCase("OTEL_EXPORTER_OTLP_ENDPOINT")]
    [TestCase("KEYBOARD_LAYOUT")]
    public void WhatAToolNeeds_Stays(string name) =>
        Assert.That(ChildEnvironment.IsWithheld(name), Is.False);

    /// <summary>A cleaned environment keeps only what a child may see.</summary>
    [Test]
    public void Clean_TakesOutOnlyTheWithheld()
    {
        var environment = new Dictionary<string, string?>
        {
            ["PATH"] = "/usr/bin",
            ["Api__ApiKey"] = "the-key",
            ["MY_TOKEN"] = "a-token"
        };

        ChildEnvironment.Clean(environment);

        Assert.That(environment.Keys, Is.EquivalentTo(new[] { "PATH" }));
    }
}
