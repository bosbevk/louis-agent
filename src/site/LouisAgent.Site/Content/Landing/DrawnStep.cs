namespace LouisAgent.Site.Content.Landing;

/// <summary>
/// One step of how it works, as the landing shows it: a small drawing from the site's files, and the sentence that
/// says the step.
/// </summary>
/// <param name="Drawing">The step's drawing, from the site's root.</param>
/// <param name="Text">The sentence under the drawing.</param>
public sealed record DrawnStep(string Drawing, string Text);
