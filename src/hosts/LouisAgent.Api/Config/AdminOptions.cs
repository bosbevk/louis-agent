namespace LouisAgent.Api.Config;

/// <summary>
/// The admin portal's one setting, <c>Api:Admin:Key</c>: the key its routes take. When it isn't set, the API's own
/// key is the admin's too; when neither is, the admin routes are closed.
/// </summary>
public sealed class AdminOptions
{
    /// <summary>The key the admin routes take, a secret; none falls back to the API's key, else closes them.</summary>
    public string? Key { get; set; }
}
