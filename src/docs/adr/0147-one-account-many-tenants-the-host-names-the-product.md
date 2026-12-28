# 0147. A person has one account, belongs to tenants, and the host names only the product

**Status:** Accepted · **Date:** 2026-12-27 (Louis, of ADR 0088's tenant from the host name: "then change it")
· **Recorded:** 2026-12-27 · **Supersedes:** [0088](0088-a-tenant-on-every-account.md)

## Context

One API serves every product. A customer can have several products, and Louis decided that a person can use one
account for several of them. ADR 0088 took the tenant from the request's host name and put every account inside
one tenant, so the same person needed an account per tenant, an external login worked in one tenant only, and one
address could not serve two customers.

## Decision

**A person has one account. A tenant is something they belong to. The host name says only which product is asked
for, and never whose data may be read.**

- `Product` is a setting: an id, its host names, its identity, the toolsets it may use, and whether it is for
  customers or for the operator. The API and its contracts name no product. A host name no product lists is
  answered with nothing.
- `Tenant` is a row: an id, a name, and whether it is active or paused. `Membership` says a person belongs to a
  tenant, as its owner or as a member. `TenantProduct` says a tenant has a product, from when and until when.
- One account works for every product. Each product's address asks for its own sign-in and accepts no other
  product's, and a passkey works only at the address it was made on.
- An email and a user name are unique across the table. An external login opens the person, whatever their tenants.
- An external login is never joined to an existing account because the emails match: the person signs in first and
  adds it. It makes a new account only when its provider proves the email.
- The tenant of a request is one the signed-in person chose among their own. The server checks the choice, keeps
  it for that product in the sign-in cookie, and checks the membership, the tenant and its product again on every
  request.
- A tenant named in a host, a header, a route, a body or a cookie gives no access.
- On a host with accounts, a route says who may call it, and one that says nothing answers only the operator.
- The operator is a person named by id in the settings, signed in with a second step at the address of a product
  for the operator. At a customers' product the same person is a customer like any other. On a host with accounts,
  what asked for the admin key asks for the operator, and the shared key stands for no person.
- A product for customers may name one open tenant, which a new account made at its address joins. With none, a new
  account belongs to no tenant until it is given one. A product for the operator names a tenant of its own and no
  open one, and answers only the operator.
- Tenancy is data, not deployment: a new customer is a row.

## Consequences

- A person has one email, one password and one set of linked logins for every product. Signing in alone gives no
  right to any product.
- Removing a person, pausing a tenant or taking a product away works on the next request. It costs a small read
  of SQL Server per request.
- A site that had its tenant from its host name lists itself as a product and, when anyone may register, names
  its tenant as the open one. Its accounts keep their ids, passwords, passkeys and logins.
- An email or a user name used by two accounts stops the upgrade before anything changes, until a person settles
  it. After the upgrade an older version can't run on the database; a copy taken before it is the way back.
- An upgrade of a database that holds accounts starts only when the settings name it, as the word of a person that
  a copy was taken.
- Someone whose provider doesn't prove their email registers with that email first, and adds the provider after.
- Two tabs at one address can't work in two tenants at once.
- A test never uses a product's wire name as a tenant id, since the names rule flags it.
- On a host with accounts, the admin routes work only at the address of a product for the operator. A customers'
  address answers them as routes that don't exist.

## Links

[0088](0088-a-tenant-on-every-account.md) · [0087](0087-identity-is-the-identity-server.md) ·
[0037](0037-one-agent-api-products-get-a-front-door.md) · [LouisAgent.Accounts](../projects/LouisAgent.Accounts.md)

---
[Docs index](../README.md) · Related: [Architecture](../architecture/README.md)
