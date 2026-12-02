using LouisAgent.Abstractions.Tools;
using LouisAgent.Testing;

namespace LouisAgent.Core.IntegrationTests.Abstractions.Tools;

/// <summary>
/// A child process runs as the user its account names, and an account of no user starts nothing. Only Linux sets a
/// child's user, so Windows skips these and CI's Linux runs them.
/// </summary>
[Category("Integration")]
public class ChildAccountTests
{
    /// <summary>Long enough for a slow runner, short enough to fail a hang.</summary>
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(60);

    /// <summary>A child runs as the user its account names: here the one running the tests.</summary>
    [Test]
    public void AChild_RunsAsItsAccountsUser()
    {
        Outside.Tool(OperatingSystem.IsLinux(), "A child's user is set on Linux only");
        string user = Environment.UserName;

        var result = ProcessRunner.Run("id", ["-un"], Path.GetTempPath(), Timeout, new ChildAccount(user));

        Assert.That(result.Output.Trim(), Is.EqualTo(user), result.Output);
    }

    /// <summary>
    /// A child that runs as an account gets that account's home, whatever the host's own says, so what it writes
    /// under its home is its own user's.
    /// </summary>
    [Test]
    public void AChild_HasItsAccountsHome_NotTheHosts()
    {
        Outside.Tool(OperatingSystem.IsLinux(), "A child's user is set on Linux only");
        var account = new ChildAccount(Environment.UserName);
        string? hostsHome = Environment.GetEnvironmentVariable("HOME");
        Environment.SetEnvironmentVariable("HOME", Path.GetTempPath());

        try
        {
            var result = ProcessRunner.Run("printenv", ["HOME"], Path.GetTempPath(), Timeout, account);

            Assert.Multiple(() =>
            {
                Assert.That(account.Home, Is.Not.Null.And.Not.EqualTo(Path.GetTempPath()));
                Assert.That(result.Output.Trim(), Is.EqualTo(account.Home), result.Output);
            });
        }
        finally
        {
            Environment.SetEnvironmentVariable("HOME", hostsHome);
        }
    }

    /// <summary>An account naming no user on the machine starts nothing, and isn't one a child runs here.</summary>
    [Test]
    public void AnAccountOfNoUser_StartsNothing()
    {
        Outside.Tool(OperatingSystem.IsLinux(), "A child's user is set on Linux only");
        var nobody = new ChildAccount("no-such-user-here");

        var result = ProcessRunner.Run("id", ["-un"], Path.GetTempPath(), Timeout, nobody);

        Assert.Multiple(() =>
        {
            Assert.That(result.ExitCode, Is.EqualTo(-1), result.Output);
            Assert.That(nobody.RunsHere(), Is.False);
            Assert.That(new ChildAccount(Environment.UserName).RunsHere(), Is.True);
        });
    }
}
