using System.ComponentModel;
using LouisAgent.Choices;

namespace LouisAgent.Core.Web.Abstractions.Choices;

/// <summary>
/// The page renderers <c>Agent:PageRenderer</c> can name (ADR 0024), in the order the "supported" message lists
/// them; none picks Chrome when its address is set, else Tavily.
/// </summary>
[TypeConverter(typeof(SettingChoiceConverter<PageRendererKind>))]
public enum PageRendererKind
{
    /// <summary>Our own headless Chrome.</summary>
    Chrome,

    /// <summary>Tavily's extract, which draws the page on its side.</summary>
    Tavily,
}
