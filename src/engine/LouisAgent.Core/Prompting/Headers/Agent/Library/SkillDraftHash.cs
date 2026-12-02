using System.Security.Cryptography;
using System.Text;
using LouisAgent.SessionStream.Wire.Requests.Skills;

namespace LouisAgent.Core.Prompting.Headers.Agent.Library;

/// <summary>
/// The version of a draft a person reads and decides on: a SHA-256 over its name and every file a run of it carries,
/// its <c>SKILL.md</c>, its parameters, its script and any file beside them. A decision carries it, so it holds only
/// for the draft the person was shown.
/// </summary>
/// <remarks>
/// The version number of an Optimistic Offline Lock, taken from the content itself, as an HTTP entity tag is, so
/// nothing has to count versions and two drafts with the same files are the same version. Each file is hashed by its
/// path and then its bytes, each after its length, so a file renamed, or text moved from one to the next, is a
/// different draft; the example the skill was proved with is left out, since the person decides on what the skill
/// does, not on how it was tried.
/// </remarks>
/// <seealso href="https://martinfowler.com/eaaCatalog/optimisticOfflineLock.html">Fowler: Optimistic Offline Lock</seealso>
/// <seealso href="https://www.rfc-editor.org/rfc/rfc9110#name-etag">RFC 9110: ETag</seealso>
/// <param name="Value">The whole hash, 64 lowercase hex characters.</param>
public sealed record SkillDraftHash(string Value)
{
    /// <summary>Its first 8 characters, as a card and a typed command show it.</summary>
    public string Short => ShortHash.Of(Value);

    /// <summary>
    /// The person named this version: the whole hash, or its start of at least the short form's length, as typed
    /// after /approve; too short a start could name more than one version, so it names none.
    /// </summary>
    public bool IsNamedBy(string? given) =>
        given is { Length: >= ShortHash.Length } && Value.StartsWith(given, StringComparison.OrdinalIgnoreCase);

    /// <summary>The hash of the draft of this name in this folder.</summary>
    public static SkillDraftHash Of(string name, string folder)
    {
        using var sha = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        Add(sha, Encoding.UTF8.GetBytes(name));

        // Every file a snapshot carries, in one order on every machine, each its path and then its bytes.
        IEnumerable<string> files = Directory.Exists(folder)
            ? Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories)
                .Select(file => Path.GetRelativePath(folder, file).Replace('\\', '/'))
                .Where(file => !file.StartsWith(ExamplesFolder, StringComparison.Ordinal))
                .Order(StringComparer.Ordinal)
            : [];
        foreach (string file in files)
        {
            Add(sha, Encoding.UTF8.GetBytes(file));
            Add(sha, File.ReadAllBytes(Path.Combine(folder, file)));
        }

        return new SkillDraftHash(Convert.ToHexStringLower(sha.GetHashAndReset()));
    }

    /// <summary>Where the example it was proved with sits, which the hash leaves out.</summary>
    private static readonly string ExamplesFolder = $"{Path.GetDirectoryName(SkillFiles.ExampleFile)}/";

    /// <summary>A part, after its length, so text moved from one part to the next is a different draft.</summary>
    private static void Add(IncrementalHash sha, byte[] part)
    {
        sha.AppendData(BitConverter.GetBytes(part.LongLength));
        sha.AppendData(part);
    }
}
