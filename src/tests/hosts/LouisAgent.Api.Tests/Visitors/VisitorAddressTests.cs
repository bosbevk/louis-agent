using System.Net;
using LouisAgent.Api.Visitors;

namespace LouisAgent.Api.Tests.Visitors;

/// <summary>
/// A visitor counts under their own IPv4 address however it is written, or under their whole IPv6 network, since one
/// person holds every address in it; callers with no address share one count.
/// </summary>
public class VisitorAddressTests
{
    /// <summary>
    /// Each address and what it counts under: two of one IPv6 network count as one, and the network beside it apart.
    /// </summary>
    [TestCase("203.0.113.7", "203.0.113.7")]
    [TestCase("::ffff:203.0.113.7", "203.0.113.7")]
    [TestCase("2001:db8:1:2::7", "2001:db8:1:2::/64")]
    [TestCase("2001:db8:1:2:ffff:ffff:ffff:ffff", "2001:db8:1:2::/64")]
    [TestCase("2001:db8:1:3::7", "2001:db8:1:3::/64")]
    [TestCase("fe80::7%3", "fe80::/64")]
    public void AnAddress_CountsUnder(string address, string countedAs) =>
        Assert.That(VisitorAddress.Of(IPAddress.Parse(address)), Is.EqualTo(countedAs));

    /// <summary>A caller with no address counts with every other that has none.</summary>
    [Test]
    public void NoAddress_IsUnknown() => Assert.That(VisitorAddress.Of(null), Is.EqualTo("unknown"));
}
