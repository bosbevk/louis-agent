using LouisAgent.Abstractions.Guardrails.Workspace;

namespace LouisAgent.Core.Tests.Guardrails.Workspace;

/// <summary>
/// Files neither the agent's file tools nor the web app read or show: secrets files, keys and certificates, and
/// credentials. A template that documents the settings, and a program's settings files, are committed with no secret
/// in them, so they are read.
/// </summary>
public class SensitiveFilesTests
{
    /// <summary>Whether each path is a secret, kept from the tools, or a file they may read.</summary>
    [TestCase(".env", true)]
    [TestCase("config/.env.secrets", true)]
    [TestCase("config/secrets.env", true)]
    [TestCase("config/secrets.site.env", true)]
    [TestCase("config/secrets.framework.env", true)]
    [TestCase("certs/server.pem", true)]
    [TestCase("signing.key", true)]
    [TestCase("cert.pfx", true)]
    [TestCase("credentials.json", true)]
    [TestCase("Secrets.JSON", true)]
    [TestCase(".ssh/id_ed25519", true)]
    [TestCase("config/.env.anthropic", true)]
    [TestCase(".env.example.local", true)]
    [TestCase("secrets", true)]
    [TestCase("a/secrets.yaml", true)]
    [TestCase(".streamlit/secrets.toml", true)]
    [TestCase("secrets-dev.json", true)]
    [TestCase(".secrets", true)]
    [TestCase("a/.envrc", true)]
    [TestCase("SecretStore.cs", false)]
    [TestCase("secretsmanager.py", false)]
    [TestCase("secrets.example", false)]
    [TestCase("config/.env.example", false)]
    [TestCase("config/.env.secrets.example", false)]
    [TestCase(".env.SAMPLE", false)]
    [TestCase(".env.template", false)]
    [TestCase("appsettings.json", false)]
    [TestCase("appsettings.Development.json", false)]
    [TestCase("src/EnvironmentReader.cs", false)]
    [TestCase("README.md", false)]
    public void IsSensitive(string path, bool expected) =>
        Assert.That(SensitiveFiles.IsSensitive(path), Is.EqualTo(expected));
}
