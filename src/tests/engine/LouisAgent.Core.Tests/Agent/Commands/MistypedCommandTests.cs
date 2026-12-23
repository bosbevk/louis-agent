using LouisAgent.Core.Agent.Commands;
using LouisAgent.Core.Prompting.Headers.Agent.Library;

namespace LouisAgent.Core.Tests.Agent.Commands;

/// <summary>
/// A command typed wrong is answered here with the one it looks like, or with where the commands are listed, and never
/// reaches the model. A path, a sentence or a word with anything but plain letters in it is a message.
/// </summary>
public class MistypedCommandTests
{
    /// <summary>What a person's input is answered with, on a host where reading a skill fails the test.</summary>
    private static Task<string?> AnswerToAsync(string input)
    {
        Func<ISkillLibrary> untouched = () => throw new AssertionException("a mistyped command reads no skill");
        var noTools = new ToolList([], approvals: null, toolsetNotes: null);
        return new UserCommands(untouched, new SkillDecisions(untouched), () => null, noTools)
            .HandleAsync(input, sessionUsage: null);
    }

    /// <summary>
    /// One slip from a command, a letter too many, one missing, one wrong or two swapped, is answered with that
    /// command, whatever follows it and however it is cased.
    /// </summary>
    [TestCase("/usgae", "/usgae", "/usage")]
    [TestCase("  /USGAE  ", "/USGAE", "/usage")]
    [TestCase("/usagge", "/usagge", "/usage")]
    [TestCase("/usages", "/usages", "/usage")]
    [TestCase("/usag", "/usag", "/usage")]
    [TestCase("/sage", "/sage", "/usage")]
    [TestCase("/usagr", "/usagr", "/usage")]
    [TestCase("/hepl", "/hepl", "/help")]
    [TestCase("/tolls", "/tolls", "/tools")]
    [TestCase("/skill line-count", "/skill", "/skills")]
    [TestCase("/aprove line-count 4c0e81fb", "/aprove", "/approve")]
    [TestCase("/rejetc line-count", "/rejetc", "/reject")]
    public async Task AMistypedCommand_IsAnsweredWithTheNearest(string input, string typed, string nearest) =>
        Assert.That(await AnswerToAsync(input), Is.EqualTo($"I don't know {typed}, did you mean {nearest}?"));

    /// <summary>A lone word no command is near is answered with where the commands are listed.</summary>
    [TestCase("/foo")]
    [TestCase("/")]
    [TestCase("/tmp")]
    [TestCase("/exit")]
    [TestCase("/skil")]
    [TestCase("/usageee")]
    public async Task ALoneWordNoCommandIsNear_PointsAtHelp(string input) =>
        Assert.That(await AnswerToAsync(input), Is.EqualTo($"I don't know {input}. /help lists what you can type."));

    /// <summary>
    /// A path, a sentence, a comment, a skill's name and a word in letters no command has are messages for the model.
    /// So is a word that came with a file, whose text a host puts under it after a blank line.
    /// </summary>
    [TestCase("/home/louis/x")]
    [TestCase("/home/louis/x is where it is")]
    [TestCase("/etc is full, why?")]
    [TestCase("/temp is full")]
    [TestCase("/unknown thing")]
    [TestCase("/aprov line-count 4c0e81fb")]
    [TestCase("/notes.md")]
    [TestCase("// TODO")]
    [TestCase("/ usage")]
    [TestCase("/line-count")]
    [TestCase("/été")]
    [TestCase("usgae")]
    [TestCase("/usgae\n\nAttached file notes.md:\nMelktert on Sunday.")]
    public async Task AMessageThatOpensWithASlash_IsForTheModel(string input) =>
        Assert.That(await AnswerToAsync(input), Is.Null);

    /// <summary>
    /// The answer repeats what was typed, so a word that holds a character you don't see, or one that could drive a
    /// terminal, gets no answer at all.
    /// </summary>
    [TestCase("/us\u200Bgae", TestName = "Never repeated: a space of no width")]
    [TestCase("/usgae\u202E", TestName = "Never repeated: a turn of the reading direction")]
    [TestCase("/usg\u001B[2Jae", TestName = "Never repeated: a terminal's own code")]
    [TestCase("/usg\u0007ae", TestName = "Never repeated: a bell")]
    [TestCase("/usga\u0301e", TestName = "Never repeated: a mark that joins the letter before it")]
    [TestCase("/us\u3164gae", TestName = "Never repeated: a letter that draws nothing")]
    [TestCase("/\u3164", TestName = "Never repeated: only a letter that draws nothing")]
    public async Task AWordWithACharacterThatHides_IsNeverRepeated(string input) =>
        Assert.That(await AnswerToAsync(input), Is.Null);
}
