using LouisAgent.Accounts.Contracts;
using LouisAgent.Web.Accounts.Client.TwoFactor;

namespace LouisAgent.Web.Accounts.Tests.Client.TwoFactor;

/// <summary>One box, two kinds of code: the digits go as the app's code, a dashed code as a recovery code.</summary>
public class SecondStepTests
{
    [Test]
    public void SixDigits_GoAsTheAppsCode() =>
        Assert.That(SecondStep.Of("ann@x.test", "pw", " 123456 "),
            Is.EqualTo(new LoginBody("ann@x.test", "pw", TwoFactorCode: "123456")));

    [Test]
    public void ADashedCode_GoesAsARecoveryCode() =>
        Assert.That(SecondStep.Of("ann@x.test", "pw", "QW3RT-7YUIO"),
            Is.EqualTo(new LoginBody("ann@x.test", "pw", TwoFactorRecoveryCode: "QW3RT-7YUIO")));

    /// <summary>A code with no email or password beside it is split the same way.</summary>
    [Test]
    public void ACodeAlone_GoesInTheFieldForItsKind() =>
        Assert.Multiple(() =>
        {
            Assert.That(SecondStep.Of(" 123456 "), Is.EqualTo(new ExternalCodeBody(TwoFactorCode: "123456")));
            Assert.That(SecondStep.Of(" QW3RT-7YUIO "),
                Is.EqualTo(new ExternalCodeBody(TwoFactorRecoveryCode: "QW3RT-7YUIO")));
        });
}
