using LouisAgent.Abstractions.Tools;
using LouisAgent.Accounts.Config;

namespace LouisAgent.Accounts.Tests.Config;

/// <summary>
/// The sign-in keys' folder is the app's alone: the host starts only when the runner's own checks say it can't read
/// the folder, write in it or go into it, and any other answer, or none, stops the start.
/// </summary>
public class SignInKeysGuardTests
{
    private const string Folder = "/sign-in-keys";

    /// <summary>A runner account, as the stacks' containers set it.</summary>
    private static readonly ChildAccount Runner = new("skill-runner");

    /// <summary>What <c>test</c> answers when the runner can't: exit code 1, in time.</summary>
    private static readonly ProcessRunner.Result Cannot = new(1, "", TimedOut: false);

    /// <summary>A folder the runner doesn't own, and can't read, write in or go into, lets the start go on.</summary>
    [Test]
    public void AFolderTheRunnerCantReach_LetsTheStartGoOn()
    {
        var asked = new List<string>();

        SignInKeysGuard.Check(Folder, Runner, check =>
        {
            asked.Add(check);
            return Cannot;
        });

        Assert.That(asked, Is.EqualTo(new[] { "-O", "-r", "-w", "-x" }));
    }

    /// <summary>
    /// Any one of the three it can do stops the start, naming the folder and the user, and so does owning it, since an
    /// owner can always open a folder to itself.
    /// </summary>
    [TestCase("-O")]
    [TestCase("-r")]
    [TestCase("-w")]
    [TestCase("-x")]
    public void AFolderTheRunnerReachesInOneWay_StopsTheStart(string can)
    {
        Assert.That(() => SignInKeysGuard.Check(Folder, Runner, check => Answer(check == can ? 0 : 1)),
            Throws.InvalidOperationException.With.Message.Contains(Folder)
                .And.Message.Contains("skill-runner"));
    }

    /// <summary>A check that couldn't run, or ran out of time, is no answer, so it stops the start too.</summary>
    [TestCase(-1, false)]
    [TestCase(127, false)]
    [TestCase(1, true)]
    public void ACheckWithNoAnswer_StopsTheStart(int exitCode, bool timedOut)
    {
        var answer = new ProcessRunner.Result(exitCode, "", timedOut);

        Assert.That(() => SignInKeysGuard.Check(Folder, Runner, _ => answer),
            Throws.InvalidOperationException.With.Message.Contains(Folder));
    }

    /// <summary>With no runner account there is no other user to ask about.</summary>
    [Test]
    public void WithNoRunner_NothingIsAsked()
    {
        bool asked = false;

        SignInKeysGuard.Check(Folder, ChildAccount.Host, _ =>
        {
            asked = true;
            return Answer(0);
        });

        Assert.That(asked, Is.False);
    }

    /// <summary>The runner's check, answering in time with this exit code.</summary>
    private static ProcessRunner.Result Answer(int exitCode) => new(exitCode, "", TimedOut: false);
}
