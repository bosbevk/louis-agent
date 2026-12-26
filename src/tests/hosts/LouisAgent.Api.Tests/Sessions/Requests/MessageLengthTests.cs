using LouisAgent.Api.Config.Limits;
using LouisAgent.Api.Sessions.Prompts;
using LouisAgent.Api.Sessions.Requests;
using LouisAgent.SessionStream.Wire.Requests;
using LouisAgent.SessionStream.Wire.Requests.Windows;

namespace LouisAgent.Api.Tests.Sessions.Requests;

/// <summary>
/// A message's length is its words, every part of the page it carries, the page of each window, and what is attached.
/// Whatever a message can carry many of, a place, a link or an attachment, counts as the prompt writes it.
/// </summary>
public class MessageLengthTests
{
    /// <summary>Five characters, so a part that isn't counted, or is counted twice, shows.</summary>
    private const string Five = "12345";

    /// <summary>A named part of a page, ten characters in all.</summary>
    private static readonly PageAreaRequest Ten = new(Five, Five);

    /// <summary>A page with nothing written on it.</summary>
    private static readonly PageRequest Blank = new(null, null, null);

    /// <summary>One page per part a page can carry, by the part's name, and how long that part is.</summary>
    private static readonly IReadOnlyDictionary<string, (PageRequest Page, int Length)> Parts =
        new Dictionary<string, (PageRequest, int)>
        {
            [nameof(PageRequest.Url)] = (Blank with { Url = Five }, 5),
            [nameof(PageRequest.Title)] = (Blank with { Title = Five }, 5),
            [nameof(PageRequest.Text)] = (Blank with { Text = Five }, 5),
            [nameof(PageRequest.Focus)] = (Blank with { Focus = Five }, 5),
            [nameof(PageRequest.Areas)] = (Blank with { Areas = [Ten, Ten] }, "12345 12345\n12345 12345".Length),
            [nameof(PageRequest.Links)] = (Blank with { Links = [Ten, Ten] }, "12345 12345\n12345 12345".Length),
            [nameof(PageRequest.InView)] = (Blank with { InView = Ten }, 10),
            [nameof(PageRequest.Open)] = (Blank with { Open = Ten }, 10),
            [nameof(PageRequest.Selected)] = (Blank with { Selected = Ten }, 10)
        };

    /// <summary>The names of the parts a page can carry, for a case each.</summary>
    private static IEnumerable<string> PartNames => Parts.Keys;

    /// <summary>One set of attachments per kind there is, and one of them all.</summary>
    private static IEnumerable<TestCaseData> AttachedSets()
    {
        var text = new AttachmentRequest("notes.txt", Five);
        var longText = new AttachmentRequest("long.txt", new string('x', 50));
        var empty = new AttachmentRequest("", null);
        // A photo's bytes aren't text, and a text sent beside them never reaches the model.
        var photo = new AttachmentRequest("photo.png", Five, [1, 2, 3], "image/png");

        yield return Named([text], "a text");
        yield return Named([longText], "a text that is cut");
        yield return Named([empty], "an empty text");
        yield return Named([photo], "a photo");
        yield return Named([text, longText, empty, photo, text], "all together");
        yield break;

        static TestCaseData Named(List<AttachmentRequest> attached, string name) =>
            new TestCaseData(attached).SetArgDisplayNames(name);
    }

    /// <summary>The words are as long as they were sent, with nothing trimmed.</summary>
    [Test]
    public void TheWords_AreCounted() =>
        Assert.That(LengthOf(new SendMessageRequest(" 12345 ", null)), Is.EqualTo(7));

    /// <summary>Each part of the page counts with the words.</summary>
    [TestCaseSource(nameof(PartNames))]
    public void EachPartOfThePage_CountsWithTheWords(string part)
    {
        var (page, length) = Parts[part];

        Assert.That(LengthOf(new SendMessageRequest(Five, null, page)), Is.EqualTo(5 + length));
    }

    /// <summary>A page's every part has its case above, so a part added to the wire is never left uncounted.</summary>
    [Test]
    public void EveryPartOfAPage_HasItsCase() =>
        Assert.That(PartNames, Is.EquivalentTo(typeof(PageRequest).GetProperties().Select(part => part.Name)));

    /// <summary>Each window's page counts, with the agent it names.</summary>
    [Test]
    public void EachWindowsPage_IsCounted()
    {
        var window = new WindowPageRequest(Five, Blank with { Text = Five });

        var message = new SendMessageRequest(Five, null, Windows: [window, window]);

        Assert.That(LengthOf(message), Is.EqualTo(25));
    }

    /// <summary>A body with nothing where a page, a window or a place should be counts what it does hold.</summary>
    [Test]
    public void AMissingPart_CountsForNothing()
    {
        var holed = Blank with { Areas = [null!, Ten], Links = [new PageAreaRequest(null, null)] };

        var message = new SendMessageRequest(null, null, holed, [null!, new WindowPageRequest(null!, null!)]);

        Assert.That(LengthOf(message), Is.EqualTo("12345 12345".Length));
    }

    /// <summary>An attached text counts with the lines the prompt puts around it, and the blank line before.</summary>
    [Test]
    public void AnAttachedText_CountsWithTheLinesAroundIt()
    {
        const string prompt = "12345\n\n[Attached file: 12345]\n```\n12345\n```";

        Assert.That(LengthOf(new SendMessageRequest(Five, [new AttachmentRequest(Five, Five)])),
            Is.EqualTo(prompt.Length));
    }

    /// <summary>
    /// Words and what is attached are as long as the prompt they make, whatever is attached: a text, one cut at the
    /// host's length, one with nothing in it, a photo, and all of them together.
    /// </summary>
    [TestCaseSource(nameof(AttachedSets))]
    public void WhatIsAttached_IsAsLongAsThePromptMakesIt(List<AttachmentRequest> attached)
    {
        var limits = new ApiLimits { AttachmentCharacters = 10 };
        var message = new SendMessageRequest(Five, attached);

        Assert.That(message.CountCharacters(limits), Is.EqualTo(TurnPrompt.Of(message, limits).Length));
    }

    /// <summary>The message's length on a host with its limits at their defaults.</summary>
    private static int LengthOf(SendMessageRequest message) => message.CountCharacters(new ApiLimits());
}
