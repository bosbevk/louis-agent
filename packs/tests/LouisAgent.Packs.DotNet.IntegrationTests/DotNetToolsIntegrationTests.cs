using LouisAgent.Abstractions.Tools;
using LouisAgent.Packs.DotNet;
using LouisAgent.Testing.Secrets;

namespace LouisAgent.Packs.DotNet.IntegrationTests;

[Category("Integration")]
public class DotNetToolsIntegrationTests
{
    private string _root = null!;

    private DotNetTools _tools = null!;

    [SetUp]
    public void SetUp()
    {
        _root = Directory.CreateTempSubdirectory("dotnet-tools-").FullName;
        _tools = new DotNetTools(_root, ChildAccount.Host);
    }

    [TearDown]
    public void TearDown()
    {
        try
        {
            Directory.Delete(_root, recursive: true);
        }
        catch (IOException)
        {
            /* build servers may hold files briefly */
        }
    }

    /// <summary>A link inside the workspace to a folder outside it is not listed through.</summary>
    [Test]
    public void ListingProjects_DoesNotFollowALink_OutOfTheWorkspace()
    {
        string outside = Directory.CreateTempSubdirectory("dotnet-outside-").FullName;
        File.WriteAllText(Path.Combine(outside, "Secret.csproj"), "<Project />");
        File.WriteAllText(Path.Combine(_root, "Inside.csproj"), "<Project />");
        string link = Path.Combine(_root, "linked");
        FolderLink.Make(link, outside);

        try
        {
            Assert.That(_tools.DotNetListProjects(), Is.EqualTo("Inside.csproj"));
        }
        finally
        {
            FolderLink.Remove(link);
            Directory.Delete(outside, recursive: true);
        }
    }

    [Test]
    public void DotNetBuild_ReportsCompileErrorWithLocation()
    {
        WriteConsoleApp("App", "class Program { static void Main() { int x = } }");

        var result = _tools.DotNetBuild("App");

        Assert.That(result, Does.StartWith("FAILED"));
        Assert.That(result, Does.Match(@"Program\.cs\(1,\d+\): error CS\d+"));
    }

    [Test]
    public void DotNetRun_ReturnsOutputAndUnhandledExceptionStackTrace()
    {
        WriteConsoleApp("App", """
                               System.Console.WriteLine("hello " + args[0] + " " + System.Console.ReadLine());
                               throw new System.InvalidOperationException("boom");
                               """);

        var result = _tools.DotNetRun("App/App.csproj", "\"big world\"", standardInput: "from stdin");

        Assert.That(result, Does.Contain("hello big world from stdin"));
        Assert.That(result, Does.Contain("InvalidOperationException: boom"));
        Assert.That(result, Does.Not.Contain("Exit code: 0"));
    }

    [Test]
    public void DotNetListProjects_FindsProjectsAndSkipsBuildOutput()
    {
        WriteConsoleApp("App", "System.Console.WriteLine();");
        Directory.CreateDirectory(Path.Combine(_root, "App", "obj"));
        File.WriteAllText(Path.Combine(_root, "App", "obj", "Generated.csproj"), "<Project />");

        var result = _tools.DotNetListProjects();

        Assert.That(result, Does.Contain(Path.Combine("App", "App.csproj")));
        Assert.That(result, Does.Not.Contain("Generated.csproj"));
    }

    /// <summary>A small console app in the workspace, with the program given.</summary>
    private void WriteConsoleApp(string name, string program)
    {
        string dir = Directory.CreateDirectory(Path.Combine(_root, name)).FullName;
        File.WriteAllText(Path.Combine(dir, $"{name}.csproj"), """
                                                               <Project Sdk="Microsoft.NET.Sdk">
                                                                 <PropertyGroup>
                                                                   <OutputType>Exe</OutputType>
                                                                   <TargetFramework>net11.0</TargetFramework>
                                                                   <Nullable>disable</Nullable>
                                                                 </PropertyGroup>
                                                               </Project>
                                                               """);
        File.WriteAllText(Path.Combine(dir, "Program.cs"), program);
    }
}
