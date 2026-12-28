namespace LouisAgent.Web.Access;

/// <summary>
/// The answers on a site without accounts: nobody chooses a home, everybody may see what the host shows, and nothing
/// is asked of the API for it.
/// </summary>
/// <remarks>Null Object: the client and the views ask the same questions on every site, with no branch for this.</remarks>
public sealed class NoAccountAccess : IAccountAccess
{
    /// <summary>The one there is, since it remembers nothing.</summary>
    public static readonly NoAccountAccess Instance = new();

    private NoAccountAccess()
    {
    }

    /// <inheritdoc />
    public bool IsChoiceGone => false;

    /// <inheritdoc />
    public Task<bool> LeaveIfChoiceIsGoneAsync(bool wasSending) => Task.FromResult(false);

    /// <inheritdoc />
    public Task<bool> MaySeeHostAsync() => Task.FromResult(true);

    /// <inheritdoc />
    public Task<string?> TakeArrivalNoticeAsync() => Task.FromResult<string?>(null);
}
