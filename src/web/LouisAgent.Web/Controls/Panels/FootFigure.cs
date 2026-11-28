namespace LouisAgent.Web.Controls.Panels;

/// <summary>
/// One figure at a <see cref="PanelFoot"/>: its label, its value in bold, and its whole detail on a hover.
/// </summary>
/// <param name="Label">What the figure is, before it.</param>
/// <param name="Value">The figure, which counts up to a new value.</param>
/// <param name="Detail">The whole of it, on a hover.</param>
public sealed record FootFigure(string Label, string Value, string? Detail);
