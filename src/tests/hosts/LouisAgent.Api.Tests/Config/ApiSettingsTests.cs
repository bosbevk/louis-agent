using LouisAgent.Abstractions.Tenancy;
using LouisAgent.Api.Config;
using LouisAgent.Api.Config.Limits;
using LouisAgent.Api.Config.Settings;
using Microsoft.Extensions.DependencyInjection;
using LouisAgent.Core.Config;
using LouisAgent.Core.Config.Settings;
using LouisAgent.Testing.Settings;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;

namespace LouisAgent.Api.Tests.Config;

/// <summary>
/// The API's settings, the <c>Api</c> section, bound as a host binds them: each part keeps today's default, a blank
/// value is none and the rest is trimmed, the admin's key falls back to the API's, and a value that can't be right
/// stops the host as it starts, naming its key, so the door never opens on a typo and chats never quietly stay in
/// memory.
/// </summary>
public class ApiSettingsTests
{
    /// <summary>The API's settings with these keys of the <c>Api</c> section; every other keeps its default.</summary>
    private static ApiSettings With(params (string Key, string Value)[] settings) =>
        ApiSettingsBinding.From(new ConfigurationBuilder()
            .AddInMemoryCollection(settings.Select(s => KeyValuePair.Create<string, string?>($"Api:{s.Key}", s.Value)))
            .Build());

    /// <summary>The API's sections, its settings, limits and products, are recorded with their options types.</summary>
    [Test]
    public void TheApisSections_AreRecorded()
    {
        var services = new ServiceCollection();

        ApiSettingsBinding.Add(services);

        Assert.That(Sections.BoundIn(services), Is.EqualTo(new[]
        {
            new BoundSection(ApiSettingsBinding.Section, typeof(ApiSettings)),
            new BoundSection(ApiSettingsBinding.LimitsSection, typeof(ApiLimits)),
            new BoundSection(ProductOptions.Section, typeof(Dictionary<string, ProductOptions>))
        }));
    }

    /// <summary>With nothing set: no key and one required, the door shut, chats in memory 30 days, no site.</summary>
    [Test]
    public void WithNothingSet_EveryPartKeepsItsDefault()
    {
        var settings = With();

        Assert.Multiple(() =>
        {
            Assert.That((settings.ApiKey, settings.Auth), Is.EqualTo(((string?)null, AuthMode.Required)));
            Assert.That(settings.Door.IsOpen, Is.False);
            Assert.That((settings.Sessions.Store, settings.Sessions.Retention),
                Is.EqualTo((SessionStoreKind.Memory, TimeSpan.FromDays(30))));
            Assert.That((settings.Admin.Key, settings.SiteAddress.Address), Is.EqualTo(((string?)null, (Uri?)null)));
        });
    }

    /// <summary>The admin key is its own when set, and falls back to the API's when it's blank; both trimmed.</summary>
    [Test]
    public void TheAdminKey_IsItsOwn_ElseTheApisKey()
    {
        Assert.That(With(("Admin:Key", " admin "), ("ApiKey", "api")).Admin.Key, Is.EqualTo("admin"));
        Assert.That(With(("Admin:Key", "  "), ("ApiKey", " api ")).Admin.Key, Is.EqualTo("api"));
    }

    /// <summary>
    /// The door opens on the names it's given, blanks dropped, and a cap above 0; a blank salt is none.
    /// </summary>
    [Test]
    public void TheDoor_NamesItsIdentities_AndItsCap()
    {
        var door = With(("Door:Identities:0", " louis-agent-guide "), ("Door:Identities:1", " "),
            ("Door:SessionsPerDay", "20"), ("Door:VisitorSalt", "  ")).Door;

        Assert.That((door.Identities, door.SessionsPerDay, door.IsOpen, door.VisitorSalt),
            Is.EqualTo((new[] { "louis-agent-guide" }, 20, true, (string?)null)));
    }

    /// <summary>
    /// A visitor's chat takes 50 messages of 24,000 characters where nothing is set, and what the host names otherwise.
    /// </summary>
    [Test]
    public void TheDoor_NamesAVisitorsMessages_AndTheirLength()
    {
        var untouched = With().Door;
        var named = With(("Door:MessagesPerChat", "12"), ("Door:MessageCharacters", "3000")).Door;

        Assert.Multiple(() =>
        {
            Assert.That((untouched.MessagesPerChat, untouched.MessageCharacters), Is.EqualTo((50, 24_000)));
            Assert.That((named.MessagesPerChat, named.MessageCharacters), Is.EqualTo((12, 3_000)));
        });
    }

    /// <summary>The visitor's salt is read as set.</summary>
    [Test]
    public void TheDoor_ReadsTheVisitorsSalt() =>
        Assert.That(With(("Door:VisitorSalt", "a-secret")).Door.VisitorSalt, Is.EqualTo("a-secret"));

    /// <summary>MongoDB with its address, trimmed, and a retention given as a .NET duration.</summary>
    [Test]
    public void Mongo_ReadsItsAddressAndTheRetention()
    {
        var sessions = With(("Sessions:Store", "mongo"), ("Sessions:Url", " mongodb://localhost:27017/louis_agent "),
            ("Sessions:Retention", "7.00:00:00")).Sessions;

        Assert.That((sessions.Store, sessions.Url, sessions.Retention),
            Is.EqualTo((SessionStoreKind.Mongo, "mongodb://localhost:27017/louis_agent", TimeSpan.FromDays(7))));
    }

