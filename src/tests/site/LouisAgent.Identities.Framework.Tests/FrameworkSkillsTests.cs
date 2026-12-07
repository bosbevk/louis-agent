using LouisAgent.Abstractions.Prompts;
using LouisAgent.Choices;
using LouisAgent.Core.Prompting;

namespace LouisAgent.Identities.Framework.Tests;

/// <summary>
/// The framework Orbi's prompts take the shape the public Orbi's do (CL64): its voice holds the rules it never breaks
/// and a table of the skills it reads for each job, and every skill opens with its Never, one to seven rules, then
/// shows an example and names its references.
/// </summary>
public class FrameworkSkillsTests
{
    /// <summary>Where the skills are among the identity's prompts.</summary>
    private const string SkillsFolder = "agents/louis-agent-framework/skills";

    /// <summary>The most rules a skill's Never holds.</summary>
    private const int MostNevers = 7;

    /// <summary>A prompt's text, its line breaks made one kind, so a checkout on any machine reads the same.</summary>
    private static string Read(string path)
    {
        using var stream = new FrameworkIdentity().Prompts.GetFileInfo($"agents/louis-agent-framework/{path}")
            .CreateReadStream();
        return new StreamReader(stream).ReadToEnd().ReplaceLineEndings("\n");
    }

    /// <summary>The skills' names: a folder each, holding its <c>SKILL.md</c> (CL68.1).</summary>
    private static IEnumerable<string> Skills() =>
        new FrameworkIdentity().Prompts.GetDirectoryContents(SkillsFolder).Select(folder => folder.Name);

    /// <summary>One skill's text, from the <c>SKILL.md</c> in its folder.</summary>
    private static string Skill(string name) => Read($"skills/{name}/{PromptFileName.Skill.Wire()}");

    /// <summary>How many numbered rules stand under a section, up to the next one.</summary>
    private static int Rules(string text, int section)
    {
        int next = text.IndexOf("\n## ", section + 1, StringComparison.Ordinal);
        string rules = next < 0 ? text[section..] : text[section..next];
        return rules.Split('\n').Count(line => line.Length > 2 && char.IsDigit(line[0]) && line[1] == '.');
    }

    /// <summary>Every skill: its Never first, one to seven rules, then its example, then its references.</summary>
    [Test]
    public void EverySkill_HasTheSkillShape()
    {
        var wrong = Skills().Where(name =>
        {
            string text = Skill(name);
            int never = text.IndexOf("\n## Never\n", StringComparison.Ordinal);
            int example = text.IndexOf("\n## An example\n", StringComparison.Ordinal);
            int references = text.IndexOf("\n## References\n", StringComparison.Ordinal);
            return never < 0 || never > example || example > references || Rules(text, never) is 0 or > MostNevers;
        }).ToList();

        Assert.Multiple(() =>
        {
            Assert.That(Skills().Count(), Is.GreaterThanOrEqualTo(4), "the skills were found");
            Assert.That(wrong, Is.Empty, "Never first (1 to 7 rules), then the example, then the references");
        });
    }

    /// <summary>The voice holds its rules once, at most seven, and a table of every on-demand skill it reads.</summary>
    [Test]
    public void TheVoice_HoldsItsNever_AndATableOfItsSkills()
    {
        string voice = Read("voice.md");
        int never = voice.IndexOf("\n## Never\n", StringComparison.Ordinal);
        int table = voice.IndexOf("\n## Your skills\n", StringComparison.Ordinal);
        var onDemand = Skills().Where(name => Skill(name).Contains("load: on-demand"))
            .Select(name => $"`louis-agent-framework/{name}`");

        Assert.Multiple(() =>
        {
            Assert.That(never, Is.GreaterThan(0), "the voice has its Never");
            Assert.That(never < 0 ? 0 : Rules(voice, never), Is.InRange(1, MostNevers));
            Assert.That(table, Is.GreaterThan(never), "its skills' table after its Never");
            Assert.That(onDemand.Where(skill => !voice.Contains(skill)), Is.Empty,
                "every on-demand skill in the table");
        });
    }

    /// <summary>
    /// F126.5.3: the pages Orbi opens tell the evals as they are built, so its map of them does too, never as being
    /// rebuilt or redesigned: one file of conversations each, the guide's, Orbi's own and the triage team's.
    /// </summary>
    [Test]
    public void TheSitePages_TellTheEvalsAsTheyAre()
    {
        string text = Skill("site-pages");

        Assert.Multiple(() =>
        {
            Assert.That(text, Does.Not.Contain("rebuilt").And.Not.Contain("redesign"));
            Assert.That(text, Does.Contain("one file of conversations").And.Contain("one page per run"));
        });
    }

