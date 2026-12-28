using LouisAgent.Web.Access;

namespace LouisAgent.Packs.Files.Web.Tests.Views;

/// <summary>Whether the person may see what is the host's, answered when a test says.</summary>
internal sealed class HeldAccess : IAccountAccess
{
    public TaskCompletionSource<bool> Answer { get; } = new();

    public bool IsChoiceGone => false;

    public Task<bool> LeaveIfChoiceIsGoneAsync(bool wasSending) => Task.FromResult(false);

    public Task<bool> MaySeeHostAsync() => Answer.Task;

    public AdminDoor AdminDoor => AdminDoor.NotKnown;

    public event Action? AdminDoorChanged
    {
        add { }
        remove { }
    }

    public Task<AdminDoor> ReadAdminDoorAsync() => Task.FromResult(AdminDoor);

    public Task ReadAdminDoorAnewAsync() => Task.CompletedTask;

    public Task<string?> TakeArrivalNoticeAsync() => Task.FromResult<string?>(null);
}
