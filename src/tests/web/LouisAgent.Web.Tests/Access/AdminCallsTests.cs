using System.Net;
using System.Text;
using LouisAgent.Web.Access;
using LouisAgent.Web.Api;
using LouisAgent.Web.Components.Chat.Header.Menu;
using LouisAgent.Web.Storage;

namespace LouisAgent.Web.Tests.Access;

/// <summary>
/// Which key a call carries, by what stands between the person and the admin: a key is for a host without accounts, and
/// with them no call carries one, the admin's nor the chat's, also one this browser kept from before.
/// </summary>
public class AdminCallsTests
{
    /// <summary>
    /// The client in a browser that kept these keys, over an API that answers every call with this status, and the key
    /// each call carried.
    /// </summary>
    private static (AgentApi Api, List<string?> Keys) Client(IAccountAccess? access, string? adminKey = "admin-key",
        HttpStatusCode status = HttpStatusCode.OK)
    {
        var keys = new List<string?>();
        var handler = new StubHandler(request =>
        {
            keys.Add(request.Headers.TryGetValues("x-api-key", out var sent) ? sent.Single() : null);
            return new HttpResponseMessage(status)
            {
                Content = new StringContent("""{"session_id":"sess_1"}""", Encoding.UTF8, "application/json")
            };
        });
        var http = new HttpClient(handler) { BaseAddress = new Uri("http://localhost/") };
        var settings = new ChatSettings { ApiKey = "chat-key", AdminKey = adminKey };
        return (new AgentApi(http, settings, access), keys);
    }

    [TestCase(AdminDoor.Key, "admin-key", "admin-key")]
    [TestCase(AdminDoor.Key, null, "chat-key")]
    [TestCase(AdminDoor.Open, "admin-key", null)]
    [TestCase(AdminDoor.Open, null, null)]
    [TestCase(AdminDoor.SecondStep, "admin-key", null)]
    [TestCase(AdminDoor.NotThere, "admin-key", null)]
    [TestCase(AdminDoor.NotKnown, "admin-key", null)]
    public async Task AnAdminCall_CarriesAKey_OnlyWithoutAccounts(AdminDoor door, string? kept, string? carried)
    {
        var (api, keys) = Client(new ScriptedAccess { AdminDoor = door }, kept);

        await api.GetTextAsync("v1/admin/overview");
        await api.GetTextAsync("v1/model");

        Assert.That(keys, Is.EqualTo(new[] { carried, door == AdminDoor.Key ? "chat-key" : null }));
    }

    /// <summary>
    /// A chat opened by whoever runs the host is marked as theirs: by the key without accounts, by their sign-in with
    /// them, and never by a key that was kept from before.
    /// </summary>
    [TestCase(AdminDoor.Key, "admin-key", true)]
    [TestCase(AdminDoor.Key, null, false)]
    [TestCase(AdminDoor.Open, null, true)]
    [TestCase(AdminDoor.SecondStep, "admin-key", false)]
    [TestCase(AdminDoor.NotThere, "admin-key", false)]
    [TestCase(AdminDoor.NotKnown, "admin-key", false)]
    public async Task ANewChat_IsMarkedTheAdmins_OnlyByWhoeverRunsTheHost(AdminDoor door, string? kept, bool isMarked)
    {
        var (api, keys) = Client(new ScriptedAccess { AdminDoor = door }, kept);

        await api.CreateSessionAsync([]);

        Assert.That(keys, Has.Count.EqualTo(isMarked ? 2 : 1));
    }

    /// <summary>
    /// Every way the API refuses the person on an admin call has who runs the host asked anew, once; another failure,
    /// and a refused chat, has not.
    /// </summary>
    [TestCase("v1/admin/overview", HttpStatusCode.NotFound, 1)]
    [TestCase("v1/admin/overview", HttpStatusCode.Unauthorized, 1)]
    [TestCase("v1/admin/overview", HttpStatusCode.Forbidden, 1)]
    [TestCase("v1/admin/overview", HttpStatusCode.InternalServerError, 0)]
    [TestCase("v1/model", HttpStatusCode.NotFound, 0)]
    public void ARefusedAdminCall_AsksAnewWhoRunsTheHost(string address, HttpStatusCode status, int asked)
    {
        var access = new ScriptedAccess { AdminDoor = AdminDoor.Open };
        var (api, _) = Client(access, status: status);

        Assert.ThrowsAsync<AgentApiException>(() => api.GetTextAsync(address));

        Assert.That(access.AskedAnew, Is.EqualTo(asked));
    }

    /// <summary>A site without accounts has the key at once, and its menu shows the way to the admin.</summary>
    [Test]
    public async Task WithoutAccounts_TheAdminHasItsKey_AsBefore()
    {
        var (api, keys) = Client(access: null);

        await api.GetTextAsync("v1/admin/overview");

        Assert.Multiple(() =>
        {
            Assert.That(keys, Is.EqualTo(new[] { "admin-key" }));
            Assert.That(NoAccountAccess.Instance.AdminDoor, Is.EqualTo(AdminDoor.Key));
            Assert.That(NoAccounts.Instance.ShowsAdmin, Is.True);
        });
    }
}
