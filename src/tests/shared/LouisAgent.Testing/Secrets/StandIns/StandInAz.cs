using System.Text.Json;

namespace LouisAgent.Testing.Secrets.StandIns;

/// <summary>
/// A stand-in for Azure's command line: it answers each question it was given an answer for, word for word, and
/// refuses any other. It keeps every question it was asked, so a test sees what a script did.
/// </summary>
public sealed class StandInAz
{
    /// <summary>The file beside the script that holds the answers.</summary>
    public const string AnswersFile = "az-answers.json";

    /// <summary>The file beside the script that every question is written down in, one line each.</summary>
    public const string AskedFile = "az-asked.txt";

    /// <summary>The answers so far, each by its question: az's arguments with a space between them.</summary>
    private readonly Dictionary<string, Answer> _answers = [];

    /// <summary>The PowerShell the stand-in runs.</summary>
    public static IReadOnlyList<string> Script { get; } =
    [
        "$asked = \"$args\"",
        $"$asked | Add-Content -LiteralPath (Join-Path $PSScriptRoot '{AskedFile}')",
        $"$answers = Get-Content -Raw -LiteralPath (Join-Path $PSScriptRoot '{AnswersFile}')",
        "$answer = ($answers | ConvertFrom-Json -AsHashtable)[$asked]",
        "if ($null -eq $answer) { [Console]::Error.WriteLine(\"ERROR: no answer for: $asked\"); exit 2 }",
        "if ($answer.exitCode -ne 0) { [Console]::Error.WriteLine('ERROR: the stand-in was told to fail') }",
        "$answer.text",
        "exit $answer.exitCode"
    ];

    /// <summary>Gives a question its answer, in place of an earlier one.</summary>
    public void Give(string question, string text, int exitCode = 0) => _answers[question] = new Answer(text, exitCode);

    /// <summary>The text a question gets, for a test that spoils it.</summary>
    public string AnswerTo(string question) => _answers[question].Text;

    /// <summary>The answers as the script reads them.</summary>
    public string WriteAnswers() => JsonSerializer.Serialize(_answers, JsonSerializerOptions.Web);

    /// <summary>What one question gets: the text on stdout, and what the command ends with.</summary>
    private sealed record Answer(string Text, int ExitCode);
}
