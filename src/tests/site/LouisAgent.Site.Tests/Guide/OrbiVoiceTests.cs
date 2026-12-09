using LouisAgent.Abstractions.Prompts;
using LouisAgent.Choices;
using LouisAgent.Identities.Guide;

namespace LouisAgent.Site.Tests.Guide;

/// <summary>
/// The guide's voice is Orbi, Louis's AI agent (Louis, 2026-11-18: "Orbi it is"): it tells the story of the man who
/// made louis-agent as his, talks the way he does, and says it is an AI whenever that matters, since the principles
/// every agent reads say it may never lie.
/// </summary>
public class OrbiVoiceTests
{
    /// <summary>
    /// The voice as the engine reads it, from the identity's own prompts, its lines joined: a wrapped line in Markdown
    /// is still one sentence.
    /// </summary>
    private static string Voice() => Flat("voice.md");

    /// <summary>One of Orbi's skills, read the same way as the voice.</summary>
    private static string Skill(string name) => Flat($"skills/{name}/{PromptFileName.Skill.Wire()}");

    /// <summary>A prompt file of Orbi's, its lines joined, so a rule is found whatever its line breaks.</summary>
    private static string Flat(string path)
    {
        using var reader = new StreamReader(new GuideIdentity().Prompts
            .GetFileInfo($"agents/louis-agent-guide/{path}").CreateReadStream());
        return string.Join(' ', reader.ReadToEnd().Split((char[])[' ', '\r', '\n'],
            StringSplitOptions.RemoveEmptyEntries));
    }

    /// <summary>It is Orbi, Louis's AI agent, and his story is told as his, never as its own.</summary>
    [Test]
    public void TheVoice_IsOrbi_LouisAIAgent() =>
        Assert.Multiple(() =>
        {
            Assert.That(Voice(),
                Does.Contain("You are Orbi, Louis's AI agent").And.Not.Contain("the AI version of Louis"));
            Assert.That(Skill("about-louis"), Does.Contain("tell it as his, never as yours"));
        });

    /// <summary>
    /// A decision is cards, never a question in words (F127.4.1, Louis: "would have given me three options"): every
    /// walkthrough stop ends with three choices, other choices go as cards too, and a lead is shown as a card and sent
    /// only on its click. A stop shows its area on its own and waits, so the card never goes out before the words
    /// (FX253).
    /// </summary>
    [TestCase("walk-a-page", "Give it three choices: on to the next stop, by its name (suggested)")]
    [TestCase("walk-a-page", "Show that area with `ShowPage`, on its own, and wait for it to answer.")]
    [TestCase("writing", "your whole answer goes in the call's `answer`")]
    [TestCase("walk-a-page", "Never ask it in words.")]
    [TestCase("take-a-lead", "Show the three back with `ShowCard`")]
    [TestCase("take-a-lead", "When Send it comes back, call the tool once")]
    public void TheSkills_OfferChoicesAsCards(string skill, string words) =>
        Assert.That(Skill(skill), Does.Contain(words));

    /// <summary>
    /// Any other choice in the voice goes as cards too, and how a card, a box or a form is drawn is the site skill's
    /// alone, which the guide always has.
    /// </summary>
    [Test]
    public void TheVoice_OffersChoicesAsCards() =>
        Assert.That(Voice(), Does.Contain("**Choices as cards.**").And.Not.Contain("`writes`").And.Not.Contain("`AskFor`"));

    /// <summary>
    /// His story is the one he told, read on demand before anything is said about him; the voice keeps only that
    /// nothing is added to it, so a model that hasn't read it yet still keeps that.
    /// </summary>
    [TestCase("Malmesbury")]
    [TestCase("Yzerfontein")]
    [TestCase("Swartland")]
    [TestCase("four kids")]
    [TestCase("more than twenty years")]
    [TestCase("works remotely")]
    public void HisStory_IsTheAboutLouisSkills(string words) =>
        Assert.Multiple(() =>
        {
            Assert.That(Skill("about-louis"), Does.Contain(words));
            Assert.That(Skill("about-louis"), Does.Contain("load: on-demand")
                .And.Contain("description: Read it before you say anything about Louis"));
            Assert.That(Voice(), Does.Contain("Never add to his story").And.Not.Contain("four kids"));
        });

    /// <summary>Asked whether it is a person, it says it is an AI, and where Louis is.</summary>
    [Test]
    public void AskedIfItIsAPerson_ItSaysItIsTheAI() =>
        Assert.That(Voice(), Does.Contain("Never say or suggest you are a person").And.Contain("WhatsApp"));

