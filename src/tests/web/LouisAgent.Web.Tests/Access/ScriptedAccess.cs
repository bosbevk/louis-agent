using LouisAgent.Web.Access;

namespace LouisAgent.Web.Tests.Access;

/// <summary>What accounts say, as a test scripts it, with a note of each time they were asked.</summary>
internal sealed class ScriptedAccess(bool isGone = false, string? arrival = null) : IAccountAccess
{
    /// <summary>Each ask, and whether the refused call carried something of the person's.</summary>
    public List<bool> Asked { get; } = [];

    /// <summary>How many times the words for where they now are were taken.</summary>
    public int ArrivalsTaken { get; private set; }

    public bool IsChoiceGone { get; private set; }

    public Task<bool> LeaveIfChoiceIsGoneAsync(bool wasSending)
    {
        Asked.Add(wasSending);
        IsChoiceGone = isGone;
        return Task.FromResult(isGone);
    }

    public Task<bool> MaySeeHostAsync() => Task.FromResult(false);

    public AdminDoor AdminDoor { get; set; }

    /// <summary>How often who runs the host was asked anew.</summary>
    public int AskedAnew { get; private set; }

    public event Action? AdminDoorChanged;

    /// <summary>Says the door changed, as the accounts do once they have their answer.</summary>
    public void TellOfTheDoor() => AdminDoorChanged?.Invoke();

    public Task<AdminDoor> ReadAdminDoorAsync() => Task.FromResult(AdminDoor);

    public Task ReadAdminDoorAnewAsync()
    {
        AskedAnew++;
        return Task.CompletedTask;
    }

    public Task<string?> TakeArrivalNoticeAsync()
    {
        ArrivalsTaken++;
        return Task.FromResult(arrival);
    }
}
