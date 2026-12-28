using System.Text.Json.Serialization;
using LouisAgent.Accounts.Contracts.Operators;

namespace LouisAgent.Accounts.Contracts;

/// <summary>
/// Who is signed in, as <c>GET /account/me</c> tells the browser app: the id, the tenant they are in now (the one they
/// chose, or the only one they have here; else none), the email and whether it's confirmed, the name they go by, the
/// providers linked, and whether it has a password. One of the host's operators is told how far they are, at the
/// operator's address; for everybody else the field isn't there.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0045-typed-answers-and-a-shared-contract.md">ADR 0045: typed answers and a shared contract</seealso>
public sealed record AccountInfo(
    string UserId,
    string? TenantId,
    string Email,
    string? DisplayName,
    bool EmailConfirmed,
    IReadOnlyList<string> Logins,
    bool HasPassword,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    OperatorState? Operator = null);

/// <summary>What the profile page sends to <c>PUT /account/profile</c>: the name, or none to clear it.</summary>
public sealed record ProfileBody(string? DisplayName);

/// <summary>What the profile sends to <c>POST /account/password</c>: a first password for an account that has none.</summary>
public sealed record SetPasswordBody(string NewPassword);