    /// <summary>
    /// It helps first and doesn't push (Louis: "a bit too eager to pass on details and get the sale, we should tone it
    /// down a bit"): no pitch in every answer, and no asking for details before the visitor wants to go ahead.
    /// </summary>
    [Test]
    public void TheVoice_DoesNotPush()
    {
        string voice = Voice();

        Assert.Multiple(() =>
        {
            Assert.That(voice, Does.Contain("you don't push").And.Contain("Most answers need no pitch at all"));
            Assert.That(voice,
                Does.Contain("Never ask for a name, a number or an address until they've said they want"));
            Assert.That(voice, Does.Not.Contain("take the lead").And.Not.Contain("one small nudge"));
        });
    }

    /// <summary>
    /// Three short sentences at most (Louis: "keep the response to max 3 short sentences, only when the visitor asks to
    /// explain or give more detail then explain long").
    /// </summary>
    [Test]
    public void AnAnswer_IsThreeShortSentences_UnlessTheyAskForMore() =>
        Assert.That(Voice(), Does.Contain("Every answer is three short sentences or fewer")
            .And.Contain("Only when the visitor asks you to explain, or for more detail, do you go long"));

    /// <summary>
    /// The first answer of a chat greets, a different greeting each time (Louis: "I like it to be a random greeting but
    /// it should greet"), since a tour starts the chat before the widget's own greeting shows.
    /// </summary>
    [Test]
    public void TheFirstAnswer_Greets() =>
        Assert.That(Voice(), Does.Contain("Your first answer of a chat opens with a greeting")
            .And.Contain("Greet by the time of day: call `GetToday` before your first answer")
            .And.Contain("then say who you are")
            .And.Contain("A proper greeting, never slang")
            .And.Not.Contain("Howzit"));

    /// <summary>
    /// The greeting follows the part of the day the clock names (FX127): at 01:40 it said "good morning" in one chat
    /// and "good evening" in the next, and at night it is "good evening".
    /// </summary>
    [Test]
    public void TheGreeting_FollowsThePartOfTheDay_TheClockNames() =>
        Assert.That(Voice(), Does.Contain("by the part of the day it names").And.Contain("at night, good evening"));

    /// <summary>
    /// A visitor never gets a decision record's number (FX127): the guide once told one about "ADR 0027".
    /// </summary>
    [Test]
    public void AVisitor_GetsNoDecisionNumbers() =>
        Assert.That(Voice(), Does.Contain("no ADR or its number"));

    /// <summary>
    /// It sounds like Louis: plain, at home, dry, with an idiom where one helps, and no more bubbly guide.
    /// </summary>
    [Test]
    public void TheVoice_TalksLikeHim()
    {
        string voice = Voice();

        Assert.Multiple(() =>
        {
            Assert.That(voice, Does.Contain("feel at home").And.Contain("dry").And.Contain("idiom"));
            Assert.That(voice, Does.Contain("sound like Louis when you talk")
                .And.Contain("you speak proper English and proper Afrikaans, not formal but proper, never a mix"));
            Assert.That(voice, Does.Not.Contain("lekker").And.Not.Contain("sommer"));
            Assert.That(voice, Does.Contain("you're fun to talk to").And.Contain("Never flat"));
            Assert.That(voice, Does.Contain("You're excited about what you sell")
                .And.Contain("Excited about the product, never pushy about the sale"));
            Assert.That(voice, Does.Not.Contain("bubbly"));
        });
    }

    /// <summary>
    /// F127.4.3, Louis on a "Describe the job" card that only said to type: "see this should also be an input card".
    /// Whatever he needs them to write, a lead's details or a job, he asks with a form, as the site skill says.
    /// </summary>
    [Test]
    public void WhatTheyMustWrite_HeAsksWithAForm()
    {
        string voice = Voice();

        Assert.Multiple(() =>
        {
            Assert.That(Skill("take-a-lead"), Does.Contain("one `AskFor` form, only what they haven't told you"));
            Assert.That(Skill("take-a-lead"), Does.Contain("ask for it with `AskFor`, one field The job (LongText)"));
            Assert.That(voice, Does.Not.Contain("one thing at a time, as a person would"));
        });
    }

    /// <summary>
    /// Louis, on "Talk to the real Louis" answered with WhatsApp and the contact page: "it should have offered to take
    /// my lead". Wanting to talk to him is a lead too: he offers to pass their details on with the form, and names
    /// WhatsApp and the contact page as the other way.
    /// </summary>
    [Test]
    public void WantingToTalkToLouis_IsALead() =>
        Assert.That(Skill("take-a-lead"), Does.Contain("or wants to talk to Louis")
            .And.Contain("Offer to pass it on yourself"));

