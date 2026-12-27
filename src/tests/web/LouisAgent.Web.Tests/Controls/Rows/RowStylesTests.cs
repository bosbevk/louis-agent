using LouisAgent.Web.Testing.Styles.Sheets;

namespace LouisAgent.Web.Tests.Controls.Rows;

/// <summary>
/// The link row and the button row share one look. What only a button needs, such as its height and its words when it
/// waits, stays in the button's own sheet, so a page of link rows is drawn as it was.
/// </summary>
public class RowStylesTests
{
    private const string Shared = "src/web/LouisAgent.Web/Styles/web/tools/_list-row.scss";
    private const string Link = "src/web/LouisAgent.Web/Controls/Rows/RowLink.razor.scss";
    private const string Button = "src/web/LouisAgent.Web/Controls/Rows/RowButton.razor.scss";

    /// <summary>A link row is as low as it was, and takes no height from the shared look.</summary>
    [Test]
    public void ALinkRow_KeepsItsOwnHeight()
    {
        string shared = FoldedSheet.Read(Shared);
        string link = FoldedSheet.Read(Link);

        Assert.Multiple(() =>
        {
            Assert.That(link, Does.Contain("min-height: 24px;"));
            Assert.That(shared, Does.Not.Contain("min-height"));
        });
    }

    /// <summary>A link row wraps its words as it did, breaking none in the middle.</summary>
    [Test]
    public void ALinkRow_WrapsItsWordsAsItDid()
    {
        string sheets = FoldedSheet.Read(Shared) + FoldedSheet.Read(Link);

        Assert.Multiple(() =>
        {
            Assert.That(sheets, Does.Not.Contain("overflow-wrap"));
            Assert.That(sheets, Does.Not.Contain("white-space"));
        });
    }

    /// <summary>A button row is tall enough to press, and breaks a word too long for it.</summary>
    [Test]
    public void AButtonRow_IsTallEnoughToPress_AndBreaksALongWord()
    {
        string button = FoldedSheet.Read(Button);

        Assert.Multiple(() =>
        {
            Assert.That(button, Does.Contain("min-height: 52px;"));
            Assert.That(button, Does.Contain("overflow-wrap: anywhere;"));
        });
    }

    /// <summary>What stands at a button row's end can't take the whole row, or push the page sideways.</summary>
    [Test]
    public void AButtonRowsEnd_TakesHalfTheRowAtTheMost() =>
        Assert.That(FoldedSheet.Read(Button), Does.Contain("&-end { max-width: 50%; }"));

    /// <summary>
    /// A row that waits says why, so it is written in the theme's quiet words at full strength, not faded as a
    /// disabled button is.
    /// </summary>
    [Test]
    public void AWaitingButtonRow_StaysReadable() =>
        Assert.That(FoldedSheet.Read(Button),
            Does.Contain("&:disabled { opacity: 1; color: var(--bs-secondary-color); }"));
}
