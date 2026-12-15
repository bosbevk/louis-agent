using System.Text.RegularExpressions;
using LouisAgent.Testing;
using MongoDB.Bson;
using static LouisAgent.Core.Audit.Mongo.IntegrationTests.Proof.AuditCollections;

namespace LouisAgent.Core.Audit.Mongo.IntegrationTests.Proof;

/// <summary>
/// The privileges the person's setup script grants the store's role are the ones the tests prove the store needs, so a
/// proof on the tests' user holds for the user the setup makes. It reads the script alone, and needs no server.
/// </summary>
public partial class SetupScriptPrivilegesTests
{
    /// <summary>The database name the script's privileges are read for.</summary>
    private const string Database = "audit_store";

    /// <summary>The script's names for the database and its two collections, and what each stands for.</summary>
    private static readonly Dictionary<string, string> ScriptNames = new(StringComparer.Ordinal)
    {
        ["database"] = Database,
        ["lines"] = LinesCollection,
        ["writers"] = WritersCollection
    };

    /// <summary>The script's privileges are, in order, the ones the tests' store user holds.</summary>
    [Test]
    public void TheScriptsPrivileges_AreTheOnesTheTestsProve()
    {
        string script = File.ReadAllText(Path.Combine(TestPaths.RepoRoot,
            "src/engine/LouisAgent.Core.Audit.Mongo/Setup/audit-mongo-setup.js"));

        BsonArray granted = [.. PrivilegePattern().Matches(script).Select(Read)];

        Assert.That(granted.ToJson(), Is.EqualTo(StoreUser.TheStoresPrivileges(Database).ToJson()));
    }

    /// <summary>One privilege of the script as the server keeps it, its names put for what they stand for.</summary>
    private static BsonDocument Read(Match privilege)
    {
        string[] actions = [.. ActionPattern().Matches(privilege.Groups["actions"].Value).Select(action => action.Groups[1].Value)];
        return StoreUser.Privilege(ScriptNames[privilege.Groups["db"].Value],
            ScriptNames[privilege.Groups["collection"].Value], actions);
    }

    /// <summary>A privilege in the script: its resource's database and collection, and its actions.</summary>
    [GeneratedRegex(@"\{\s*resource:\s*\{\s*db:\s*(?<db>\w+),\s*collection:\s*(?<collection>\w+)\s*\},\s*actions:\s*\[(?<actions>[^\]]*)\]\s*\}")]
    private static partial Regex PrivilegePattern();

    /// <summary>One quoted action in a privilege's list.</summary>
    [GeneratedRegex(@"'(\w+)'")]
    private static partial Regex ActionPattern();
}