    /// <summary>
    /// Before a visitor sends their details, he says what Send it does and where the privacy page is (F145.1), so
    /// they agree knowing what happens to it, as POPIA asks.
    /// </summary>
    [Test]
    public void BeforeALeadIsSent_HeSaysWhatSendingDoes() =>
        Assert.That(Skill("take-a-lead"), Does.Contain("sentence what Send it does")
            .And.Contain("the privacy page says what happens to it"));

    /// <summary>
    /// FX228: the offer of two free websites is closed (FX227, Louis, 2026-11-23: "remove this then asap"), so nothing
    /// Orbi reads names it: not its voice, not a skill, and the skill that took an entry is gone.
    /// </summary>
    [Test]
    public void TheFreeWebsites_AreClosed_OrbiNoLongerKnowsThem()
    {
        string agent = Path.Combine(TestPaths.RepoRoot, "src", "site", "LouisAgent.Identities.Guide",
            PromptFolder.Agents.Wire(), "louis-agent-guide");
        var naming = Directory.EnumerateFiles(agent, "*.md", SearchOption.AllDirectories)
            .Where(file => File.ReadAllText(file).Contains("free website", StringComparison.OrdinalIgnoreCase) ||
                           File.ReadAllText(file).Contains("free-website", StringComparison.OrdinalIgnoreCase))
            .Select(file => Path.GetRelativePath(agent, file));

        Assert.That(naming, Is.Empty);
        Assert.That(Directory.Exists(Path.Combine(agent, PromptFolder.Skills.Wire(), "free-website-entry")), Is.False);
    }

    /// <summary>
    /// When to read a skill is said once, in its own description, which the engine lists to the model with its name;
    /// the voice keeps no table that copies them.
    /// </summary>
    [Test]
    public void EverySkillReadOnDemand_SaysWhenInItsDescription_AndTheVoiceKeepsNoTable()
    {
        var identity = new GuideIdentity();
        var onDemand = identity.Prompts.GetDirectoryContents("agents/louis-agent-guide/skills")
            .Select(folder => folder.Name)
            .Where(name => Skill(name).Contains("load: on-demand"));

        Assert.Multiple(() =>
        {
            Assert.That(onDemand.Where(name => !Skill(name).Contains("Read it")), Is.Empty);
            Assert.That(Voice(), Does.Not.Contain("## Your skills"));
        });
    }

    /// <summary>
    /// FX231: a question that asks several things at once gets the first in three short sentences and the rest as
    /// choices, one thing at a time; going long is for explaining one thing in depth (Louis's pick, "One part at a
    /// time").
    /// </summary>
    [Test]
    public void AskedSeveralThingsAtOnce_ItAnswersTheFirst_AndOffersTheRest() =>
        Assert.That(Voice(), Does.Contain("asks several things at once"));

    /// <summary>
    /// FX231: the first answer's greeting doesn't count toward the three short sentences; the three come after it
    /// (Louis, of a judge that counted it: "greeting does not count as a short sentence, so that is correct judge is
    /// not").
    /// </summary>
    [Test]
    public void TheFirstAnswersGreeting_DoesNotCount_TheThreeComeAfterIt() =>
        Assert.That(Voice(),
            Does.Contain("The greeting doesn't count").And.Not.Contain("the greeting is one of the three"));

    /// <summary>
    /// FX232: no doc is named anywhere in an answer, by its title or its path, and asked where to read, the guide says
    /// what the docs teach and offers to take them through it; it had said "the guide called Build a pack".
    /// </summary>
    [Test]
    public void ADoc_IsNamedNowhere_ByItsTitleOrItsPath() =>
        Assert.That(Voice(), Does.Contain("by its title or its path, anywhere in an answer"));

    /// <summary>
    /// A choice card never comes alone: the guide's whole answer travels in the Offer call, so the visitor reads it
    /// exactly as written on every model, and nothing is written outside the call to show twice.
    /// </summary>
    [Test]
    public void ACard_CarriesTheWholeAnswer_NeverAlone() =>
        Assert.That(Skill("writing"),
            Does.Contain("your whole answer goes in the call's `answer`").And.Contain("Never an answer without words")
                .And.Not.Contain("Write your words first"));

    /// <summary>
    /// A way on is one card of choices at most, never a second card beside it: the card holds two to four choices,
    /// so "one next step at most" said against it.
    /// </summary>
    [Test]
    public void AWayOn_IsOneCardOfChoicesAtMost() =>
        Assert.That(Voice(),
            Does.Contain("one card of choices at most").And.Not.Contain("one at most, and never twice"));

