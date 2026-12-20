# 0146. A server is trusted by its pin and given a product's token

**Status:** Accepted · **Date:** 2026-12-20 · **Recorded:** 2026-12-20 (F36.3, Louis's yes to one new ADR) · **Builds on**
[0028](0028-packs-stay-convertible-to-mcp.md), [0137](0137-a-host-composes-through-one-builder.md)

![0146 at a glance: a server is trusted by the pin a person wrote, the product hands over each request's token, and a refused token ends the call as not run, never sent again](diagrams/0146-a-server-is-trusted-by-its-pin-and-given-a-products-token.svg)

## Context

The framework's MCP client talks to another server at the one address its settings name. Today it trusts that server
the way a browser does, because a certificate authority vouched for its certificate, and it says nothing about who the
caller is. That is fine on loopback. It is not fine for a real device on a network: another key that a certificate
authority also vouched for would be accepted, and any server that answers would take any call.

Two things have to be settled once, because every host and every product that reaches a server past loopback depends
on them. The first is how a server is trusted. OWASP's pinning cheat sheet says to "pin the hash of the certificate's
public key, not the whole certificate", since a certificate changes on every renewal and a key does not, and warns
"never ship a single pin" and that a mismatch is "a denial of service against your own user base". OpenSSH leaves the
decision to a person: under `StrictHostKeyChecking` a host whose key has changed is refused under `yes`,
`accept-new` and `ask`, and only `no` lets it through.

The second is where a token comes from and what a refusal means. MCP's authorization page of 2026-07-28 says
authorization "MUST be included in every HTTP request from client to server", that access tokens "MUST NOT be included
in the URI query string", and that a server must validate the token and give an invalid or expired one an HTTP 401. It
also lets a client facing a 401 or 403 run a step-up flow and retry the request "no more than a few times". That fits a
read. It does not fit a call that may change something, and the framework's calls are sent once.

## Decision

This binds the framework's MCP client, `LouisAgent.Core.Mcp`, and every host and product that uses it.

**A server is trusted by its pin, and only by it, when a person has set one.** A pin is the SHA-256 of the leaf
certificate's public key (its SubjectPublicKeyInfo), not of the whole certificate, so a renewed certificate on the same
key still matches. A server may list more than one pin, which is how a key is rotated: add the next pin, restart,
switch the server, remove the old one. A person writes the pins as settings, and the framework never accepts a key on
first sight, as ssh's `accept-new` does. Set, the pin decides alone: chain, name and date errors are ignored, a missing
certificate and any other key are refused, even one a certificate authority vouched for, and TLS resumption is off so
every new connection shows its certificate. Unset, today's normal validation decides. Either way a refusal logs the pin
it saw, ready to copy, and the key to set it in. A pin on a plain-http address stops the host at start.

**The framework never runs OAuth, and a product hands each marked server's token over.** A product registers one small
interface, `IServerTokens`, in the host's services. The framework asks it for a token on every HTTP request to a server
the settings mark as carrying one, and never to any other server. It puts the token in the `Authorization` header only
over https, never in an address, and never keeps it. A marked server with no source registered, or on plain http, stops
the host at start. The token appears in no log, exception, reason or audit record.

**A 401 or 403 ends the call as not run, and is never sent again.** The framework does not retry with a fresh token.
It tells the product so its next token is fresh, and it tells the model today's "not run" words. That "not run" rests
on the server's promise: MCP says a server must validate the token and answer an invalid one with a 401, and that it
validates before it acts is our reading of that. A server that acts first and then refuses would break it, and each
server's own tests are where its promise is proved.

## Consequences

A key pinned by hand is a key that can go wrong by hand. A mismatch locks the server out until a person adds the new
pin and restarts, so the rotation order is part of the guide, and a single pin is a risk the guide names. A product
that wants OAuth, a refresh or a token server builds it on its side of `IServerTokens`, and a call refused once stays
refused until the person or the product tries again.

Trust and identity stay apart from the model: the model reads the same "not run" words whatever the reason, and a
person reads the real one in the log. The cost is that a 403 that needs more permission, not a fresh token, looks like
a 401 to the model, and only the log's `insufficient_scope` tells them apart.

## Links

- MCP, [Authorization, 2026-07-28](https://modelcontextprotocol.io/specification/2026-07-28/basic/authorization):
  the header on every request, no token in the query string, a server must validate and answer an invalid token 401,
  step-up retries "no more than a few times"; read 2026-12-20
- OWASP, [Pinning Cheat Sheet](https://cheatsheetseries.owasp.org/cheatsheets/Pinning_Cheat_Sheet.html): pin the
  public key's hash, never a single pin, a mismatch is a denial of service; read 2026-12-20
- OpenBSD, [`ssh_config`](https://man.openbsd.org/ssh_config), `StrictHostKeyChecking`: a changed host key refused
  under `yes`, `accept-new` and `ask`; read 2026-12-20
- Microsoft, [`SslClientAuthenticationOptions.AllowTlsResume`](https://learn.microsoft.com/dotnet/api/system.net.security.sslclientauthenticationoptions.allowtlsresume):
  resumption is on by default; read 2026-12-20
- [ADR 0028: packs stay convertible to MCP](0028-packs-stay-convertible-to-mcp.md),
  [ADR 0137: a host composes through one builder](0137-a-host-composes-through-one-builder.md)
- F36.3, the plan in the private planning repository, issue [236](https://github.com/bosbevk/louis-planning/issues/236)

---
[Docs index](../README.md) · Related: [Architecture](../architecture/README.md) · [ADRs](README.md)
