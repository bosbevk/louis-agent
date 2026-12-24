using System.Reflection;
using LouisAgent.Cli.Lines;
using LouisAgent.Cli.Looks;

namespace LouisAgent.Cli.Tests;

/// <summary>
/// The terminal's host has one way in: a program names its parts on the builder and runs the host it made, on every
/// toolset or on the ones it names.
/// </summary>
public class OneWayInTests
{
    /// <summary>
    /// The host's only public calls are the builder's run and the same run on named toolsets, whose list no program
    /// can leave out by accident.
    /// </summary>
    [Test]
    public void TheHost_OffersOnlyTheBuildersRun_AndTheSameOnNamedToolsets()
    {
        var calls = typeof(CliHost).GetMethods(BindingFlags.Public | BindingFlags.Static).Select(Describe);

        Assert.That(calls, Is.EquivalentTo(new[]
        {
            "RunCliAsync(host, args)",
            "RunCliAsync(host, args, toolsets, opening?, look?)"
        }));
    }

    /// <summary>
    /// The package shows a program the host, the part it can name on the builder, the lines it can show with it and the
    /// look it gives, and no other type. So what the chat is made of, its words too, can change without breaking a
    /// program built on it.
    /// </summary>
    [Test]
    public void ThePackage_ShowsAProgramTheHostItsPartItsLinesAndItsLookAlone() =>
        Assert.That(typeof(CliHost).Assembly.GetExportedTypes(), Is.EquivalentTo(new[]
        {
            typeof(CliHost), typeof(ChatLinesPart), typeof(ChatLines), typeof(ChatLine), typeof(CliLook),
            typeof(CliStatus), typeof(CliStatusLevel)
        }));

    /// <summary>
    /// A program is handed its lines and makes none itself, since one that it made would belong to no chat.
    /// </summary>
    [Test]
    public void Lines_AreHandedOut_AndNeverMade([Values(typeof(ChatLines), typeof(ChatLine))] Type lines) =>
        Assert.That(lines.GetConstructors(), Is.Empty);

    /// <summary>A method's name and its parameters, a question mark after one a caller may leave out.</summary>
    private static string Describe(MethodInfo method)
    {
        var parameters = method.GetParameters().Select(given => $"{given.Name}{(given.IsOptional ? "?" : "")}");
        return $"{method.Name}({string.Join(", ", parameters)})";
    }
}
