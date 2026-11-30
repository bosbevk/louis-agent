using LouisAgent.Choices;
using LouisAgent.Identities.Guide;

namespace LouisAgent.Site.Components.Guide;

/// <summary>
/// The site's guide standing in a place a page gives it (F185.3), such as the guesthouse's lit window on the
/// landing: the framework's <c>ChatWidget</c> in place, always open, as the same guide the bar at the page's foot is,
/// with the same words.
/// </summary>
/// <remarks>
/// Wrapped once, as <see cref="ExpertChat"/> wraps the bar, so a page places one tag and never configures the guide
/// a second time. Both read <see cref="GuideWords"/>, so the bar and the window cannot say different things.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0125-a-site-is-configured-framework-components.md">ADR 0125: a site is configured framework components</seealso>
public partial class WindowGuide
{
    /// <summary>Who answers: the guide, by the name the site's catalogue runs it under.</summary>
    private static string Identity => GuideIdentityName.LouisAgentGuide.Wire();
}
