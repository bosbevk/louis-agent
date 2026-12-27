using System.Text.RegularExpressions;
using LouisAgent.Abstractions.Tools;

namespace LouisAgent.Core.Tests.Abstractions;

/// <summary>
/// A child process the agent starts never sees the host's settings, the cloud's secrets or a variable named for a
/// key, and keeps what its tools need to run.
/// </summary>
public partial class ChildEnvironmentTests
{
    /// <summary>Every host setting, a cloud secret and a variable named for a secret are withheld.</summary>
    [TestCase("Api__ApiKey")]
    [TestCase("Llm__Profiles__anthropic__ApiKey")]
    [TestCase("Api__Sessions__Url")]
    [TestCase("Agent__PeerKeys__self")]
    [TestCase("Api:ApiKey")]
    [TestCase("Llm:Profiles:x:ApiKey")]
    [TestCase("ConnectionStrings:Mongo")]
    [TestCase("API:APIKEY")]
    [TestCase("DOTNET_Api:ApiKey")]
    [TestCase("ASPNETCORE_Kestrel:Certificates:Default:Password")]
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
            ["Api:AdminKey"] = "another-key",
            ["MY_TOKEN"] = "a-token"
        };

        ChildEnvironment.Clean(environment);

        Assert.That(environment.Keys, Is.EquivalentTo(new[] { "PATH" }));
    }

    /// <summary>
    /// CI's addresses of the audit store's test databases, which carry a user and a password, are named so that the
    /// integration tests' children never see them.
    /// </summary>
    [Test]
    public void CisAuditTestAddresses_AreWithheld()
    {
        string[] workflow = File.ReadAllLines(Path.Combine(TestPaths.RepoRoot, ".github/workflows/ci.yml"));

        string[] names =
        [
            .. workflow.Select(line => AuditTestAddress().Match(line)).Where(found => found.Success)
                .Select(found => found.Groups["name"].Value)
        ];

        Assert.Multiple(() =>
        {
            Assert.That(names, Has.Length.EqualTo(2), "the audit store's two test addresses");
            Assert.That(names.Where(name => !ChildEnvironment.IsWithheld(name)), Is.Empty);
        });
    }

    /// <summary>A workflow line that sets an audit test variable to an address holding a user and a password.</summary>
    [GeneratedRegex(@"^\s*(?<name>AUDIT_\w+):\s*mongodb://[^@\s]+@")]
    private static partial Regex AuditTestAddress();
}
