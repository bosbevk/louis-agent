namespace LouisAgent.Web.Tests.Rules.Styles.Surfaces.Fields;

/// <summary>
/// A choice field's open list is the theme's (FX263, Louis's pick, "Styled native select"): the select stays the
/// browser's own, and where the browser can hand its list over (<c>appearance: base-select</c>) the list is a float
/// of the surface tool on the menu's colour, the choice under the pointer and the chosen one tinted. A browser that
/// can't keeps its own list, so every rule for it sits inside the <c>@supports</c>.
/// </summary>
/// <remarks>Plain string checks on the sheet, its spaces and line ends folded to one space (ADR 0057).</remarks>
public class TheChoiceListIsTheThemesTests
{
    /// <summary>The framework's fields sheet, every run of spaces and line ends as one space.</summary>
    private static readonly string Fields = string.Join(' ', File.ReadAllText(Path.Combine(TestPaths.RepoRoot,
            "src/web/LouisAgent.Web/Styles/web/base/_fields.scss"))
        .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    /// <summary>The question the sheet asks the browser before it styles the list.</summary>
    private const string CanHandOver = "@supports (appearance: base-select)";

    /// <summary>The chosen item of an open list.</summary>
    private const string Chosen = "select.field-box option:checked";

    /// <summary>What the sheet holds for a browser that can hand the list over; nothing when it never asks.</summary>
    private static string WhereItCan => Fields.Split(CanHandOver, 2) is [_, var inside] ? inside : "";

    /// <summary>The select and its list are handed over together, which the browser asks for, and only there.</summary>
    [Test]
    public void TheSelectAndItsList_AreHandedOverTogether_OnlyWhereTheBrowserCan()
    {
        const string handedOver =
            "select.field-box, select.field-box::picker(select) { appearance: base-select; }";

        Assert.Multiple(() =>
        {
            Assert.That(Fields, Does.Contain(CanHandOver));
            Assert.That(WhereItCan, Does.Contain(handedOver));
            Assert.That(Fields.Split(CanHandOver)[0], Does.Not.Contain("::picker"));
        });
    }

    /// <summary>The list floats on the menu's colour, and the pointer's choice and the chosen one are tinted.</summary>
    [Test]
    public void TheList_IsAFloatOnTheMenusColour_ItsChoicesTinted() =>
        Assert.Multiple(() =>
        {
            Assert.That(WhereItCan, Does.Contain("@include surface.float($radius: 12px, $fill: var(--web-menu-bg));"));
            Assert.That(WhereItCan, Does.Contain(
                $"{Chosen} {{ font-weight: 600; @include surface.tint(var(--bs-primary-rgb), .14); }}"));
            Assert.That(WhereItCan, Does.Contain("@include surface.tint(var(--web-overlay-rgb), .07);"));
        });

    /// <summary>A field that can't be changed looks it, whatever kind of field it is.</summary>
    [Test]
    public void AFieldThatCantBeChanged_LooksIt() =>
        Assert.That(Fields,
            Does.Contain(".field-box:disabled { color: var(--bs-tertiary-color); cursor: not-allowed;"));
}
