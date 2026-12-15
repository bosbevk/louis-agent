namespace LouisAgent.Core.Tests.Audit.Mongo;

/// <summary>
/// The audit record's MongoDB setup, a script a person runs as the database's admin: the store's user's password is
/// only ever typed at mongosh's prompt, never handed to the script, and a second run sets the role's privileges in a
/// way both MongoDB and Azure DocumentDB accept.
/// </summary>
public class AuditMongoSetupScriptTests
{
    private static string Script =>
        File.ReadAllText(Path.Combine(TestPaths.RepoRoot,
            "src/engine/LouisAgent.Core.Audit.Mongo/Setup/audit-mongo-setup.js"));

    /// <summary>The script takes no password, not even as a choice, and asks for one when it makes the user.</summary>
    [Test]
    public void TheScript_TakesNoPassword_AndAsksForOne()
    {
        string script = Script;

        Assert.Multiple(() =>
        {
            Assert.That(script, Does.Not.Match(@"\bpassword\b"), "a password handed to the script");
            Assert.That(script, Does.Contain("pwd: passwordPrompt()"), "the prompt the user's password is typed at");
        });
    }

    /// <summary>A role that is already there gains its privileges by a grant, since DocumentDB has no updateRole.</summary>
    [Test]
    public void AnExistingRole_IsGrantedItsPrivileges_NeverUpdated()
    {
        string script = Script;

        Assert.Multiple(() =>
        {
            Assert.That(script, Does.Not.Contain("updateRole"), "a command DocumentDB doesn't have");
            Assert.That(script, Does.Contain("grantPrivilegesToRole(role, privileges)"), "the grant both accept");
        });
    }
}
