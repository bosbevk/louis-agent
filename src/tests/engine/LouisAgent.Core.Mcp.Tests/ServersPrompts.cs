using LouisAgent.Core.Mcp.Tests.Hosting.Pictures;
using LouisAgent.Core.Prompting;

namespace LouisAgent.Core.Mcp.Tests;

/// <summary>
/// Registers the prompts of the servers' pack, which has none, before the first prompt is read, as a host's build
/// does: the reader is one for the whole process, and takes nothing new after that.
/// </summary>
[SetUpFixture]
public class ServersPrompts
{
    /// <summary>Registers them.</summary>
    [OneTimeSetUp]
    public void Register() =>
        SkillFileSource.Use([new McpServersPack(new McpServersOptions()).Prompts, PicturePack.Guides]);
}
