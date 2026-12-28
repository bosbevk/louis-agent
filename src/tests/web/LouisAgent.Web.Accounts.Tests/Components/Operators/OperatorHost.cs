using System.Net;
using LouisAgent.Web.Accounts.Client;
using LouisAgent.Web.Accounts.Components.Operators;
using LouisAgent.Web.Accounts.Tests.Access;
using LouisAgent.Web.Components.Areas;
using LouisAgent.Web.Components.Frames;
using LouisAgent.Web.Layout;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.Extensions.DependencyInjection;

namespace LouisAgent.Web.Accounts.Tests.Components.Operators;

/// <summary>
/// A site with accounts and the operator's sign-in named, over an API a test scripts: who is signed in, what a
/// sign-in answers and leaves them as, and whether this sign-in may change the second step.
/// </summary>
internal sealed class OperatorHost : IDisposable
{
    private const string Key =
        """{"sharedKey":"ABCDEFGHIJKLMNOP","recoveryCodesLeft":9,"recoveryCodes":null,"isTwoFactorEnabled":true,"isMachineRemembered":false}""";

    private const string NewKey =
        """{"sharedKey":"QRSTUVWXYZ234567","recoveryCodesLeft":9,"recoveryCodes":null,"isTwoFactorEnabled":false,"isMachineRemembered":false}""";

    private const string NewCodes =
        """{"sharedKey":"QRSTUVWXYZ234567","recoveryCodesLeft":10,"recoveryCodes":["aaaaa-bbbbb","ccccc-ddddd"],"isTwoFactorEnabled":true,"isMachineRemembered":false}""";

    private const string Refused = """{"errors":{"SecondStepNeeded":["Sign in with your second step first."]}}""";

    /// <summary>The operator, still to give their second step.</summary>
    public static readonly (HttpStatusCode, string) Waiting =
        TenantsHost.Person("ann", "own", "second-step-needed");

    /// <summary>The operator, once they have given it.</summary>
    public static readonly (HttpStatusCode, string) Ready = TenantsHost.Person("ann", "own", "ready");

    /// <summary>What <c>/account/me</c> answers now.</summary>
    public (HttpStatusCode Status, string Json) Me { get; set; } = Waiting;

    /// <summary>What <c>/account/providers</c> answers: a 404 is an API without accounts.</summary>
    public (HttpStatusCode Status, string Json) Providers { get; set; } = (HttpStatusCode.OK, """{"providers":[]}""");

    /// <summary>What a sign-in answers.</summary>
    public (HttpStatusCode Status, string Json) Login { get; set; } = (HttpStatusCode.OK, "");

    /// <summary>Who the API says is signed in after a sign-in that passed.</summary>
    public (HttpStatusCode Status, string Json) After { get; set; } = Waiting;

    /// <summary>Whether this sign-in may change the second step, as after a recovery code.</summary>
    public bool MayChange { get; set; }

    /// <summary>Whether the app's first code is refused as wrong.</summary>
    public bool IsCodeWrong { get; set; }

    public BunitContext Context { get; }

    public StubHandler Handler { get; }

    /// <summary>How often the site was told that the address answers nothing.</summary>
    public int NotFound { get; private set; }

    public OperatorHost()
    {
        (Context, Handler) = AccountTestContext.New(Answer);
        Context.Services.AddSingleton(new SiteFrames(typeof(AdminLayout), typeof(AdminLayout)));
        Context.Services.AddSingleton(new SiteAreas(
            [new SiteArea("accounts", _ => { }, [], OperatorSignIn: typeof(OperatorSignIn))]));
    }

    public AccountState State => Context.Services.GetRequiredService<AccountState>();

    public NavigationManager Navigation => Context.Services.GetRequiredService<NavigationManager>();

    /// <summary>An admin page, as the framework writes one, drawn the way the router draws it.</summary>
    public IRenderedComponent<RouteView> OpenAdmin()
    {
        Navigation.OnNotFound += (_, _) => NotFound++;
        return Context.Render<RouteView>(parameters => parameters
            .Add(view => view.RouteData, new RouteData(typeof(AdminPage), new Dictionary<string, object?>())));
    }

    /// <summary>The body of the last call to this address.</summary>
    public string Sent(string path) =>
        Handler.Requests.Last(request => new Uri(request.Url).AbsolutePath == path).Body ?? "";

    private HttpResponseMessage Answer(HttpRequestMessage request)
    {
        switch (request.RequestUri!.AbsolutePath)
        {
            case "/account/me": return AccountTestContext.Reply(Me.Status, Me.Json);
            case "/account/providers": return AccountTestContext.Reply(Providers.Status, Providers.Json);
            case "/account/login":
                if (Login.Status == HttpStatusCode.OK) Me = After;
                return AccountTestContext.Reply(Login.Status, Login.Json);
            case "/account/manage/2fa": return TwoFactor(request);
            case "/account/passkeys/options":
                return MayChange
                    ? AccountTestContext.Reply(HttpStatusCode.OK, "{}")
                    : AccountTestContext.Reply(HttpStatusCode.BadRequest, Refused);
            case "/account/passkeys": return AccountTestContext.Reply(HttpStatusCode.OK, """{"passkeys":[]}""");
            default: return AccountTestContext.Reply(HttpStatusCode.NoContent);
        }
    }

    private HttpResponseMessage TwoFactor(HttpRequestMessage request)
    {
        if (!MayChange) return AccountTestContext.Reply(HttpStatusCode.BadRequest, Refused);

        string body = request.Content?.ReadAsStringAsync().GetAwaiter().GetResult() ?? "";
        if (body.Contains("\"enable\":true", StringComparison.Ordinal))
            return IsCodeWrong
                ? AccountTestContext.Reply(HttpStatusCode.BadRequest,
                    """{"errors":{"InvalidTwoFactorCode":["Invalid authenticator code."]}}""")
                : AccountTestContext.Reply(HttpStatusCode.OK, NewCodes);

        return AccountTestContext.Reply(HttpStatusCode.OK,
            body.Contains("\"resetSharedKey\":true", StringComparison.Ordinal) ? NewKey : Key);
    }

    public void Dispose() => Context.Dispose();

    /// <summary>A page that names the framework's admin frame and draws one marked line.</summary>
    [Layout(typeof(AdminFrame))]
    private sealed class AdminPage : ComponentBase
    {
        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenElement(0, "p");
            builder.AddAttribute(1, "class", "admin-page");
            builder.AddContent(2, "What the admin keeps");
            builder.CloseElement();
        }
    }

    /// <summary>The admin layout a site would write.</summary>
    private sealed class AdminLayout : LayoutComponentBase
    {
        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenElement(0, "div");
            builder.AddAttribute(1, "class", "admin-layout");
            builder.AddContent(2, Body);
            builder.CloseElement();
        }
    }
}
