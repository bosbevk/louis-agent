using LouisAgent.Accounts.Endpoints.External;

namespace LouisAgent.Accounts.Tests.Endpoints.External;

/// <summary>Where a browser goes after a provider's sign-in: a plain path of this site, else home.</summary>
public class LocalPathTests
{
    /// <summary>A path of ours is kept as it is, and one the web gives without its first slash gets it.</summary>
    [TestCase("/", "/")]
    [TestCase("/gesels", "/gesels")]
    [TestCase("gesels", "/gesels")]
    [TestCase("profile", "/profile")]
    [TestCase("./", "/./")]
    [TestCase("/gesels/een/", "/gesels/een/")]
    [TestCase("/gesels?a=1&b=2#deel", "/gesels?a=1&b=2#deel")]
    [TestCase("?a=1", "/?a=1")]
    [TestCase("./?a=1", "/./?a=1")]
    [TestCase("/#deel", "/#deel")]
    [TestCase("/my%20page", "/my%20page")]
    [TestCase("/ge%C3%ABrf", "/ge%C3%ABrf")]
    [TestCase("/x?u=https%3A%2F%2Fa.test%2Fb", "/x?u=https%3A%2F%2Fa.test%2Fb")]
    public void APathOfOurs_IsKept(string given, string expected) =>
        Assert.That(LocalPath.Of(given), Is.EqualTo(expected));

    /// <summary>A header holds plain letters only, so a space inside or an accented letter goes out encoded.</summary>
    [TestCase("/my page", "/my%20page")]
    [TestCase("/ge\u00EBrf?q=\u00EB", "/ge%C3%ABrf?q=%C3%AB")]
    public void WhatAHeaderCannotHold_IsEncoded(string given, string expected) =>
        Assert.That(LocalPath.Of(given), Is.EqualTo(expected));

    /// <summary>A letter that only looks like a slash or a backslash is part of a name, and goes out encoded.</summary>
    [TestCase("/\uFF0Fx.test", "/%EF%BC%8Fx.test")]
    [TestCase("/\uFF3Cx.test", "/%EF%BC%BCx.test")]
    [TestCase("\u2215\u2215x.test", "/%E2%88%95%E2%88%95x.test")]
    public void ALookAlikeSlash_IsEncoded(string given, string expected) =>
        Assert.That(LocalPath.Of(given), Is.EqualTo(expected));

    /// <summary>An encoded slash, backslash or tab is part of a name, and stays encoded as it came.</summary>
    [TestCase("/%2Fx.test", "/%2Fx.test")]
    [TestCase("%2F%2Fx.test", "/%2F%2Fx.test")]
    [TestCase("/%5Cx.test", "/%5Cx.test")]
    [TestCase("/%09/x.test", "/%09/x.test")]
    [TestCase("/%252F%255Cx.test", "/%252F%255Cx.test")]
    public void AnEncodedMark_StaysAName(string given, string expected) =>
        Assert.That(LocalPath.Of(given), Is.EqualTo(expected));

    /// <summary>
    /// The callback asks about an address the challenge already checked, so a second look changes nothing.
    /// </summary>
    [TestCase("./")]
    [TestCase("/my page")]
    [TestCase("/ge\u00EBrf")]
    [TestCase("/%252Fx")]
    [TestCase("/a%zz")]
    public void CheckedTwice_IsTheSame(string given) =>
        Assert.That(LocalPath.Of(LocalPath.Of(given)), Is.EqualTo(LocalPath.Of(given)));

    [TestCase(null)]
    [TestCase("")]
    [TestCase("   ")]
    public void NoAddress_IsHome(string? given) => Assert.That(LocalPath.Of(given), Is.EqualTo("/"));

    [TestCase("\\x.test")]
    [TestCase("\\\\x.test")]
    [TestCase("\\/x.test")]
    [TestCase("/\\x.test")]
    [TestCase("/\\/x.test")]
    [TestCase("/.\\x.test")]
    [TestCase("/a\\x.test")]
    public void ABackslash_IsHome(string given) => Assert.That(LocalPath.Of(given), Is.EqualTo("/"));

    [TestCase("//x.test")]
    [TestCase("///x.test")]
    [TestCase("/.//x.test")]
    [TestCase(".//x.test")]
    [TestCase("/a/..//x.test")]
    public void AnEmptyStep_IsHome(string given) => Assert.That(LocalPath.Of(given), Is.EqualTo("/"));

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
            Assert.That(LocalPath.Of($"{control}/x"), Is.EqualTo("/"), "at the start");
            Assert.That(LocalPath.Of($"/{control}/x"), Is.EqualTo("/"), "after the first slash");
            Assert.That(LocalPath.Of($"/gesels{control}x"), Is.EqualTo("/"), "further in");
            Assert.That(LocalPath.Of($"/x{control}"), Is.EqualTo("/"), "at the end");
        });
    }

    [TestCase(" /x")]
    [TestCase("/x ")]
    [TestCase(" //x.test")]
    [TestCase("\u00A0/x")]
    public void ASpaceAtAnEnd_IsHome(string given) => Assert.That(LocalPath.Of(given), Is.EqualTo("/"));

    /// <summary>
    /// A colon is refused wherever it stands, as the web's own rule does; in a query it comes encoded.
    /// </summary>
    [TestCase("https://x.test")]
    [TestCase("https:x.test")]
    [TestCase("mailto:x")]
    [TestCase("/a:b")]
    [TestCase("/x?u=https://a.test")]
    public void AColon_IsHome(string given) => Assert.That(LocalPath.Of(given), Is.EqualTo("/"));

    /// <summary>What no web address is written with isn't sent on either.</summary>
    [TestCase("/a\"b")]
    [TestCase("/a<b>")]
    public void ACharacterNoAddressHas_IsHome(string given) => Assert.That(LocalPath.Of(given), Is.EqualTo("/"));
}
