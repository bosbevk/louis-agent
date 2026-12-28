# Register a sign-in provider

> **How-to.** Let people sign in to a site with Google, Microsoft or LinkedIn: what to make at the provider, and
> which settings to fill. **Elsewhere:** how the sign-in works in [LouisAgent.Accounts](../projects/LouisAgent.Accounts.md);
> why these three and not Facebook or X in the historical F61 plan in the private planning repository.

![Signing in through Google, Microsoft or LinkedIn, each with its callback, and the keys in the user secrets](diagrams/register-a-sign-in-provider.svg)

A provider turns on only when both of its keys are set. So a site with no keys has password sign-in alone, and a
provider's button appears as soon as its keys do. You can add the providers one at a time.

## Before you start

Each provider asks for the exact address it may send the browser back to, its callback. On the PC's Puls stack that
is `http://127.0.0.1:5070/signin-{provider}`, and on a live site `https://{domain}/signin-{provider}`. If you test in
both places, add both addresses.

## Steps

![The steps: make the app at the provider, put its two keys in the user secrets, recreate the stack, and the button is on /login](diagrams/register-a-sign-in-provider-flow.svg)

1. **Make the app at the provider**, as its row in the table says, and copy its client ID and secret.
2. **Put the two keys in the program's user secrets**, under the settings in the table:
   `dotnet user-secrets set "Accounts:Google:ClientId" "…" --id <its store>`, and the same for the secret. Never put
   them in a settings, compose or YAML file. For a site in Azure, `deploy.ps1 secrets` carries them from the store to
   the vault.
3. **Recreate the stack**: run the stack's `docker/settings.ps1`, which writes its secrets file from the store, then
   its `docker/up.ps1 up -d`.
4. **Open `/login`.** The provider's button is there.

| Provider | Where | What to make | Callback | Settings |
|---|---|---|---|---|
| Google | [console.cloud.google.com](https://console.cloud.google.com) → *APIs & Services* → *Credentials* | First the *OAuth consent screen* (external, the app's name, your email), then an *OAuth client ID* of type *Web application*. While the app is in *Testing*, only the test users you list can sign in. *Publish* it to open it to everyone | `/signin-google` | `Accounts__Google__ClientId`, `Accounts__Google__ClientSecret` |
| Microsoft | [entra.microsoft.com](https://entra.microsoft.com) → *App registrations* → *New registration* | Supported account types: *Accounts in any organizational directory and personal Microsoft accounts*. Platform *Web*, with the callback. Then *Certificates & secrets* → a client secret, and note when it expires | `/signin-microsoft` | `Accounts__Microsoft__ClientId`, `Accounts__Microsoft__ClientSecret` |
| LinkedIn | [linkedin.com/developers](https://www.linkedin.com/developers/apps) → *Create app* (it needs a LinkedIn Page to belong to) | Under *Products*, request *Sign In with LinkedIn using OpenID Connect*. Under *Auth*, the callback and the keys. LinkedIn says this product doesn't verify identities | `/signin-linkedin` | `Accounts__LinkedIn__ClientId`, `Accounts__LinkedIn__ClientSecret` |

## What happens when someone signs in

Someone who signed in this way before goes into their account. If the account has two-factor on, the browser goes to
`/login?step=code`, and the code goes to `POST /account/external/code`.

The first time, an account is made only from an email the provider proves. When no account has that email yet, the
person gets one, already confirmed. It joins the product's open tenant when the product names one. When an account
does have that email, they sign in to it as they usually do, and then add the provider on their profile.

With an email the provider doesn't prove, the person signs in or registers with their email first, and then adds the
provider on their profile. Which emails count depends on the provider:

| Provider | A first sign-in can make an account when |
|---|---|
| Google | The address is a Gmail one, or a Google Workspace one that Google marks as verified |
| LinkedIn | LinkedIn marks the email as verified |
| Microsoft | Never |

So someone who only uses Microsoft registers with their email first, and then adds Microsoft on their profile. A new
account carries the name the provider gives, except through LinkedIn, where it starts without one.

On their profile a person can link the other providers, unlink one, and set a password. Unlinking their last way in is
refused. The full path, with what each refusal looks like, is in
[LouisAgent.Accounts](../projects/LouisAgent.Accounts.md).

A product updates `LouisAgent.Accounts` and `LouisAgent.Web.Accounts` together, since the page shows what the API
answers.

## Facebook and X

These two are left out on purpose. Facebook Login needs Meta Business Verification of a legal entity before it serves
a website's sign-in. X closed its free API tier to new developers in February 2026, and whether "Login with X" stays
free is unconfirmed. Both are already named in `ExternalProvider`.

## Writing a provider of your own

A provider is one class behind `IExternalProvider`, listed in `ExternalProviders.Of`, with its keys in the settings and
its name in `ExternalProvider`. It gives its name, its button's label, whether its keys are set, and how its handler is
added.

It also implements `FindProvedEmail`, which answers with the email this sign-in proves is the person's, or with
nothing. Return an address only when the provider's own documentation says it vouches for it. When in doubt, return
nothing, and people register first and add your provider after.

Your handler has to hand on the email as the `ClaimTypes.Email` claim, or the sign-in of a newcomer fails. It hands on
a mark such as `email_verified` only if you map it, so map what your rule reads. `GoogleProvider` and
`LinkedInProvider` show how.

---
[Docs index](../README.md) · Related: [LouisAgent.Accounts](../projects/LouisAgent.Accounts.md) · [Guides](README.md)
