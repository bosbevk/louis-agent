using LouisAgent.Web.Accounts.Components.Operators;
using LouisAgent.Web.Accounts.Pages;
using LouisAgent.Web.Accounts.Pages.Tenants;
using LouisAgent.Web.Accounts.Text;

namespace LouisAgent.Web.Accounts.Tests.Failures;

/// <summary>Every button of the accounts that calls the API.</summary>
internal static class Presses
{
    private const string Email = "ann@x.test", Password = "Passw0rd!long", Code = "123456";

    private static readonly AccountText Text = new();

    private static readonly Step SignIn = new(Text.SignIn, (Text.Email, Email), (Text.Password, Password));

    private static readonly Step Register = new(Text.Register, (Text.Email, Email), (Text.Password, Password),
        (Text.ConfirmPassword, Password));

    private static readonly Step TurnOn = new(Text.TurnOn, (Text.AuthenticatorCode, Code));

    private static readonly Step AddPasskey = new(Text.AddPasskey, (Text.PasskeyName, "Phone"));

    public static IEnumerable<Press> All => [.. OnTheSignInPages, .. OnTheProfile, .. ForTenants, .. ForTheOperator];

    private static IEnumerable<Press> OnTheSignInPages =>
    [
        new("sign in", typeof(LoginPage), "/account/login", SignIn),
        new("sign in, then read who", typeof(LoginPage), "/account/me", SignIn),
        new("sign in with a code", typeof(LoginPage), "/account/external/code",
            new Step(Text.SignIn, (Text.AuthenticatorCode, Code))) { Address = "login?step=code" },
        new("ask for a passkey", typeof(LoginPage), "/account/passkeys/request-options",
            new Step(Text.SignInWithPasskey)),
        new("sign in with a passkey", typeof(LoginPage), "/account/passkeys/login",
            new Step(Text.SignInWithPasskey)),
        new("register", typeof(RegisterPage), "/account/register", Register),
        new("send the confirmation again", typeof(RegisterPage), "/account/resendConfirmationEmail", Register,
            new Step(Text.ResendConfirmation)) { SaysRefusal = false },
        new("send a reset code", typeof(ForgotPasswordPage), "/account/forgotPassword",
            new Step(Text.SendResetCode, (Text.Email, Email))) { SaysRefusal = false },
        new("reset the password", typeof(ResetPasswordPage), "/account/resetPassword",
            new Step(Text.ResetPassword, (Text.Email, Email), (Text.ResetCode, Code), (Text.NewPassword, Password),
                (Text.ConfirmPassword, Password)))
    ];

    private static IEnumerable<Press> OnTheProfile =>
    [
        Profile("save the name", "/account/profile", new Step(Text.Save, (Text.DisplayName, "Ann"))) with
        {
            ReadsBack = true
        },
        Profile("change the email", "/account/manage/info", new Step(Text.Save, (Text.NewEmail, Email))),
        Profile("change the password", "/account/manage/info", new Step(Text.ChangePassword,
            (Text.CurrentPassword, Password), (Text.NewPassword, Password), (Text.ConfirmPassword, Password))),
        Profile("set a password", "/account/password",
                new Step(Text.SetPassword, (Text.NewPassword, Password), (Text.ConfirmPassword, Password)))
            with { Who = Who.MemberWithoutPassword },
        Profile("unlink a provider", "/account/external/github", new Step(Text.Unlink)),
        Profile("ask to add a passkey", "/account/passkeys/options", AddPasskey),
        Profile("add a passkey", "/account/passkeys", AddPasskey),
        Profile("remove a passkey", "/account/passkeys/p1", new Step(Text.RemovePasskey)),
        Profile("turn two-factor on", "/account/manage/2fa", TurnOn) with { ReadsBack = true },
        Profile("turn two-factor off", "/account/manage/2fa", new Step(Text.TurnOff)) with
        {
            IsTwoFactorOn = true, ReadsBack = true
        },
        Profile("make new recovery codes", "/account/manage/2fa", new Step(Text.NewRecoveryCodes)) with
        {
            IsTwoFactorOn = true, ReadsBack = true
        },
        Profile("delete the account", "/account", new Step(Text.Delete, (Text.DeleteConfirmField, Email))) with
        {
            SaysRefusal = false
        },
        Profile("sign out of the profile", "/account/logout", new Step(Text.SignOut)) with
        {
            SaysRefusal = false, Says = Text.SignOutFailed
        }
    ];

    private static IEnumerable<Press> ForTenants =>
    [
        new("choose a tenant", typeof(WhichOnePage), "/account/tenant", new Step("Farm"))
        {
            Who = Who.MemberWithoutTenant, Tenants = ["Beach house", "Farm"], SaysRefusal = false
        },
        new("sign out to use another account", typeof(WhichOnePage), "/account/logout",
            new Step(Text.SignOutForAnother))
        {
            Who = Who.MemberWithoutTenant, Tenants = ["Beach house", "Farm"], SaysRefusal = false
        },
        NoAccess("look again for a tenant", "/account/tenants", Text.TryAgain) with { ReadsBack = true },
        NoAccess("take the tenant that was given", "/account/tenant", Text.TryAgain) with { Tenants = ["Farm"] },
        NoAccess("sign out with no access", "/account/logout", Text.SignOutForAnother)
    ];

    private static IEnumerable<Press> ForTheOperator =>
    [
        new("the operator's sign-in", typeof(OperatorSignIn), "/account/login",
            new Step(Text.SignIn, (Text.Password, Password), (Text.CodeOrRecoveryCode, Code)))
        {
            Who = Who.Operator
        },
        new("ask for a new app", typeof(OperatorSetUp), "/account/authenticator", new Step(Text.SetUpAnApp))
        {
            Who = Who.Operator, MayChange = true, ReadsBack = true
        },
        new("set an app up", typeof(OperatorSetUp), "/account/authenticator/confirm", new Step(Text.SetUpAnApp),
            TurnOn)
        {
            Who = Who.Operator, MayChange = true, ReadsBack = true
        },
        new("set a passkey up", typeof(OperatorSetUp), "/account/passkeys/options", new Step(Text.UseAPasskey),
            AddPasskey)
        {
            Who = Who.Operator, MayChange = true
        }
    ];

    private static Press Profile(string name, string call, Step step) =>
        new(name, typeof(ProfilePage), call, step) { Who = Who.Member };

    private static Press NoAccess(string name, string call, string button) =>
        new(name, typeof(NoAccessPage), call, new Step(button))
        {
            Who = Who.MemberWithoutTenant,
            SaysRefusal = false
        };
}
