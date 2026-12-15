using LouisAgent.Core.Config.Limits;

namespace LouisAgent.Core.Audit.Mongo.Tests;

/// <summary>
/// The store refuses an address the driver can't read with its own words, naming the key and never the address, and
/// keeps nothing of the driver's refusal, whose message repeats the address whole.
/// </summary>
public class MongoAuditStoreAddressTests
{
    /// <summary>The password each address holds, which no refusal may repeat.</summary>
    private const string Password = "Zm9v/YmFy+cXV4==";

    /// <summary>An address with the password's slash unescaped, and one with a write concern the driver refuses.</summary>
    [TestCase($"mongodb://audit_writer:{Password}@db.example:10260/audit")]
    [TestCase("mongodb://audit_writer:Zm9vYmFy@db.example:10260/audit?w=-1")]
    public void Create_WithAnUnreadableUrl_Refuses_NamingTheKey_AndNothingOfTheAddress(string url)
    {
        var refused = Assert.Catch(() =>
            MongoAuditStore.Create(new MongoAuditOptions { Url = url }, TimeProvider.System, new HostLimits()))!;

        Assert.Multiple(() =>
        {
            Assert.That(refused.Message, Does.Contain("AuditMongo:Url isn't an address"));
            Assert.That(refused.Message, Does.Not.Contain("Zm9v").And.Not.Contain("audit_writer"));
            Assert.That(refused.InnerException, Is.Null);
        });
    }
}
