using LouisAgent.Core.Config;
using Microsoft.Extensions.Options;

namespace LouisAgent.Api.Config;

/// <summary>
/// The API's settings, the <c>Api</c> section: its own key and whether it may serve without one, and its parts, the
/// guide's door, where the chats are kept, the admin's key and the site's address. Each part is the type the code that
/// reads it asks for.
/// </summary>
/// <remarks>
/// Composite options: one section with a part per concern, as the engine's limits are, so each consumer keeps its own
/// type while the host's configuration reads as one block.
/// </remarks>
/// <seealso href="https://learn.microsoft.com/dotnet/core/extensions/options">Options pattern in .NET</seealso>
public sealed class ApiSettings
{
    /// <summary>The key every call to the API presents, a secret; it guards only the API.</summary>
    public string? ApiKey { get; set; }

    /// <summary>Whether the API may serve without a key: required, the default, or off on purpose.</summary>
    public AuthMode Auth { get; set; } = AuthMode.Required;

    /// <summary>The guide's door, shut by default.</summary>
    [ValidateObjectMembers]
    public OpenDoorOptions Door { get; set; } = new();

    /// <summary>Where the chats are kept, and for how long.</summary>
    [ValidateObjectMembers]
    public SessionStoreOptions Sessions { get; set; } = new();

    /// <summary>The admin portal's key.</summary>
    public AdminOptions Admin { get; set; } = new();

    /// <summary>Where the site lives, when the API serves one.</summary>
    public SiteAddressOptions SiteAddress { get; set; } = new();
}
