using LouisAgent.Core.Config;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Hosting.Builder;
using LouisAgent.Core.Sessions.Replay.Store;

namespace LouisAgent.Core.Web.Tests;

/// <summary>
/// <c>Web()</c> names the web access, the browser, search and their guards, on the builder.
/// </summary>
public class WebPartTests
{
    /// <summary>
    /// The builder's services build their web access with
    /// <see cref="WebAccess.Create(AgentOptions, ReplayStore?, WebLimits)"/>, from the host's web limits.
    /// </summary>
    [Test]
    public void Web_IsTheWebAccessTheServicesBuild()
    {
        Func<AgentOptions, ReplayStore?, WebLimits, IWebAccess> create = WebAccess.Create;

        Assert.That(new LouisAgentBuilder().Web().BuildServices().Web, Is.EqualTo(create));
    }
}
