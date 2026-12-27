using LouisAgent.Web.Accounts.Client.Navigation;

namespace LouisAgent.Web.Accounts.Tests.Client.Navigation;

/// <summary>Where a person goes after a sign-in: a plain page of this site, else home.</summary>
public class SafeReturnTests
{
    /// <summary>A page of ours is kept as it is, without its first slash.</summary>
    [TestCase("chat", "chat")]
    [TestCase("/chat", "chat")]
    [TestCase("gesels/sess_1?x=1", "gesels/sess_1?x=1")]
    [TestCase("/gesels", "gesels")]
    [TestCase("gesels", "gesels")]
    [TestCase("profile", "profile")]
    [TestCase("./", "./")]
    [TestCase("/gesels/een/", "gesels/een/")]
    [TestCase("/gesels?a=1&b=2#deel", "gesels?a=1&b=2#deel")]
    [TestCase("/my%20page", "my%20page")]
    [TestCase("/ge%C3%ABrf", "ge%C3%ABrf")]
    [TestCase("/x?u=https%3A%2F%2Fa.test%2Fb", "x?u=https%3A%2F%2Fa.test%2Fb")]
    public void OneOfOurPages_IsFollowed(string given, string expected) =>
        Assert.That(SafeReturn.Of(given), Is.EqualTo(expected));

    /// <summary>A space inside or an accented letter goes on encoded, as the server sends it.</summary>
    [TestCase("/my page", "my%20page")]
    [TestCase("/ge\u00EBrf?q=\u00EB", "ge%C3%ABrf?q=%C3%AB")]
    public void ASpaceOrAnAccent_IsEncoded(string given, string expected) =>
        Assert.That(SafeReturn.Of(given), Is.EqualTo(expected));

    /// <summary>A query or a fragment with no page before it is home's, as the server has it.</summary>
    [TestCase("?a=1", "./?a=1")]
    [TestCase("/?a=1", "./?a=1")]
    [TestCase("#deel", "./#deel")]
    [TestCase("/#deel", "./#deel")]
    public void AQueryOrAFragmentAlone_IsHomes(string given, string expected) =>
        Assert.That(SafeReturn.Of(given), Is.EqualTo(expected));

    /// <summary>A letter that only looks like a slash or a backslash is part of a name, and goes on encoded.</summary>
    [TestCase("/\uFF0Fx.test", "%EF%BC%8Fx.test")]
    [TestCase("/\uFF3Cx.test", "%EF%BC%BCx.test")]
    [TestCase("\u2215\u2215x.test", "%E2%88%95%E2%88%95x.test")]
    public void ALookAlikeSlash_IsEncoded(string given, string expected) =>
        Assert.That(SafeReturn.Of(given), Is.EqualTo(expected));

    /// <summary>An encoded slash, backslash or tab is part of a name, and stays encoded as it came.</summary>
    [TestCase("/%2Fx.test", "%2Fx.test")]
    [TestCase("%2F%2Fx.test", "%2F%2Fx.test")]
    [TestCase("/%5Cx.test", "%5Cx.test")]
    [TestCase("/%09/x.test", "%09/x.test")]
    [TestCase("/%252F%255Cx.test", "%252F%255Cx.test")]
    public void AnEncodedMark_StaysAName(string given, string expected) =>
        Assert.That(SafeReturn.Of(given), Is.EqualTo(expected));

    /// <summary>A page asked about again, as the provider buttons do, is the same page.</summary>
    [TestCase("./")]
    [TestCase("/my page")]
    [TestCase("/ge\u00EBrf")]
    [TestCase("/%252Fx")]
    [TestCase("/a%zz")]
    [TestCase("?a=1")]
    public void CheckedTwice_IsTheSame(string given) =>
        Assert.That(SafeReturn.Of(SafeReturn.Of(given)), Is.EqualTo(SafeReturn.Of(given)));

    /// <summary>With nowhere to go, it is home.</summary>
    [TestCase(null)]
    [TestCase("")]
    [TestCase("   ")]
    [TestCase("/")]
    public void NoAddress_IsHome(string? given) => IsHome(given);

    /// <summary>A backslash is no part of one of our pages.</summary>
    [TestCase("\\x.test")]
    [TestCase("\\\\x.test")]
    [TestCase("\\\\evil.test")]
    [TestCase("\\/x.test")]
    [TestCase("/\\x.test")]
    [TestCase("/\\\\x.test")]
    [TestCase("/\\/x.test")]
    [TestCase("/.\\x.test")]
    [TestCase("/a\\x.test")]
    public void ABackslash_IsHome(string given) => IsHome(given);

    /// <summary>Two slashes are never side by side.</summary>
    [TestCase("//x.test")]
    [TestCase("//evil.test/x")]
    [TestCase("///x.test")]
    [TestCase("/.//x.test")]
    [TestCase(".//x.test")]
    [TestCase("/a/..//x.test")]
    public void AnEmptyStep_IsHome(string given) => IsHome(given);

    /// <summary>A control character is no part of an address, wherever it stands.</summary>
    [TestCase('\t')]
    [TestCase('\n')]
    [TestCase('\r')]
    [TestCase('\0')]
    [TestCase('\u0085')]
    public void AControlCharacter_IsHome(char control)
    {
        Assert.Multiple(() =>
        {
            Assert.That(SafeReturn.Of($"{control}/x"), Is.EqualTo("./"), "at the start");
            Assert.That(SafeReturn.Of($"/{control}/x"), Is.EqualTo("./"), "after the first slash");
            Assert.That(SafeReturn.Of($"/gesels{control}x"), Is.EqualTo("./"), "further in");
            Assert.That(SafeReturn.Of($"/x{control}"), Is.EqualTo("./"), "at the end");
        });
    }

    /// <summary>A space at either end means the address isn't one of ours as written.</summary>
    [TestCase(" /x")]
    [TestCase("/x ")]
    [TestCase(" /profile ")]
    [TestCase(" //x.test")]
    [TestCase("\u00A0/x")]
    public void ASpaceAtAnEnd_IsHome(string given) => IsHome(given);

    /// <summary>A colon is refused wherever it stands; in a query it comes encoded.</summary>
    [TestCase("https://x.test")]
    [TestCase("https://evil.test")]
    [TestCase("https:x.test")]
    [TestCase("mailto:x")]
    [TestCase("javascript:alert(1)")]
    [TestCase("/a:b")]
    [TestCase("/x?u=https://a.test")]
    public void AColon_IsHome(string given) => IsHome(given);

    /// <summary>What no web address is written with isn't followed either.</summary>
    [TestCase("/a\"b")]
    [TestCase("/a<b>")]
    public void ACharacterNoAddressHas_IsHome(string given) => IsHome(given);

    /// <summary>Holds that this address is answered with home.</summary>
    private static void IsHome(string? given) => Assert.That(SafeReturn.Of(given), Is.EqualTo("./"));
}
