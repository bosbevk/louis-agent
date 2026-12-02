using System.Security.Cryptography;
using System.Text;
using LouisAgent.Abstractions.Prompts;
using LouisAgent.Choices;
using LouisAgent.SessionStream.Wire.Requests.Skills;
using LouisAgent.Core.Prompting.Headers.Agent.Reading;

namespace LouisAgent.Core.Prompting.Headers.Agent.Library;

/// <summary>
/// The version of a draft a person reads and decides on: a SHA-256 over its name, its <c>SKILL.md</c>, its parameters
/// and its script. A decision carries it, so it holds only for the draft the person was shown.
/// </summary>
/// <remarks>
/// The version number of an Optimistic Offline Lock, taken from the content itself, as an HTTP entity tag is, so
/// nothing has to count versions and two drafts with the same files are the same version. Each part is hashed after
/// its length, so text moved from one part to the next is a different draft; the example the skill was proved with
/// is left out, since the person decides on what the skill does, not on how it was tried.
/// </remarks>
/// <seealso href="https://martinfowler.com/eaaCatalog/optimisticOfflineLock.html">Fowler: Optimistic Offline Lock</seealso>
/// <seealso href="https://www.rfc-editor.org/rfc/rfc9110#name-etag">RFC 9110: ETag</seealso>
/// <param name="Value">The whole hash, 64 lowercase hex characters.</param>
public sealed record SkillDraftHash(string Value)
{
    /// <summary>The length written for a part that isn't there, which no file has.</summary>
    private const long Missing = -1;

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
        string skillFile = Path.Combine(folder, PromptFileName.Skill.Wire());
        Add(sha, BytesOf(skillFile));
        Add(sha, BytesOf(Path.Combine(folder, SkillFiles.ParametersFile)));
        Add(sha, ScriptOf(folder, skillFile) is { } script ? BytesOf(script) : null);
        return new SkillDraftHash(Convert.ToHexStringLower(sha.GetHashAndReset()));
    }

    /// <summary>A part, after its length; a part that isn't there is its own length and nothing else.</summary>
    private static void Add(IncrementalHash sha, byte[]? part)
    {
        sha.AppendData(BitConverter.GetBytes(part?.LongLength ?? Missing));
        if (part is not null) sha.AppendData(part);
    }

    /// <summary>A file's bytes; none when it isn't there.</summary>
    private static byte[]? BytesOf(string path) => File.Exists(path) ? File.ReadAllBytes(path) : null;

    /// <summary>
    /// The script the <c>SKILL.md</c>'s header names, inside the folder; none when the header doesn't read, names
    /// none or names one outside, which the draft's check says before any decision is asked.
    /// </summary>
    private static string? ScriptOf(string folder, string skillFile)
    {
        if (!File.Exists(skillFile)) return null;

        try
        {
            string? named = PromptHeaders.Split(skillFile, File.ReadAllText(skillFile)).Header?.Script;
            return named is null ? null : SkillFolderCheck.ScriptInside(folder, named);
        }
        catch (PromptHeaderException)
        {
            return null;
        }
    }
}
