using LouisAgent.Api.Testing;
using LouisAgent.Core.Prompting;
using LouisAgent.Testing;

/// <summary>
/// The budgets' route tests open a visitor's session (F7.1 step 16), so they register the test agent's prompts and
/// its packs' before the first prompt is read, as a host does with the identities it runs and as the API's own tests
/// do (<c>ApiTestPrompts</c>).
/// </summary>
[SetUpFixture]
public class BudgetsTestPrompts
{
    /// <summary>Registers the test agent's prompts and the packs' before any test reads one.</summary>
    [OneTimeSetUp]
    public void Register() => SkillFileSource.Use(
    [
        TestAgent.Identity.Prompts,
        TestTools.WebPack.Prompts,
        TestTools.Pack.Prompts,
        TestTools.CalculatorPack.Prompts
    ]);
}