    /// <summary>A whole https address is the site's, kept as its host and a slash, for a page's route.</summary>
    [TestCase("https://louis-agent.dev", "https://louis-agent.dev/")]
    [TestCase("https://framework.louis-agent.dev/", "https://framework.louis-agent.dev/")]
    public void AnHttpsAddress_IsTheSites(string setting, string expected) =>
        Assert.That(With(("SiteAddress:Address", setting)).SiteAddress.Address, Is.EqualTo(new Uri(expected)));

    /// <summary>
    /// A value that can't be right stops the start, naming its key: a cap that isn't a whole number of 0 or more, a
    /// limit on a visitor's messages that isn't one of 1 or more, a choice given as a number or a word it hasn't,
    /// MongoDB with no address, a retention that isn't a positive duration, a site address that isn't a whole https
    /// one.
    /// </summary>
    [TestCase("Door:SessionsPerDay", "lots", "SessionsPerDay")]
    [TestCase("Door:SessionsPerDay", "-1", "SessionsPerDay")]
    [TestCase("Door:MessagesPerChat", "0", "MessagesPerChat")]
    [TestCase("Door:MessagesPerChat", "-1", "MessagesPerChat")]
    [TestCase("Door:MessagesPerChat", "lots", "Api:Door:MessagesPerChat")]
    [TestCase("Door:MessageCharacters", "0", "MessageCharacters")]
    [TestCase("Door:MessageCharacters", "-1", "MessageCharacters")]
    [TestCase("Door:MessageCharacters", "lots", "Api:Door:MessageCharacters")]
    [TestCase("Auth", "1", "Api:Auth")]
    [TestCase("Auth", "7", "Api:Auth")]
    [TestCase("Sessions:Store", "1", "Sessions:Store")]
    [TestCase("Sessions:Store", "redis", "Sessions:Store")]
    [TestCase("Sessions:Store", "mongo", "Api:Sessions:Url")]
    [TestCase("Sessions:Retention", "a month", "Sessions:Retention")]
    [TestCase("Sessions:Retention", "00:00:00", "Retention")]
    [TestCase("SiteAddress:Address", "http://louis-agent.dev", "Api:SiteAddress:Address")]
    [TestCase("SiteAddress:Address", "https://louis-agent.dev/home", "Api:SiteAddress:Address")]
    public void AValueThatCantBeRight_StopsTheStart_NamingIt(string key, string value, string named) =>
        Assert.That(() => With((key, value)),
            Throws.InstanceOf<Exception>().With.Message.Contains(named)
                .And.Matches<Exception>(e => e is OptionsValidationException or InvalidOperationException));

    /// <summary>
    /// A MongoDB address the driver can't read stops the start, naming its key, rather than failing at the first chat.
    /// </summary>
    [Test]
    public void AMongoAddressThatCantBeRead_StopsTheStart_NamingIt() =>
        Assert.That(() => With(("Sessions:Store", "mongo"), ("Sessions:Url", "localhost:27017")),
            Throws.TypeOf<OptionsValidationException>().With.Message.Contains("Api:Sessions:Url"));

    /// <summary>
    /// The API's limits as a host binds them, from <c>Api:Limits</c>, with these keys; every other keeps its default.
    /// </summary>
    private static ApiLimits LimitsWith(params (string Key, string Value)[] settings)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(settings.Select(s =>
                KeyValuePair.Create<string, string?>($"{ApiSettingsBinding.LimitsSection}:{s.Key}", s.Value)))
            .Build();
        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(configuration);
        ApiSettingsBinding.Add(services);
        using var provider = services.BuildServiceProvider();
        return provider.GetRequiredService<ApiLimits>();
    }

    /// <summary>The API's limits are read from their section, and keep today's where nothing is set.</summary>
    [Test]
    public void TheApisLimits_AreReadFromTheirSection()
    {
        var limits = LimitsWith(("AttachmentCharacters", "10"), ("IdleChat", "00:30:00"));

        Assert.That((limits.AttachmentCharacters, limits.IdleChat, limits.PageCharacters, limits.TagLength),
            Is.EqualTo((10, TimeSpan.FromMinutes(30), 6_000, 200)));
    }

    /// <summary>git's wait and a diff's length are read from the limits' section, and keep theirs when unset.</summary>
    [Test]
    public void GitsLimits_AreReadFromTheirSection()
    {
        var limits = LimitsWith(("GitTimeout", "00:00:05"), ("DiffCharacters", "1000"));
        var untouched = LimitsWith();

        Assert.That((limits.GitTimeout, limits.DiffCharacters, untouched.GitTimeout, untouched.DiffCharacters),
            Is.EqualTo((TimeSpan.FromSeconds(5), 1000, TimeSpan.FromSeconds(30), 500_000)));
    }

    /// <summary>A limit outside its range stops the start, naming its key.</summary>
    [TestCase("AttachmentCharacters", "0")]
    [TestCase("PageCharacters", "-1")]
    [TestCase("TagLength", "0")]
    [TestCase("DiffCharacters", "0")]
    [TestCase("GitTimeout", "00:00:00")]
    public void ALimitOutsideItsRange_StopsTheStart_NamingIt(string key, string value) =>
        Assert.That(() => LimitsWith((key, value)),
            Throws.TypeOf<OptionsValidationException>().With.Message.Contains(key));
}
