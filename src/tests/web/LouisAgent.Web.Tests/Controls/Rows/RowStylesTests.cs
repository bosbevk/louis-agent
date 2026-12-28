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

    /// <summary>The name is what a person looks for, so a button row writes it large and bold.</summary>
    [Test]
    public void AButtonRowsName_IsLargeAndBold() =>
        Assert.That(FoldedSheet.Read(Button), Does.Contain("&-heading { font-size: 16px; font-weight: 700; }"));

    /// <summary>Each row is alone in its list item, so the list draws the line under all but the last.</summary>
    [Test]
    public void AListOfRows_PartsThemWithALine() =>
        Assert.That(FoldedSheet.Read("src/web/LouisAgent.Web/Controls/Rows/RowList.razor.scss"),
            Does.Contain("::deep li:not(:last-child) > .row-link { @include surface.rule(bottom); }"));

    /// <summary>The current row of either kind is tinted by the same rule.</summary>
    [Test]
    public void TheCurrentRow_IsTinted_InBothKinds() =>
        Assert.That(FoldedSheet.Read(Shared), Does.Contain("&.is-current {"));

    /// <summary>The arrow a row ends with is in the icon set, or the row would end in a blank square.</summary>
    [Test]
    public void TheArrowARowEndsWith_IsInTheIconSet() =>
        Assert.That(FoldedSheet.Read("src/web/LouisAgent.Web/Styles/web/chat/_bars.scss"),
            Does.Contain(".i-chevron-right {"));

    /// <summary>
    /// A row that waits says why, so it is written in the theme's quiet words at full strength, not faded as a
    /// disabled button is.
    /// </summary>
    [Test]
    public void AWaitingButtonRow_StaysReadable() =>
        Assert.That(FoldedSheet.Read(Button),
            Does.Contain("&:disabled { opacity: 1; color: var(--bs-secondary-color); }"));
}
