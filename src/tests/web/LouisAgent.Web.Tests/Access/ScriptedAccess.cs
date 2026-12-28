using LouisAgent.Web.Access;

namespace LouisAgent.Web.Tests.Access;

/// <summary>What accounts say, as a test scripts it, with a note of each time they were asked.</summary>
internal sealed class ScriptedAccess(bool isGone = false) : IAccountAccess
{
    /// <summary>Each ask, and whether the refused call carried something of the person's.</summary>
    public List<bool> Asked { get; } = [];

    public bool IsChoiceGone { get; private set; }

    public Task<bool> LeaveIfChoiceIsGoneAsync(bool wasSending)
    {
        Asked.Add(wasSending);
        IsChoiceGone = isGone;
        return Task.FromResult(isGone);
    }

    public Task<bool> MaySeeHostAsync() => Task.FromResult(false);

    public AdminDoor AdminDoor { get; init; }

    /// <summary>How often who runs the host was asked anew.</summary>
    public int AskedAnew { get; private set; }

    public event Action? AdminDoorChanged
    {
        add { }
        remove { }
    }

    public Task<AdminDoor> ReadAdminDoorAsync() => Task.FromResult(AdminDoor);

    public Task ReadAdminDoorAnewAsync()
    {
        AskedAnew++;
        return Task.CompletedTask;
    }

    public Task<string?> TakeArrivalNoticeAsync() => Task.FromResult<string?>(null);
}
