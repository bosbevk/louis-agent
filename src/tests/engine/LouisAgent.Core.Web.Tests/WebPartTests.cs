using LouisAgent.Core.Config;
using LouisAgent.Core.Hosting.Builder;
using LouisAgent.Core.Sessions.Replay.Store;
using LouisAgent.Core.Web;

namespace LouisAgent.Core.Web.Tests;

/// <summary>
/// F140.1, step 5: <c>Web()</c> names the web access, the browser, search and their guards, on the builder.
/// </summary>
public class WebPartTests
{
    /// <summary>
    /// The builder's services build their web access with <see cref="WebAccess.Create(AgentOptions, ReplayStore?)"/>.
    /// </summary>
    [Test]
    public void Web_IsTheWebAccessTheServicesBuild()
    {
        Func<AgentOptions, ReplayStore?, IWebAccess> create = WebAccess.Create;

        Assert.That(new LouisAgentBuilder().Web().BuildServices().Web, Is.EqualTo(create));
    }
}
