using LouisAgent.Choices;
using LouisAgent.Evals.Contracts.Api;
using LouisAgent.Web.Evals.Client;
using LouisAgent.Web.Evals.Words;
using LouisAgent.Web.Evals.Words.Parts;
using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Evals.Components.Runs;

/// <summary>
/// An eval's runs, where the run before is found. The rows come in the API's order, newest first, and the open one
/// is marked for the eye and for a screen reader.
/// </summary>
public partial class RunRows
{
    /// <summary>The eval the runs belong to.</summary>
    [Parameter, EditorRequired]
    public string Eval { get; set; } = "";

    /// <summary>Its runs, as the API lists them.</summary>
    [Parameter, EditorRequired]
    public IReadOnlyList<RunRow> Rows { get; set; } = [];

    /// <summary>The run whose page this is.</summary>
    [Parameter, EditorRequired]
    public string Open { get; set; } = "";

    /// <summary>The runs' title.</summary>
    private static string Title => EvalsWords.Words[EvalsPart.RunsTitle];

    /// <summary>Whether a run is the one whose page this is.</summary>
    private bool IsOpen(RunRow row) => row.Id == Open;

    /// <summary>A run's own page.</summary>
    private string PageOf(RunRow row) => EvalAddress.RunPageOf(Eval, row.Id);

    /// <summary>What a run ran: its kind, its repeats and the judge that marked it.</summary>
    private static string WhatOf(RunRow row)
    {
        string repeats = EvalsWords.Count(row.Repeats, EvalsPart.Repeat, EvalsPart.Repeats);
        string judge = EvalsWords.Fill(EvalsPart.JudgedBy, EvalsWords.SayModel(row.JudgeModel));
        return $"{row.Kind.Wire()} · {repeats} · {judge}";
    }

    /// <summary>How a run went: how many of its conversations passed.</summary>
    private static string PassedOf(RunRow row) => EvalsWords.Fill(EvalsPart.RunPassed, row.Passed, row.Conversations);
}
