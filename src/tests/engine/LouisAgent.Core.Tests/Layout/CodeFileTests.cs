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

    /// <summary>
    /// A using in any branch a build could compile counts: the one under a symbol, its <c>#else</c>, and one that
    /// needs one symbol on and another off.
    /// </summary>
    [Test]
    public void AUsingInAnyConditionalBranch_Counts()
    {
        var file = CodeFile.Parse(
            """
            #if DEBUG
            using LouisAgent.Core.Hosting;
            #else
            using LouisAgent.Core.Agent;
            #endif
            #if DEBUG && !TRACE
            using LouisAgent.Packs.Web;
            #endif

            namespace LouisAgent.Core.Config;
            """, "Config/Sample.cs");

        Assert.That(file.Dependencies.Select(dependency => dependency.Target), Is.EquivalentTo(new[]
        {
            "LouisAgent.Core.Hosting", "LouisAgent.Core.Agent", "LouisAgent.Packs.Web"
        }));
    }

    /// <summary>An <c>#elif</c> branch is read too, beside its <c>#if</c> and its <c>#else</c>.</summary>
    [Test]
    public void AUsingUnderAnElif_Counts()
    {
        var file = CodeFile.Parse(
            """
            #if RELEASE
            using LouisAgent.Core.Hosting;
            #elif STAGING
            using LouisAgent.Core.Agent;
            #else
            using LouisAgent.Core.Config;
            #endif

            namespace LouisAgent.Core.Config;
            """, "Config/Sample.cs");

        Assert.That(file.Dependencies.Select(dependency => dependency.Target), Is.EquivalentTo(new[]
        {
            "LouisAgent.Core.Hosting", "LouisAgent.Core.Agent", "LouisAgent.Core.Config"
        }));
    }

    /// <summary>
    /// A namespace under a branch is read in every build: each distinct one counts, and a build that declares none
    /// gives none.
    /// </summary>
    [Test]
    public void ANamespaceUnderEachBranch_IsRead()
    {
        var file = CodeFile.Parse(
            """
            #if DEBUG
            namespace LouisAgent.Core.Hosting;
            #elif TRACE
            #else
            namespace LouisAgent.Core.Agent;
            #endif
            """, "Agent/Sample.cs");

        Assert.That(file.Namespaces,
            Is.EquivalentTo(new[] { "LouisAgent.Core.Agent", "LouisAgent.Core.Hosting", null }));
    }

    /// <summary>
    /// A file whose branches name more symbols than can be read in every combination fails, and says so, rather than
    /// passing on the branches it did not read.
    /// </summary>
    [Test]
    public void AFileWithTooManySymbols_Fails_AndSaysSo()
    {
        string source = string.Join("\n", Enumerable.Range(1, 7).Select(n => $"#if S{n}\n#endif"));

        Assert.That(() => CodeFile.Parse(source, "A.cs"),
            Throws.InvalidOperationException.With.Message.Contains("A.cs"));
    }

    /// <summary>A using a string holds, or a comment or a doc comment, is no dependency.</summary>
    [Test]
    public void AUsingInAStringOrAComment_IsNoDependency()
    {
        var file = CodeFile.Parse(
            """
            // using LouisAgent.Packs.Web;
            /* using LouisAgent.Packs.Git; */

            namespace LouisAgent.Core.Agent;

            /// <summary>Says <c>using LouisAgent.Packs.Site;</c>.</summary>
            public static class Sample
            {
                public const string Text = "using LouisAgent.Packs.Leads;";
            }
            """, "Agent/Sample.cs");

        Assert.That(file.Dependencies, Is.Empty);
    }

    /// <summary>
    /// A name written out in full counts wherever code names a type: a field, a new, a typeof, an attribute, a generic
    /// argument and a static call, each once a line, by the whole name as written.
    /// </summary>
    [Test]
    public void ANameWrittenOutInCode_Counts_WithNoUsing()
    {
        var file = CodeFile.Parse(
            """
            namespace LouisAgent.Core.Agent;

            [LouisAgent.Packs.Site.Marked]
            public sealed class Sample
            {
                private LouisAgent.Packs.Web.Pages.Reader _reader = new LouisAgent.Packs.Web.Pages.Reader();
                private readonly Type _type = typeof(LouisAgent.Packs.Git.GitTools);
                private readonly List<LouisAgent.Packs.Leads.Lead> _leads = [];
                public string Read() => LouisAgent.Packs.Docs.DocTools.Read();
            }
            """, "Agent/Sample.cs");

        Assert.That(file.Dependencies.Where(d => d.Kind == DependencyKind.QualifiedName).Select(d => d.Target),
            Is.EqualTo(new[]
            {
                "LouisAgent.Packs.Site.Marked", "LouisAgent.Packs.Web.Pages.Reader", "LouisAgent.Packs.Git.GitTools",
                "LouisAgent.Packs.Leads.Lead",
                "LouisAgent.Packs.Docs.DocTools.Read",
            }));
    }

    /// <summary>
    /// A name a string, a doc comment's cref, a using or the namespace holds is no written-out name in code, and
    /// neither is one that only starts like ours.
    /// </summary>
    [Test]
    public void ANameInAStringOrACref_IsNoDependency()
    {
        var file = CodeFile.Parse(
            """
            using LouisAgent.Core.Config;

            namespace LouisAgent.Core.Agent;

            /// <summary>Reads <see cref="LouisAgent.Packs.Web.Pages.Reader"/>.</summary>
            public sealed class Sample
            {
                public string[] Names = ["LouisAgent.Packs.Web", $"LouisAgent.Packs.{nameof(Sample)}"];
                public System.Text.StringBuilder Text = new();
                public Louis.Agent.Thing Other = null!;
            }
            """, "Agent/Sample.cs");

        Assert.That(file.Dependencies.Where(d => d.Kind == DependencyKind.QualifiedName), Is.Empty);
    }

    /// <summary>
    /// A file that names ProcessStartInfo and sets an Arguments property builds a command line as one string; a
    /// comparison isn't a set, and an Arguments in a file with no process is someone else's.
    /// </summary>
    [TestCase("var start = new ProcessStartInfo { Arguments = line };", true)]
    [TestCase("var start = new ProcessStartInfo(); start.Arguments = line;", true)]
    [TestCase("var start = new ProcessStartInfo(); bool same = start.Arguments == line;", false)]
    [TestCase("var call = new ToolCall { Arguments = line };", false)]
    public void SettingAProcessArguments_IsFound(string statement, bool sets)
    {
        var file = CodeFile.Parse($$"""
            namespace LouisAgent.Core.Agent;

            public static class Runner
            {
                public static void Run(string line) { {{statement}} }
            }
            """, "Agent/Runner.cs");

        Assert.That(file.SetsProcessArguments, Is.EqualTo(sets));
    }

    /// <summary>
    /// A file that makes a ProcessStartInfo, or starts a program by its name, builds its own process start; one that
    /// starts what <c>ProcessRunner</c> built, or names the type only, doesn't.
    /// </summary>
    [TestCase("var start = new ProcessStartInfo(\"git\");", true)]
    [TestCase("ProcessStartInfo start = new() { FileName = \"git\" };", true)]
    [TestCase("using var process = Process.Start(\"git\", \"status\");", true)]
    [TestCase("using var process = Process.Start(ProcessRunner.CreateStartInfo(\"git\", [], \".\", account));", false)]
    [TestCase("ProcessStartInfo? start = null;", false)]
    [TestCase("using var process = new Process { StartInfo = { FileName = \"git\" } };", true)]
    [TestCase("var process = new Process(); process.StartInfo.FileName = \"git\";", true)]
    [TestCase("using var process = System.Diagnostics.Process.Start(\"git\");", true)]
    [TestCase("using var process = new Process { StartInfo = ProcessRunner.CreateStartInfo(\"git\", [], \".\", account) };",
        false)]
    public void BuildingAProcessStart_IsFound(string statement, bool builds)
    {
        var file = CodeFile.Parse($$"""
            namespace LouisAgent.Api.Git;

            public static class Runner
            {
                public static void Run(ChildAccount account) { {{statement}} }
            }
            """, "Git/Runner.cs");

        Assert.That(file.BuildsAProcessStart, Is.EqualTo(builds));
    }

    /// <summary>
    /// The reader's contract for namespaces: every namespace that holds a member counts, in full as the compiler names
    /// it, each once. A block that holds only other namespaces is no namespace of the file's own, and none counts when
    /// code sits outside every namespace or the file declares none.
    /// </summary>
    [TestCase("namespace A.B;", new[] { "A.B" }, TestName = "file-scoped")]
    [TestCase("namespace A.B; class X { }", new[] { "A.B" }, TestName = "file-scoped with a type")]
    [TestCase("namespace A.B { class X { } }", new[] { "A.B" }, TestName = "a block")]
    [TestCase("namespace A { namespace B { class X { } } }", new[] { "A.B" },
        TestName = "nested, the outer only nests")]
    [TestCase("namespace A { class X { } namespace B { } }", new[] { "A", "A.B" },
        TestName = "nested, the outer holds a type")]
    [TestCase("namespace A { enum E { One } namespace B { } }", new[] { "A", "A.B" },
        TestName = "nested, the outer holds an enum")]
    [TestCase("namespace A { } namespace B { class X { } }", new[] { "A", "B" }, TestName = "siblings")]
    [TestCase("namespace A { namespace B { } } namespace C { }", new[] { "A.B", "C" },
        TestName = "nested beside a sibling")]
    [TestCase("class X { } namespace A { }", new[] { "A", null }, TestName = "a type outside beside a namespace")]
    [TestCase("class X { }", new string?[] { null }, TestName = "no namespace")]
    [TestCase("", new string?[] { null }, TestName = "an empty file")]
    public void TheNamespaceReader_ReadsEveryLegalShape(string source, string?[] expected)
    {
        Assert.That(CodeFile.Parse(source, "A.cs").Namespaces, Is.EquivalentTo(expected));
    }

    /// <summary>
    /// Every type outside another counts, a record, an enum and a delegate too, and a nested one doesn't; the types
    /// that hold code are the classes, records, structs and interfaces, the nested one among them.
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

        Assert.Multiple(() =>
        {
            Assert.That(file.TopLevelTypes, Is.EqualTo(new[] { "Outer", "Kind", "Ran", "Point" }));
            Assert.That(file.CodeTypes, Is.EqualTo(new[] { "Outer", "Inner", "Point" }));
        });
    }
}
