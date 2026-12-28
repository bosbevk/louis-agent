using LouisAgent.Web.Components.Chat.Header.Menu;

namespace LouisAgent.Web.Tests.Components.Chat.Header;

/// <summary>The menu's accounts as a test scripts them: whatever state it sets, and a note of what was asked.</summary>
internal sealed class FakeAccountMenu : IAccountMenu
{
    public bool Enabled { get; init; }
    public bool SignedIn { get; set; }
    public string? Name { get; set; }
    public string? Email { get; set; }
    public string? TenantName { get; set; }
    public bool HasSeveralTenants { get; set; }
    public bool ShowsAdmin { get; init; }
    public string AdminLabel => "Admin";
    public string? UsingNow => TenantName is null ? null : $"You're using {TenantName}.";
    public string SignInLabel => "Sign in";
    public string RegisterLabel => "Create an account";
    public string SwitchLabel => "Switch home or company";
    public bool Loaded { get; private set; }
    public bool SignedOut { get; private set; }

    public event Action? Changed;

    public Task LoadAsync()
    {
        Loaded = true;
        return Task.CompletedTask;
    }

    public Task SignOutAsync()
    {
        SignedOut = true;
        return Task.CompletedTask;
    }

    public void RaiseChanged() => Changed?.Invoke();

    /// <summary>Somebody signed in who has two, and is in this one.</summary>
    public static FakeAccountMenu InOneOfTwo(string tenant) => new()
    {
        Enabled = true,
        SignedIn = true,
        Name = "Ann",
        Email = "ann@x.test",
        TenantName = tenant,
        HasSeveralTenants = true
    };
}
