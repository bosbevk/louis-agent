using LouisAgent.Web.Components.Areas;
using LouisAgent.Web.Components.Chat.Shell;
using LouisAgent.Web.Controls.Site.Showroom;
using LouisAgent.Web.Controls.Widget.Bar;
using LouisAgent.Web.Controls.Widget.Bar.Opening;
using LouisAgent.Web.Controls.Widget.Door;
using LouisAgent.Web.Storage;
using LouisAgent.Web.Testing.Sites;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;

namespace LouisAgent.Web.Tests.Components.Areas;

/// <summary>
/// A site that names every area of the framework's own runs as a website and in an app's web view, and in both each
/// view holds its own chats, keys, guide and windows in the program's memory. What was saved in the browser's storage
/// is read by every view that shares it.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0084-every-site-is-built-on-the-frameworks-web.md">ADR 0084: every site is built on the framework's web</seealso>
public class BothHostsBuildTests
{
    /// <summary>Where a site's pages run.</summary>
    public enum Host
    {
        /// <summary>In a browser, where the page is the whole program.</summary>
        Website,

        /// <summary>In an app, which can open one view after another.</summary>
        WebView
    }

    /// <summary>A session of the chat a view opens.</summary>
    private const string Session = "sess_mine";

    /// <summary>The site's services, as this host has them.</summary>
    private static ServiceProvider Build(Host host) => host switch
    {
        Host.Website => SiteServices.BuildForWebsite(NameAll),
        Host.WebView => SiteServices.BuildForWebView(NameAll),
        _ => throw new ArgumentOutOfRangeException(nameof(host), host, null)
    };

    /// <summary>Every area the framework's web has.</summary>
    private static void NameAll(SiteAreasBuilder areas) =>
        areas.Chat().Admin(typeof(BothHostsBuildTests)).Packs().Overview().Showroom(new ShowroomDemos([]))
            .Suggestions("What does it cost?").BarOpens(BarOpens.Hover).StyleByClock().Focuses(_ => { });

    /// <summary>
    /// .NET accepts every service the areas register, and a view that asks for each of them gets it.
    /// </summary>
    [Test]
    public void EveryArea_Builds([Values] Host host) =>
        Assert.That(() => Build(host).Dispose(), Throws.Nothing);

    /// <summary>Two views share none of what remembers something, and one view always gets the same one.</summary>
    [Test]
    public void WhatRemembers_IsOnePerView([Values] Host host,
        [Values(typeof(ChatStore), typeof(ChatSettings), typeof(GuideDoor), typeof(GuideKeeper), typeof(AgentWindows),
            typeof(GuideActivity), typeof(ChatHandoff))]
        Type remembers)
    {
        using var site = Build(host);
        using var view = site.CreateScope();
        using var another = site.CreateScope();

        object mine = view.ServiceProvider.GetRequiredService(remembers);

        Assert.Multiple(() =>
        {
            Assert.That(view.ServiceProvider.GetRequiredService(remembers), Is.SameAs(mine), "the same in one view");
            Assert.That(another.ServiceProvider.GetRequiredService(remembers), Is.Not.SameAs(mine), "never shared");
        });
    }

    /// <summary>
    /// The keys, a visitor's secret and the chat one view holds in memory are in no other, whether that one is open
    /// beside it or opened after it ended.
    /// </summary>
    [Test]
    public void WhatOneViewKeeps_IsInNoOther([Values] Host host)
    {
        using var site = Build(host);
        using var beside = site.CreateScope();
        var mine = site.CreateScope();

        var settings = mine.ServiceProvider.GetRequiredService<ChatSettings>();
        settings.ApiKey = "my-key";
        settings.AdminKey = "my-admin-key";
        settings.Secrets.Keep(Session, "my-secret");
        mine.ServiceProvider.GetRequiredService<ChatStore>().Open(Session, "My chat");
        var kept = Remembered.By(mine);
        mine.Dispose();
        using var after = site.CreateScope();

        Assert.Multiple(() =>
        {
            Assert.That(kept, Is.EqualTo(new Remembered("my-key", "my-admin-key", "my-secret", Chats: 1)));
            Assert.That(Remembered.By(beside), Is.EqualTo(Remembered.Nothing), "the view beside it");
            Assert.That(Remembered.By(after), Is.EqualTo(Remembered.Nothing), "the view opened after it");
        });
    }

    /// <summary>A key one view saves is another's once it reads the storage they share.</summary>
    [Test]
    public async Task ASavedKey_IsReadByEveryView_ThatSharesTheStorage()
    {
        var services = new ServiceCollection().AddSiteAreas(NameAll);
        services.AddSingleton<IJSRuntime>(new SharedStorage());
        using var site = services.BuildServiceProvider();
        using var first = site.CreateScope();
        using var second = site.CreateScope();

        await first.ServiceProvider.GetRequiredService<ChatStore>().SaveApiKeyAsync("my-key");
        await second.ServiceProvider.GetRequiredService<ChatStore>().LoadAsync();

        Assert.That(second.ServiceProvider.GetRequiredService<ChatSettings>().ApiKey, Is.EqualTo("my-key"));
    }

    /// <summary>One browser's storage, which every view reads and writes.</summary>
    private sealed class SharedStorage : IJSRuntime
    {
        private readonly Dictionary<string, string> _saved = [];

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args) =>
            Answer<TValue>(_saved, identifier, args);

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken,
            object?[]? args) => Answer<TValue>(_saved, identifier, args);
    }

    /// <summary>
    /// Keeps what is set and hands back what was kept, or nothing. It is the test's, not the browser's, so a call to
    /// it is no call into the browser.
    /// </summary>
    private static ValueTask<TValue> Answer<TValue>(Dictionary<string, string> saved, string identifier,
        object?[]? args)
    {
        if (identifier == "localStorage.setItem") saved[(string)args![0]!] = (string)args[1]!;
        object? read = identifier == "localStorage.getItem" ? saved.GetValueOrDefault((string)args![0]!) : null;
        return ValueTask.FromResult((TValue)read!);
    }

    /// <summary>What a view holds of the person who uses it.</summary>
    private sealed record Remembered(string? ApiKey, string? AdminKey, string? Secret, int Chats)
    {
        /// <summary>A view nobody used yet.</summary>
        public static Remembered Nothing { get; } = new(ApiKey: null, AdminKey: null, Secret: null, Chats: 0);

        /// <summary>What this view holds now.</summary>
        public static Remembered By(IServiceScope view)
        {
            var settings = view.ServiceProvider.GetRequiredService<ChatSettings>();
            var store = view.ServiceProvider.GetRequiredService<ChatStore>();
            return new Remembered(settings.ApiKey, settings.AdminKey, settings.Secrets.Of(Session), store.Chats.Count);
        }
    }
}
