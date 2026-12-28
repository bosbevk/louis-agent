namespace LouisAgent.Web.Access;

/// <summary>
/// What stands between the person at this page and the admin: a key, their own sign-in, or nothing that tells of an
/// admin at all. The API decides who comes in; this says only what a page may draw.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0147-one-account-many-tenants-the-host-names-the-product.md">ADR 0147: one account, many tenants</seealso>
public enum AdminDoor
{
    /// <summary>Not read yet, or it couldn't be: nothing of the admin is drawn.</summary>
    NotKnown,

    /// <summary>There are no accounts: the pages are drawn, and the admin's key is asked for on a refusal.</summary>
    Key,

    /// <summary>The person runs the host, and their second step is missing or too old: it is asked for.</summary>
    SecondStep,

    /// <summary>The person runs the host and may use it now: the pages are drawn.</summary>
    Open,

    /// <summary>Anybody else: the page reads as one that isn't there.</summary>
    NotThere
}
