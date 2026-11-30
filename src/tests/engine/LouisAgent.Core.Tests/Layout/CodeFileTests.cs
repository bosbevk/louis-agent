using LouisAgent.Core.Tests.Layout.Reading;

namespace LouisAgent.Core.Tests.Layout;

/// <summary>
/// The code reader finds every using however it is written, the namespace and the top-level types, and nothing a
/// string or a comment only says. Each source is text in the test, never a loose file the build would compile.
/// </summary>
public class CodeFileTests
{
    /// <summary>A plain, a global, an alias and a static using each count, each by its kind and its name.</summary>
    [Test]
    public void EveryFormOfUsing_Counts_ByItsKind()
    {
        var file = CodeFile.Parse(
            """
            using LouisAgent.Core.Config;
            global using LouisAgent.Core.Hosting;
            using Pages = LouisAgent.Packs.Web.Pages;
            using static LouisAgent.Packs.Docs.DocTools;

            namespace LouisAgent.Core.Agent;
            """, "Agent/A.cs");

        Assert.That(file.Dependencies.Select(dependency => (dependency.Kind, dependency.Target)), Is.EqualTo(new[]
        {
            (DependencyKind.Using, "LouisAgent.Core.Config"),
            (DependencyKind.GlobalUsing, "LouisAgent.Core.Hosting"),
            (DependencyKind.AliasUsing, "LouisAgent.Packs.Web.Pages"),
            (DependencyKind.StaticUsing, "LouisAgent.Packs.Docs.DocTools"),
        }));
    }

    /// <summary>A using says the file and the line it is on.</summary>
    [Test]
    public void AUsing_SaysItsFileAndLine()
    {
        var file = CodeFile.Parse("\nusing LouisAgent.Core.Config;\n", "Agent/A.cs");

        Assert.That(file.Dependencies.Single().Where, Is.EqualTo("Agent/A.cs:2"));
    }

    /// <summary>A using a string holds, or a comment, a doc comment or a disabled block, is no dependency.</summary>
    [Test]
    public void AUsingInAStringOrAComment_IsNoDependency()
    {
        var file = CodeFile.Parse(
            """
            // using LouisAgent.Packs.Web;
            /* using LouisAgent.Packs.Git; */
            #if NEVER
            using LouisAgent.Packs.Docs;
            #endif

            namespace LouisAgent.Core.Agent;

            /// <summary>Says <c>using LouisAgent.Packs.Site;</c>.</summary>
            public static class Sample
            {
                public const string Text = "using LouisAgent.Packs.Leads;";
            }
            """, "Agent/Sample.cs");

        Assert.That(file.Dependencies, Is.Empty);
    }

    /// <summary>A file-scoped and a block namespace are both read, and a file without one has none.</summary>
    [TestCase("namespace LouisAgent.Core.Agent;", "LouisAgent.Core.Agent")]
    [TestCase("namespace LouisAgent.Core.Agent { class A { } }", "LouisAgent.Core.Agent")]
    [TestCase("class A { }", null)]
    public void TheNamespace_IsRead_FileScopedOrBlock(string source, string? expected)
    {
        Assert.That(CodeFile.Parse(source, "A.cs").Namespace, Is.EqualTo(expected));
    }

    /// <summary>
    /// Every type outside another counts, a record, an enum and a delegate too, and a nested one doesn't.
    /// </summary>
    [Test]
    public void TheTopLevelTypes_AreTheOnesOutsideAnother()
    {
        var file = CodeFile.Parse(
            """
            namespace LouisAgent.Core.Agent;

            public sealed class Outer
            {
                private sealed record Inner;
            }

            internal enum Kind { One }

            public delegate void Ran();

            file readonly record struct Point(int X);
            """, "Agent/Outer.cs");

        Assert.That(file.TopLevelTypes, Is.EqualTo(new[] { "Outer", "Kind", "Ran", "Point" }));
    }
}
