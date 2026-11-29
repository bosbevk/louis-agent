using LouisAgent.Core.Hosting.Builder;

namespace LouisAgent.Core.Web;

/// <summary>The web access as a part of the host (F140.1): <c>agent.Web()</c> on the builder.</summary>
public static class WebPart
{
    /// <summary>Names the web access.</summary>
    public static LouisAgentBuilder Web(this LouisAgentBuilder agent) => agent.Web(WebAccess.Create);
}
