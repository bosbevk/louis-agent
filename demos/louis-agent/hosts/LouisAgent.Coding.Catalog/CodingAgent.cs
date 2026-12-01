using LouisAgent.Core.Hosting.Builder;
using LouisAgent.Identities.Coding;
using LouisAgent.Identities.Guide;
using LouisAgent.Identities.Triage;
using LouisAgent.Packs.Docs;
using LouisAgent.Packs.DotNet;
using LouisAgent.Packs.Files;
using LouisAgent.Packs.Git;
using LouisAgent.Packs.Leads;
using LouisAgent.Packs.Shell;
using LouisAgent.Packs.Site;
using LouisAgent.Packs.Triage;
using LouisAgent.Packs.Web;

namespace LouisAgent.Coding;

/// <summary>What the coding agent can do, added to a host with one line: every program of this demo calls it.</summary>
/// <remarks>
/// A Facade over the demo's packs and identities, as the guide's <c>AddGuide</c> is. It asks for each by its type, so
/// the builder reads the docs', the triage and the leads packs' settings from the host's configuration, and the
/// demo's four programs and its golden files share one list. The coding agent comes first, so it is the default.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0137-a-host-composes-through-one-builder.md">ADR 0137: a host composes through one builder</seealso>
public static class CodingAgent
{
    /// <summary>
    /// Adds the coding agent: the files, git, .NET, shell, web, docs, triage, leads and site packs, and the coding
    /// agent, the guide and the triage team.
    /// </summary>
    public static LouisAgentBuilder AddCoding(this LouisAgentBuilder agent) => agent
        .AddPack<FilesPack>()
        .AddPack<GitPack>()
        .AddPack<DotNetPack>()
        .AddPack<ShellPack>()
        .AddPack<WebPack>()
        .AddPack<DocsPack>()
        .AddPack<TriagePack>()
        .AddPack<LeadsPack>()
        .AddPack<SitePack>()
        .AddIdentity<CodingIdentity>()
        .AddIdentity<GuideIdentity>()
        .AddIdentity<TriageIdentity>();
}
