namespace LouisAgent.Api.Hosting;

/// <summary>
/// The stages a web host's parts run in, in this order (F140): who you are, the key, the files, the pages, then the
/// routes. A part names its stage, so the accounts come before the key whatever order a program names them in.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0137-a-host-composes-through-one-builder.md">ADR 0137: a host composes through one builder</seealso>
public enum HostStage
{
    /// <summary>Who you are: the accounts, which take a signed-in person in place of the key.</summary>
    WhoYouAre,

    /// <summary>The key check, before any file, page or route.</summary>
    TheKey,

    /// <summary>The static files.</summary>
    Files,

    /// <summary>The pages: a site's own, then its fallback.</summary>
    Pages,

    /// <summary>The routes: the API's, the accounts', and those on the API's group.</summary>
    Routes,
}
