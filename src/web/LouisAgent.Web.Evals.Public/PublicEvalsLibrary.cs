using System.Reflection;

namespace LouisAgent.Web.Evals.Public;

/// <summary>The library's assembly, which holds the public eval pages a site's router is handed.</summary>
public static class PublicEvalsLibrary
{
    /// <summary>Where the public eval pages are.</summary>
    public static readonly Assembly Assembly = typeof(PublicEvalsLibrary).Assembly;
}
