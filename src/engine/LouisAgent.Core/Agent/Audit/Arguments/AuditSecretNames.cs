using System.Text;

namespace LouisAgent.Core.Agent.Audit.Arguments;

/// <summary>
/// Whether a field's name is a secret's, so the audit never keeps its value readable: a word of the name, or two
/// neighbours joined, is one of the secret words, whatever its case.
/// </summary>
/// <remarks>
/// A name is split into whole words at camelCase, PascalCase, <c>_</c> and <c>-</c>, never searched for letters, so
/// <c>authHeader</c> is refused while <c>author</c> and <c>keyboardLayout</c> are not.
/// </remarks>
internal static class AuditSecretNames
{
    /// <summary>The words that make a name a secret's, each a whole word or two neighbours joined.</summary>
    private static readonly HashSet<string> SecretWords =
    [
        "key", "apikey", "secret", "token", "password", "passwd", "pass", "passphrase", "pwd", "salt", "credential",
        "credentials", "auth", "authorization", "bearer", "cookie", "jwt", "privatekey", "connectionstring"
    ];

    /// <summary>Whether a field's name is a secret's.</summary>
    public static bool IsSecret(string name)
    {
        List<string> words = WordsOf(name);
        var neighboursJoined = words.Zip(words.Skip(1), (first, second) => $"{first}{second}");
        return words.Concat(neighboursJoined).Any(SecretWords.Contains);
    }

    /// <summary>
    /// A name's words in lower case: <c>X-Api-Key</c> is x, api and key; <c>githubToken</c> github and token.
    /// </summary>
    private static List<string> WordsOf(string name)
    {
        var words = new List<string>();
        var word = new StringBuilder();
        for (var at = 0; at < name.Length; at++)
        {
            char letter = name[at];
            if (!char.IsLetterOrDigit(letter))
            {
                Flush();
                continue;
            }

            // A capital starts a word after a small letter, and ends a run of capitals before one: "XMLHttp" is xml
            // and http.
            bool nextIsSmall = at + 1 < name.Length && char.IsLower(name[at + 1]);
            if (char.IsUpper(letter) && word.Length > 0 && (char.IsLower(name[at - 1]) || nextIsSmall)) Flush();
            word.Append(char.ToLowerInvariant(letter));
        }

        Flush();
        return words;

        // The word so far, ended.
        void Flush()
        {
            if (word.Length == 0) return;
            words.Add(word.ToString());
            word.Clear();
        }
    }
}