    /// <summary>
    /// Under the code, every setting the program needs, one line each, not one of them; Orbi's baseline named only the
    /// model key.
    /// </summary>
    [Test]
    public void UnderTheCode_ItNamesEverySettingItNeeds() =>
        Assert.That(Skill("write-code"),
            Does.Contain("every setting it needs to run").And.Contain("a fenced block of its own"));

    /// <summary>
    /// A model key is set the way the page sets it, as a user secret, since a key is never written into a file the
    /// developer might commit; any other setting is a line of its own.
    /// </summary>
    [Test]
    public void UnderTheCode_AKeyIsSetAsTheUserSecretThePageGives() =>
        Assert.That(Skill("write-code"),
            Does.Contain("a key as the page's `dotnet user-secrets set` line")
                .And.Contain("any other setting as `NAME=value`"));

    /// <summary>
    /// Code comes whole from a listing, each file in its own block, the page's unchanged: Orbi once made up a program's
    /// calls and changed the page's composition.
    /// </summary>
    [Test]
    public void Code_ComesWholeFromAListing_ThePagesUnchanged()
    {
        string skill = Skill("write-code");

        Assert.Multiple(() =>
        {
            Assert.That(skill, Does.Contain("Never write a line no listing has"));
            Assert.That(skill, Does.Contain("Never change the page's listing"));
            Assert.That(skill, Does.Contain("src/docs/projects/LouisAgent.Cli.md"));
            Assert.That(Read("voice.md"), Does.Contain("`louis-agent-framework/write-code`"));
        });
    }

    /// <summary>
    /// FX237: never an answer without words, a page shown or a choice card alone; once in three Orbi answered a
    /// walkthrough so, as the guide did (FX233).
    /// </summary>
    [Test]
    public void AnAnswer_AlwaysHasWords_BeforeAnyPageOrCard() =>
        Assert.That(Skill("writing"), Does.Contain("Never an answer without words"));

    /// <summary>
    /// FX238: the doc's path is the last line of the words, and a listing's summary one sentence: Orbi wrote past the
    /// path, and once summed a listing up in two.
    /// </summary>
    [Test]
    public void TheDocsPath_EndsTheWords_AndAListingIsSummedUpInOneSentence()
    {
        Assert.That(Read("voice.md"), Does.Contain("the last line of your words"));
        Assert.That(Skill("explain-code"), Does.Contain("one sentence, never two"));
    }

    /// <summary>
    /// The skill's steps and its example stay on the listing's lines, as its first rule asks: neither tells where the
    /// listing is handed, nor where a type lives, since a doc says that and the lines don't.
    /// </summary>
    [Test]
    public void ExplainingCode_ItsStepsAndExample_StayOnTheListing() =>
        Assert.That(Skill("explain-code"),
            Does.Not.Contain("hands its builder").And.Not.Contain("where in the framework each type lives"));

    /// <summary>
    /// Each line of a listing gets one sentence and no second: Haiku's second sentence on a line is where a claim the
    /// lines don't hold came in, the file that calls this one or what runs after; and a sentence after the last
    /// call, summing the chain up, said where the method is handed. What a line plainly shows, the calls being one
    /// chain, stays allowed.
    /// </summary>
    [Test]
    public void ExplainingCode_EachLineGetsOneSentence_AndTheWalkEndsAtTheLast() =>
        Assert.That(Skill("explain-code"),
            Does.Contain("each in one sentence of its own, never two").And.Contain("ends the walk")
                .And.Contain("no sentence sums the chain up").And.Contain("plainly shows is on it")
                .And.Not.Contain("how the calls chain"));

    /// <summary>
    /// Once a page is open, the answer is one sentence on what to look at there, never two, since the page shows the
    /// rest; a walkthrough's stop keeps its own skill's two sentences.
    /// </summary>
    [Test]
    public void AfterAPageOpens_TheWholeAnswerIsOneSentence_AWalkthroughStopIsItsSkills() =>
        Assert.That(Read("voice.md"),
            Does.Contain("your whole answer is one sentence on what to look at there, never two")
                .And.Contain("A walkthrough's stop is your `louis-agent-framework/walk-a-page` skill's"));
}
