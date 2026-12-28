using System.Net;
using LouisAgent.Web.Storage;

namespace LouisAgent.Web.Access;

/// <summary>
/// What accounts have to do with a call to the API: which key goes along, and what a refusal says of the person. Where
/// there are accounts a sign-in opens the admin and no key does, so none is sent there.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0147-one-account-many-tenants-the-host-names-the-product.md">ADR 0147: one account, many tenants</seealso>
internal sealed class CallAccess(ChatSettings settings, IAccountAccess access)
{
    /// <summary>Whether the home or company the person chose is no longer theirs.</summary>
    public bool IsChoiceGone => access.IsChoiceGone;

    /// <summary>
    /// The key a call to this address carries; none on an admin route where a sign-in opens it. A browser that still
    /// keeps an admin key finds out about the accounts with whichever call comes first, since it has to go with them.
    /// </summary>
    public async Task<string?> FindKeyAsync(Uri? address)
    {
        bool isAdmins = ChatSettings.IsAdmins(address);
        if (!isAdmins && string.IsNullOrWhiteSpace(settings.AdminKey)) return settings.KeyFor(address);

        bool isOpenedByAKey = await access.ReadAdminDoorAsync() is AdminDoor.Key;
        return isAdmins && !isOpenedByAKey ? null : settings.KeyFor(address);
    }

    /// <summary>
    /// Whether whoever uses this browser runs the host: by the admin's key where there are no accounts, by their own
    /// sign-in where there are. A visitor who kept no key is never asked about.
    /// </summary>
    public async Task<bool> IsAdminsBrowserAsync()
    {
        if (access.AdminDoor is AdminDoor.Open) return true;
        if (string.IsNullOrWhiteSpace(settings.AdminKey)) return false;
        return await access.ReadAdminDoorAsync() is AdminDoor.Key or AdminDoor.Open;
    }

    /// <summary>
    /// Whether a call was refused because the person's home or company is no longer theirs, which accounts are asked
    /// anew. A refused admin call is about who runs the host, so that is asked anew instead.
    /// </summary>
    public async Task<bool> IsAboutTheChoiceAsync(HttpRequestMessage request, HttpStatusCode status)
    {
        if (ChatSettings.IsAdmins(request.RequestUri))
        {
            // A second step can have grown too old while the page was open, and the page then asks for it.
            if (IsRefusal(status)) await access.ReadAdminDoorAnewAsync();
            return false;
        }

        return status == HttpStatusCode.NotFound &&
               await access.LeaveIfChoiceIsGoneAsync(wasSending: request.Content is not null);
    }

    /// <summary>
    /// Whether the API turned the person away, not the call: an admin route reads as not there to who may not use it.
    /// </summary>
    private static bool IsRefusal(HttpStatusCode status) =>
        status is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden or HttpStatusCode.NotFound;
}