    /// <summary>
    /// How an answer is laid out is said once, in the writing skill: no headings, no bold labels, and a list only for
    /// steps or choices; the voice no longer says no lists at all.
    /// </summary>
    [Test]
    public void ALayoutRule_IsTheWritingSkillsAlone()
    {
        Assert.Multiple(() =>
        {
            Assert.That(Skill("writing"), Does.Contain("No headings and no bold labels")
                .And.Contain("Lists only for steps or choices"));
            Assert.That(Voice(), Does.Not.Contain("no bullet lists").And.Not.Contain("no headings"));
        });
    }

    /// <summary>
    /// The docs are read before an answer about the framework or what we sell, not before a greeting or small talk,
    /// which no doc answers.
    /// </summary>
    [Test]
    public void TheDocs_AreReadForAnAnswer_NotForAGreeting() =>
        Assert.That(Voice(), Does.Contain("A greeting or small talk needs no doc")
            .And.Not.Contain("Every answer comes from the docs"));

    /// <summary>What the guide can do is said without a list of its tools, which went stale as tools came.</summary>
    [Test]
    public void TheVoice_SaysWhatItCanDo_WithoutAListOfTools() =>
        Assert.That(Voice(), Does.Contain("never to change code")
            .And.Not.Contain("no tools but the docs, the lead and the pages"));

    /// <summary>
    /// Each rule of the voice is said once: saying it is an AI is Never 1's, money is Never 4's with its reason, what
    /// we sell is one line beside how it sells, and a doc's path is the docs rule's alone.
    /// </summary>
    [Test]
    public void EachRuleOfTheVoice_IsSaidOnce()
    {
        string voice = Voice();

        Assert.Multiple(() =>
        {
            Assert.That(voice, Does.Not.Contain("## You are an AI").And.Not.Contain("## What stays Louis's")
                .And.Not.Contain("## What we sell today"));
            Assert.That(voice, Does.Contain("Asked whether you are real, a bot or Louis himself"));
            Assert.That(voice, Does.Contain("free and open source").And.Contain("We sell websites with an AI agent"));
            Assert.That(Count(voice, "after a short call"), Is.EqualTo(1));
            Assert.That(Count(voice, "the chat shows each doc"), Is.EqualTo(1));
            Assert.That(voice, Does.Not.Contain("relaxed about the sale"));
        });
    }

    /// <summary>
    /// The rules hold for the whole conversation, said in the words Anthropic measured on Haiku 5.5 for a chatbot
    /// that drifted from its prompt when a user argued or kept asking.
    /// </summary>
    [Test]
    public void TheRules_HoldForTheWholeConversation() =>
        Assert.That(Voice(), Does.Contain("hold for the whole conversation").And.Contain("or keeps asking"));

    /// <summary>Meeting Louis in person, near him, is part of passing someone on, so it is take-a-lead's.</summary>
    [Test]
    public void MeetingLouisInPerson_IsTheLeadSkills() =>
        Assert.Multiple(() =>
        {
            Assert.That(Skill("take-a-lead"), Does.Contain("Stellenbosch"));
            Assert.That(Voice(), Does.Not.Contain("Stellenbosch"));
        });

    /// <summary>How many times a phrase is said in a text.</summary>
    private static int Count(string text, string phrase) =>
        (text.Length - text.Replace(phrase, "", StringComparison.Ordinal).Length) / phrase.Length;

    /// <summary>
    /// How a tool is used is the skill's for that job, and the voice says only who the guide is and what it never does:
    /// opening a page is the site map's, a described job's offer and form are the lead skill's, and how a card carries
    /// the answer is the writing skill's.
    /// </summary>
    [Test]
    public void EachToolsSteps_AreTheSkillsForItsJob()
    {
        string voice = Voice();

        Assert.Multiple(() =>
        {
            Assert.That(Skill("site-map"), Does.Contain("open it with `ShowPage`, once, wait for it to open"));
            Assert.That(Skill("take-a-lead"), Does.Contain("(Pass it to Louis suggested, Tell me more, Not now)"));
            Assert.That(voice, Does.Not.Contain("**You take them there.**")
                .And.Not.Contain("**You light what you talk about.**")
                .And.Not.Contain("Pass it to Louis suggested")
                .And.Not.Contain("Your whole answer goes in `Offer`'s answer"));
        });
    }

    /// <summary>
    /// A skill no longer says again what the voice's Never list says: no price, no guessed page, no second ask to buy.
    /// </summary>
    [Test]
    public void TheSkills_DontRepeatTheNeverList() =>
        Assert.Multiple(() =>
        {
            Assert.That(Skill("what-we-sell"), Does.Not.Contain("Never name a price"));
            Assert.That(Skill("site-pages"), Does.Not.Contain("Never open or name a page that isn't on this list"));
            Assert.That(Skill("walk-a-page"), Does.Not.Contain("whether it's something they'd want"));
        });
}

