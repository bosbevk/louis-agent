namespace LouisAgent.Web.Access;

/// <summary>
/// What the web asks of accounts about what a person may do here: whether the home or company they chose is still
/// theirs, whether they run the host and its admin, and what to tell them where they land. The account library answers.
/// </summary>
/// <remarks>
/// Separated Interface (Fowler), as the profile menu's own: the web declares what it needs, the account library
/// implements it, so the web ships without the account client.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0147-one-account-many-tenants-the-host-names-the-product.md">ADR 0147: one account, many tenants</seealso>
public interface IAccountAccess
{
    /// <summary>
    /// Whether this page was left because the person's choice no longer holds. From then on it sends nothing more.
    /// </summary>
    bool IsChoiceGone { get; }

    /// <summary>
    /// Asks anew whether the signed-in person still has a home or company chosen, after a call that wasn't found, and
    /// takes them to choose when they have none. True when they are leaving.
    /// </summary>
    /// <param name="wasSending">Whether the call carried something of theirs, which then wasn't sent.</param>
    Task<bool> LeaveIfChoiceIsGoneAsync(bool wasSending);

    /// <summary>
    /// Whether this person may see what belongs to the host itself: its git, its files and its models' profiles.
    /// </summary>
    Task<bool> MaySeeHostAsync();

    /// <summary>What stands between this person and the admin, as it was last read.</summary>
    AdminDoor AdminDoor { get; }

    /// <summary>Raised when that changed, so what is drawn of the admin follows.</summary>
    event Action? AdminDoorChanged;

    /// <summary>What stands between this person and the admin, read first when it isn't known.</summary>
    Task<AdminDoor> ReadAdminDoorAsync();

    /// <summary>
    /// Reads it anew, after the API refused an admin call: a second step may have grown too old while a page was open.
    /// </summary>
    Task ReadAdminDoorAnewAsync();

    /// <summary>
    /// The words that say where a person is now, when they just changed home or company; none otherwise. It is given
    /// once, so a reload doesn't bring it back.
    /// </summary>
    Task<string?> TakeArrivalNoticeAsync();
}
