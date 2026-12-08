using System.Text.RegularExpressions;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Core.Config.Messages;

namespace LouisAgent.Core.Tests.Config.Messages;

/// <summary>
/// A settings error about a secret, such as a key, a token or a password, names the setting and what is wrong, and
/// never has a hole a value of it could fill, so no log or exception ever carries the secret.
/// </summary>
public partial class SecretSettingMessagesTests
{
    /// <summary>The words that make a setting's name a secret's, each matched as a whole word of the name.</summary>
    private static readonly string[] SecretWords = ["key", "keys", "secret", "token", "password", "apikey"];

    /// <summary>No settings error that names a secret setting has a hole outside a setting's own name.</summary>
    [Test]
    public void NoErrorAboutASecretSetting_HasAHoleForItsValue() =>
        Assert.That(Enum.GetValues<ConfigErrorMessage>()
            .Select(member => (member, template: MessageText.Template(member)))
            .Where(each => NamesASecret(each.template) && ValueHolesOf(each.template).Any())
            .Select(each => each.member), Is.Empty);

    /// <summary>A hole beside a secret setting's name is found; one inside a setting's name is not.</summary>
    [Test]
    public void AValueHole_IsFound_AndASettingsNamePartIsNot() =>
        Assert.Multiple(() =>
        {
            Assert.That(NamesASecret("Agent:AuditHashKey '{Value}' is too short."), Is.True);
            Assert.That(ValueHolesOf("Agent:AuditHashKey '{Value}' is too short."), Is.EqualTo(new[] { "Value" }));
            Assert.That(ValueHolesOf("Agent:AgentPeers:{Name} has no key: set Agent:PeerKeys:{Name}."), Is.Empty);
            Assert.That(NamesASecret("Agent:Keyboard '{Value}' is unknown."), Is.False);
        });

    /// <summary>Whether a template names a setting one of whose words is a secret's.</summary>
    private static bool NamesASecret(string template) =>
        SettingName().Matches(template)
            .SelectMany(setting => setting.Value.Split(':'))
            .SelectMany(part => WordOf().Matches(part).Select(word => word.Value.ToLowerInvariant()))
            .Any(SecretWords.Contains);

    /// <summary>The holes of a template that stand outside every setting's name.</summary>
    private static IEnumerable<string> ValueHolesOf(string template) =>
        Hole().Matches(SettingName().Replace(template, "")).Select(hole => hole.Groups[1].Value);

    /// <summary>A setting's name, as <c>Agent:PeerKeys:{Name}</c>; not <c>Use on or off.</c></summary>
    [GeneratedRegex(@"[A-Z][A-Za-z]*(?::(?:[A-Z][A-Za-z]*|\{[A-Za-z]+\}))+", RegexOptions.NonBacktracking)]
    private static partial Regex SettingName();

    /// <summary>One word of a PascalCase name, as <c>Hash</c> in <c>AuditHashKey</c>; not the name whole.</summary>
    [GeneratedRegex("[A-Z][a-z]*|[a-z]+", RegexOptions.NonBacktracking)]
    private static partial Regex WordOf();

    /// <summary>A template's hole, as <c>{Value}</c>; not a brace standing alone.</summary>
    [GeneratedRegex(@"\{([A-Za-z]+)\}", RegexOptions.NonBacktracking)]
    private static partial Regex Hole();
}
