using System.Net;
using LouisAgent.Web.Accounts.Components.Operators;
using LouisAgent.Web.Accounts.Tests.Access;
using LouisAgent.Web.Accounts.Tests.Components;
using LouisAgent.Web.Accounts.Text;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;

namespace LouisAgent.Web.Accounts.Tests.Failures;

/// <summary>Who is at the page.</summary>
internal enum Who
{
    Guest,
    Member,
    MemberWithoutPassword,
    MemberWithoutTenant,
    Operator
}

/// <summary>One thing to press: its button, after what was typed into these fields.</summary>
internal sealed record Step(string Button, params (string Field, string Value)[] Typed);

/// <summary>
/// One button of the accounts: the page or part it is on, the steps that reach it, the last of which presses it, and
/// the call it makes.
/// </summary>
internal sealed record Press(string Name, Type Part, string Call, params Step[] Steps)
{
    /// <summary>The address the browser is at, where the page reads its query.</summary>
    public string Address { get; init; } = "";

    public Who Who { get; init; } = Who.Guest;

    public bool IsTwoFactorOn { get; init; }

    /// <summary>Whether this sign-in may set a second step up.</summary>
    public bool MayChange { get; init; }

    public string[] Tenants { get; init; } = [];

    /// <summary>Whether the call reads something back, so that a page in its place is no answer either.</summary>
    public bool ReadsBack { get; init; }

    /// <summary>Whether what the API says when it refuses is what the person reads.</summary>
    public bool SaysRefusal { get; init; } = true;

    /// <summary>What the person reads when the call got no answer.</summary>
    public string Says { get; init; } = new AccountText().SomethingWentWrong;

    public override string ToString() => Name;

    /// <summary>
    /// A load of the page over an API that answers everything, but for the call that is told to fail.
    /// </summary>
    public TenantsHost Load(Func<HttpResponseMessage?> failing)
    {
        var host = new TenantsHost(new TabStorage { HasPasskeys = true });
        if (Who != Who.Guest)
            host.Me = Person(Who);
        if (Tenants.Length > 0) host.Tenants = TenantsHost.Own(Tenants);
        host.Instead = request =>
        {
            string path = request.RequestUri!.AbsolutePath;
            return (path == Call ? failing() : null) ?? Answer(path);
        };
        return host;
    }

    /// <summary>Opens the page, or draws the part, where this button is.</summary>
    public async Task<IRenderedComponent<IComponent>> OpenAsync(TenantsHost host)
    {
        if (Address.Length > 0) host.GoTo(Address);
        if (Part != typeof(OperatorSignIn) && Part != typeof(OperatorSetUp)) return host.Open(Part);

        await host.State.LoadAsync();
        return Part == typeof(OperatorSignIn)
            ? host.Draw<OperatorSignIn>()
            : host.Draw<OperatorSetUp>(parameters => parameters.Add(part => part.Me, host.State.Me!));
    }

    /// <summary>Types what a step types, and presses its button.</summary>
    public static async Task TakeAsync(IRenderedComponent<IComponent> cut, Step step)
    {
        foreach (var (field, value) in step.Typed)
            await cut.FindAll("label.field").Single(label => LabelOf(label) == field)
                .QuerySelector("input")!.InputAsync(new ChangeEventArgs { Value = value });

        if (FormOf(cut, step) is { } form) await form.SubmitAsync();
        else await ButtonOf(cut, step).ClickAsync(new MouseEventArgs());
    }

    /// <summary>The step's button as it stands now.</summary>
    public static AngleSharp.Dom.IElement ButtonOf(IRenderedComponent<IComponent> cut, Step step) =>
        FormOf(cut, step)?.QuerySelector("button[type=submit]") ??
        cut.FindAll("button").Single(button =>
            (button.QuerySelector(".row-link-heading") ?? button).TextContent.Trim() == step.Button);

    /// <summary>The form this button sends, told apart by the first field typed in; none for a plain button.</summary>
    private static AngleSharp.Dom.IElement? FormOf(IRenderedComponent<IComponent> cut, Step step) =>
        cut.FindAll("form").SingleOrDefault(form =>
            form.QuerySelector("button[type=submit]")?.TextContent.Trim() == step.Button &&
            (step.Typed.Length == 0 ||
             form.QuerySelectorAll("label.field").Any(label => LabelOf(label) == step.Typed[0].Field)));

    private static string? LabelOf(AngleSharp.Dom.IElement label) =>
        label.QuerySelector(".field-label")?.TextContent.Trim();

    private static (HttpStatusCode, string) Person(Who who)
    {
        string tenant = who == Who.MemberWithoutTenant ? "null" : "\"home\"";
        string hasPassword = who == Who.MemberWithoutPassword ? "false" : "true";
        string runs = who == Who.Operator ? "\"second-step-needed\"" : "null";
        return (HttpStatusCode.OK,
            $$"""{"userId":"1","tenantId":{{tenant}},"email":"ann@x.test","emailConfirmed":true,"logins":["github"],"hasPassword":{{hasPassword}},"operator":{{runs}}}""");
    }

    /// <summary>What there is to press at: a linked provider, a passkey, and the second step on or off.</summary>
    private HttpResponseMessage? Answer(string path) => path switch
    {
        "/account/providers" => AccountTestContext.Reply(HttpStatusCode.OK,
            """{"providers":[{"name":"github","label":"GitHub","enabled":true}]}"""),
        "/account/passkeys" => AccountTestContext.Reply(HttpStatusCode.OK,
            """{"passkeys":[{"id":"p1","name":"Laptop"}]}"""),
        "/account/manage/2fa" when Who == Who.Operator && !MayChange =>
            AccountTestContext.Reply(HttpStatusCode.BadRequest, """{"errors":{"SecondStepNeeded":["First."]}}"""),
        "/account/manage/2fa" => AccountTestContext.Reply(HttpStatusCode.OK,
            $$"""{"sharedKey":"ABCDEFGHIJKLMNOP","recoveryCodesLeft":3,"recoveryCodes":null,"isTwoFactorEnabled":{{(IsTwoFactorOn ? "true" : "false")}},"isMachineRemembered":false}"""),
        "/account/authenticator" => AccountTestContext.Reply(HttpStatusCode.OK,
            """{"sharedKey":"QRSTUVWXYZ234567","proposal":"sealed"}"""),
        _ => null
    };
}
