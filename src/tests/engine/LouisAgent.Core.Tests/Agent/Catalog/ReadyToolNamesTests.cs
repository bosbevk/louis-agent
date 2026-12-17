using LouisAgent.Abstractions.Packs;
using LouisAgent.Core.Agent.Catalog;
using LouisAgent.Core.Agent.Toolsets;

namespace LouisAgent.Core.Tests.Agent.Catalog;

/// <summary>
/// The names a toolset states for tools it hands over already made count in the catalogue like the names of its
/// methods: they are listed, found, and refused when another toolset or the engine has the same one.
/// </summary>
public class ReadyToolNamesTests
{
    /// <summary>A toolset that hands over made tools it names, and no tool class.</summary>
    private static PackToolset Ready(string name, params string[] tools) =>
        new(name, $"The {name} toolset", Skill: null, MissingSettings: _ => [], CreateTools: _ => [],
            ToolNames: tools);

    private static AgentCatalog Catalog(params PackToolset[] toolsets) =>
        new([], [new FakePack("ready", toolsets)]);

    /// <summary>The stated names are in the catalogue, found by toolset, and listed for a lookup agent.</summary>
    [Test]
    public void AStatedName_IsInTheCatalogue()
    {
        var catalog = Catalog(Ready("gate", "gate_look", "gate_turn"));
        ToolsetDefinition gate = catalog.Toolsets.Single(toolset => toolset.Name == "gate");

        Assert.Multiple(() =>
        {
            Assert.That(catalog.ToolNames, Does.Contain("gate_look").And.Contain("gate_turn"));
            Assert.That(catalog.ToolsetOf("gate_look"), Is.EqualTo("gate"));
            Assert.That(catalog.ToolNamesOf([gate]), Is.EquivalentTo(new[] { "gate_look", "gate_turn" }));
        });
    }

    /// <summary>A name two toolsets state stops the start, naming both.</summary>
    [Test]
    public void ANameTwoToolsetsState_StopsTheStart()
    {
        var error = Assert.Throws<AgentCatalogException>(() =>
            Catalog(Ready("gate", "shared_look"), Ready("barn", "shared_look")))!;

        Assert.That(error.Message, Does.Contain("shared_look").And.Contain("gate").And.Contain("barn"));
    }

    /// <summary>A stated name that a tool method of another toolset has is refused, case ignored.</summary>
    [Test]
    public void AStatedName_ThatAMethodHas_StopsTheStart()
    {
        var error = Assert.Throws<AgentCatalogException>(() =>
            Catalog(Ready("gate", "findfakeproducts"), FakePack.Toolset("shop", typeof(FakeShopTools),
                _ => [new FakeShopTools()])))!;

        Assert.That(error.Message, Does.Contain("FindFakeProducts").And.Contain("gate").And.Contain("shop"));
    }

    /// <summary>A stated name that is one of the engine's own is refused.</summary>
    [Test]
    public void AStatedName_ThatIsTheEnginesOwn_StopsTheStart()
    {
        var error = Assert.Throws<AgentCatalogException>(() => Catalog(Ready("gate", "UseSkill")))!;

        Assert.That(error.Message, Does.Contain("UseSkill"));
    }
}
