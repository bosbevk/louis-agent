using LouisAgent.Api.Config.Limits;
using LouisAgent.Api.Endpoints.Git;

namespace LouisAgent.Api.Tests.Endpoints.Git;

/// <summary>
/// The git runner keeps to the host's limits: a diff is cut at the host's length and says it was, and a short one is
/// sent whole.
/// </summary>
public class GitRunnerTests
{
    /// <summary>A diff past the host's length is cut there and says so; one within it is sent whole.</summary>
    [Test]
    public void ADiff_IsCutAtTheHostsLength()
    {
        var git = new GitRunner(new ApiLimits { DiffCharacters = 10 });

        var (cut, truncated) = git.SafeDiff(new string('x', 20));
        var (whole, kept) = git.SafeDiff("+short");

        Assert.That((cut, truncated, whole, kept), Is.EqualTo((new string('x', 10), true, "+short", false)));
    }
}
