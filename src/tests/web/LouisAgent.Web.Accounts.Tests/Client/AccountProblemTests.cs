using LouisAgent.Accounts.Contracts.Refusals;
using LouisAgent.Web.Accounts.Client;

namespace LouisAgent.Web.Accounts.Tests.Client;

/// <summary>A problem document reads as its code and its messages; anything else reads as nothing.</summary>
public class AccountProblemTests
{
    [Test]
    public void ARefusedSignIn_HasItsCode()
    {
        var problem =
            AccountProblem.Read(
                """{"type":"https://tools.ietf.org/html/rfc9110#section-15.5.2","title":"Unauthorized","status":401,"detail":"LockedOut"}""");

        Assert.That(problem, Is.EqualTo(new AccountProblem("LockedOut", [])));
    }

    [Test]
    public void ABodyThatDidNotPass_HasEveryMessage_InOrder()
    {
        var problem = AccountProblem.Read(
            """{"title":"One or more validation errors occurred.","status":400,"errors":{"PasswordTooShort":["Passwords must be at least 6 characters."],"PasswordRequiresDigit":["Passwords must have at least one digit ('0'-'9')."]}}""");

        Assert.That(problem.Errors,
            Is.EqualTo(new[]
            {
                "Passwords must be at least 6 characters.", "Passwords must have at least one digit ('0'-'9')."
            }));
        Assert.That(problem.Detail, Is.Null);
    }

    /// <summary>
    /// A refusal of ours is told by its name, from every other one and from a failure that says nothing.
    /// </summary>
    [TestCase("""{"status":400,"errors":{"SecondStepNeeded":["First."]}}""", AccountRefusal.SecondStepNeeded)]
    [TestCase("""{"status":404,"detail":"NoProductHere"}""", AccountRefusal.NoProductHere)]
    [TestCase("""{"status":400,"errors":{"AuthenticatorCodeWrong":["Not the code."]}}""", null)]
    [TestCase("""{"status":401,"detail":"LockedOut"}""", null)]
    [TestCase("", null)]
    public void ARefusalOfOurs_IsToldByItsName(string body, AccountRefusal? expected)
    {
        var problem = AccountProblem.Read(body);

        Assert.That(Enum.GetValues<AccountRefusal>().Where(problem.Is),
            Is.EqualTo(expected is { } one ? [one] : Array.Empty<AccountRefusal>()));
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("not json")]
    [TestCase("[1,2]")]
    [TestCase("""{"detail":5,"errors":"x"}""")]
    public void AnythingElse_ReadsAsNothing(string? body) =>
        Assert.That(AccountProblem.Read(body), Is.EqualTo(AccountProblem.None));
}
