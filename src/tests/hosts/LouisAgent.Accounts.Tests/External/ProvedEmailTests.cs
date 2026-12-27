using System.Security.Claims;
using LouisAgent.Accounts.External;
using LouisAgent.Accounts.External.Providers;

namespace LouisAgent.Accounts.Tests.External;

/// <summary>
/// Which email a sign-in proves, by each provider's own rule, read from what its real handler hands on when it is
/// fed an answer in the shape the provider documents.
/// </summary>
public class ProvedEmailTests
{
    private static readonly ProviderKeys Keys = new()
    {
        ClientId = "id",
        ClientSecret = "secret"
    };

    /// <summary>The claims an id token of LinkedIn's always has.</summary>
    private static readonly Dictionary<string, object> LinkedInToken = new() { ["sub"] = "782bbtaQ" };

    /// <summary>
    /// Google speaks for a Gmail address, and for a verified one of a Workspace domain, which it names in
    /// <c>hd</c>; for any other address it proves nothing.
    /// </summary>
    [TestCase("""{"sub":"1","email":"ann@gmail.com","email_verified":true}""", "ann@gmail.com",
        TestName = "Google_ProvesAGmailAddress")]
    [TestCase("""{"sub":"1","email":"Ann@GMAIL.com","email_verified":true}""", "Ann@GMAIL.com",
        TestName = "Google_ProvesAGmailAddress_WhateverItsCase")]
    [TestCase("""{"sub":"1","email":"ann@acme.example","email_verified":true,"hd":"acme.example"}""",
        "ann@acme.example", TestName = "Google_ProvesAWorkspaceAddress")]
    [TestCase("""{"sub":"1","email":"ann@acme.example","email_verified":false,"hd":"acme.example"}""", null,
        TestName = "Google_AWorkspaceAddressNotVerified_IsNotProved")]
    [TestCase("""{"sub":"1","email":"ann@acme.example","hd":"acme.example"}""", null,
        TestName = "Google_AWorkspaceAddressWithNoMark_IsNotProved")]
    [TestCase("""{"sub":"1","email":"ann@acme.example","email_verified":true}""", null,
        TestName = "Google_AnotherAddress_IsNotProved")]
    [TestCase("""{"sub":"1","email":"ann@notgmail.com","email_verified":true}""", null,
        TestName = "Google_ADomainEndingInGmail_IsNotProved")]
    [TestCase("""{"sub":"1","email":"ann@gmail.com.example","email_verified":true}""", null,
        TestName = "Google_ADomainStartingWithGmail_IsNotProved")]
    [TestCase("""{"sub":"1","email_verified":true,"hd":"acme.example"}""", null,
        TestName = "Google_WithNoEmail_ProvesNone")]
    public async Task Google(string answer, string? proved)
    {
        var google = new GoogleProvider(Keys);

        var person = await ProviderRoundTrip.ComeBackAsync(google, answer);

        Assert.That(google.FindProvedEmail(person), Is.EqualTo(proved));
    }

    /// <summary>LinkedIn proves its member's email only when it says it verified it.</summary>
    [TestCase("""{"sub":"782bbtaQ","email":"doe@email.com","email_verified":true}""", "doe@email.com",
        TestName = "LinkedIn_ProvesAVerifiedEmail")]
    [TestCase("""{"sub":"782bbtaQ","email":"doe@email.com","email_verified":"true"}""", "doe@email.com",
        TestName = "LinkedIn_ProvesAVerifiedEmail_WithTheMarkAsText")]
    [TestCase("""{"sub":"782bbtaQ","email":"doe@email.com","email_verified":false}""", null,
        TestName = "LinkedIn_AnEmailNotVerified_IsNotProved")]
    [TestCase("""{"sub":"782bbtaQ","email":"doe@email.com"}""", null,
        TestName = "LinkedIn_AnEmailWithNoMark_IsNotProved")]
    [TestCase("""{"sub":"782bbtaQ","email_verified":true}""", null, TestName = "LinkedIn_WithNoEmail_ProvesNone")]
    public async Task LinkedIn(string answer, string? proved)
    {
        var linkedIn = new LinkedInProvider(Keys);

        var person = await ProviderRoundTrip.ComeBackAsync(linkedIn, answer, LinkedInToken);

        Assert.That(linkedIn.FindProvedEmail(person), Is.EqualTo(proved));
    }

    /// <summary>
    /// LinkedIn may say the email in its id token too. The two together prove it only when they name one address and
    /// neither leaves it unverified.
    /// </summary>
    [TestCase("doe@email.com", true, "doe@email.com", TestName = "LinkedIn_TheTokenAndTheData_Agree")]
    [TestCase("doe@email.com", false, null, TestName = "LinkedIn_TheToken_SaysNotVerified")]
    [TestCase("other@email.com", true, null, TestName = "LinkedIn_TheTokenAndTheData_NameTwoEmails")]
    public async Task LinkedInsToken(string tokenEmail, bool verified, string? proved)
    {
        var linkedIn = new LinkedInProvider(Keys);
        var token = new Dictionary<string, object>(LinkedInToken)
        {
            ["email"] = tokenEmail,
            ["email_verified"] = verified
        };

        var person = await ProviderRoundTrip.ComeBackAsync(linkedIn,
            """{"sub":"782bbtaQ","email":"doe@email.com","email_verified":true}""", token);

        Assert.That(linkedIn.FindProvedEmail(person), Is.EqualTo(proved));
    }

    /// <summary>LinkedIn's email comes under the name every provider's does, where the callback reads it.</summary>
    [Test]
    public async Task LinkedInsEmail_IsHandedOnUnderTheCommonName()
    {
        var person = await ProviderRoundTrip.ComeBackAsync(new LinkedInProvider(Keys),
            """{"sub":"782bbtaQ","email":"doe@email.com","email_verified":true}""", LinkedInToken);

        Assert.That(person.FindFirstValue(ClaimTypes.Email), Is.EqualTo("doe@email.com"));
    }

    /// <summary>
    /// Microsoft's email is handed on, and never proved, whatever else its answer says.
    /// </summary>
    [TestCase("""{"id":"9","mail":"ann@acme.example","userPrincipalName":"ann@acme.onmicrosoft.example"}""",
        "ann@acme.example", TestName = "Microsoft_ItsMail_IsNotProved")]
    [TestCase("""{"id":"9","mail":null,"userPrincipalName":"ann@gmail.com"}""", "ann@gmail.com",
        TestName = "Microsoft_ItsSignInName_IsNotProved")]
    [TestCase("""{"id":"9","mail":"ann@acme.example","email_verified":true,"hd":"acme.example"}""",
        "ann@acme.example", TestName = "Microsoft_WithAnothersMarks_IsNotProved")]
    public async Task Microsoft(string answer, string email)
    {
        var microsoft = new MicrosoftProvider(Keys);

        var person = await ProviderRoundTrip.ComeBackAsync(microsoft, answer);

        Assert.Multiple(() =>
        {
            Assert.That(person.FindFirstValue(ClaimTypes.Email), Is.EqualTo(email), "it is handed on");
            Assert.That(microsoft.FindProvedEmail(person), Is.Null);
        });
    }
}
