using LouisAgent.Core.Hosting.EnvFiles;

namespace LouisAgent.Core.Tests.Hosting.EnvFiles;

/// <summary>
/// The .env files a host loads: config/.env.secrets, then config/.env, each filling only what the shell and the files
/// before it left unset, and no model profile's file, since the models are sections of appsettings. The fake files use
/// a variable of their own, so no real setting of another test is touched.
/// </summary>
[NonParallelizable]
public class HostEnvironmentTests
{
    private const string Variable = "LOUIS_AGENT_TEST_MODEL";
    private string _repo = null!;

    /// <summary>A repository of its own for each test, with a config folder and nothing set.</summary>
    [SetUp]
    public void SetUp()
    {
        _repo = Directory.CreateTempSubdirectory("env-files-").FullName;
        Directory.CreateDirectory(Path.Combine(_repo, "config"));
        Environment.SetEnvironmentVariable(Variable, null);
    }

    /// <summary>The variables a test set, and the repository, go when it is done.</summary>
    [TearDown]
    public void TearDown()
    {
        Environment.SetEnvironmentVariable(Variable, null);
        Environment.SetEnvironmentVariable("LLM_PROFILE", null);
        Directory.Delete(_repo, recursive: true);
    }

    /// <summary>A setting in config/.env reaches the process.</summary>
    [Test]
    public void ASettingInDotEnv_IsLoaded()
    {
        Write(".env", $"{Variable}=from-dotenv\n");

        HostEnvironment.Load(_repo);

        Assert.That(Environment.GetEnvironmentVariable(Variable), Is.EqualTo("from-dotenv"));
    }

    /// <summary>The secrets file comes first, so its value wins over the same key in config/.env.</summary>
    [Test]
    public void TheSecretsFile_WinsOverDotEnv()
    {
        Write(".env.secrets", $"{Variable}=from-secrets\n");
        Write(".env", $"{Variable}=from-dotenv\n");

        HostEnvironment.Load(_repo);

        Assert.That(Environment.GetEnvironmentVariable(Variable), Is.EqualTo("from-secrets"));
    }

    /// <summary>A value the shell set is never overwritten by a file.</summary>
    [Test]
    public void TheShell_WinsOverTheFiles()
    {
        Environment.SetEnvironmentVariable(Variable, "from-the-shell");
        Write(".env", $"{Variable}=from-dotenv\n");

        HostEnvironment.Load(_repo);

        Assert.That(Environment.GetEnvironmentVariable(Variable), Is.EqualTo("from-the-shell"));
    }

    /// <summary>A model profile's file is never read: the models are sections of appsettings.</summary>
    [Test]
    public void AProfilesFile_IsNotLoaded()
    {
        Write(".env", "LLM_PROFILE=ollama\n");
        Write(".env.ollama", $"{Variable}=qwen2.5-coder\n");

        HostEnvironment.Load(_repo);

        Assert.That(Environment.GetEnvironmentVariable(Variable), Is.Null);
    }

    /// <summary>Writes a file into the test's config folder.</summary>
    private void Write(string fileName, string content) =>
        File.WriteAllText(Path.Combine(_repo, "config", fileName), content);
}
