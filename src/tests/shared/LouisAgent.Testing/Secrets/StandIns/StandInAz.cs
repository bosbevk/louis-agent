using System.Text.Json;

namespace LouisAgent.Testing.Secrets.StandIns;

/// <summary>
/// A stand-in for Azure's command line: it answers each question it was given an answer for, word for word, and
/// refuses any other. It keeps every question and command it was given, so a test sees what a script did.
/// </summary>
public sealed class StandInAz
{
    /// <summary>The file beside the script that holds the answers.</summary>
    public const string AnswersFile = "az-answers.json";

    /// <summary>The file beside the script that every question is written down in, one line each.</summary>
    public const string AskedFile = "az-asked.txt";

    /// <summary>
    /// The answers so far, each by its question (az's arguments with a space between them), in the order they are
    /// given. The last one is given again to whoever keeps asking.
    /// </summary>
    private readonly Dictionary<string, List<Answer>> _answers = [];

    /// <summary>The PowerShell the stand-in runs.</summary>
    public static IReadOnlyList<string> Script { get; } =
    [
        // It runs inside the script that asks, so it would take over a -WhatIf there and write nothing down.
        "$WhatIfPreference = $false; $ConfirmPreference = 'None'",
        "$asked = \"$args\"",
        $"$askedFile = Join-Path $PSScriptRoot '{AskedFile}'",
        "$earlier = @(Get-Content -LiteralPath $askedFile -ErrorAction Ignore | Where-Object { $_ -ceq $asked }).Count",
        "$asked | Add-Content -LiteralPath $askedFile",
        $"$all = Get-Content -Raw -LiteralPath (Join-Path $PSScriptRoot '{AnswersFile}')",
        "$answers = ($all | ConvertFrom-Json -AsHashtable)[$asked]",
        "if ($null -eq $answers) { [Console]::Error.WriteLine(\"ERROR: no answer for: $asked\"); exit 2 }",
        "$answer = $answers[[Math]::Min($earlier, $answers.Count - 1)]",
        "if ($answer.exitCode -ne 0) { [Console]::Error.WriteLine('ERROR: the stand-in was told to fail') }",
        "if ($answer.text) { $answer.text }",
        "exit $answer.exitCode"
    ];

    /// <summary>Gives a question its answer, in place of any earlier ones.</summary>
    public void Give(string question, string text, int exitCode = 0) =>
        _answers[question] = [new Answer(text, exitCode)];

    /// <summary>Gives a question the answer it gets the next time it is asked, after those it has.</summary>
    public void GiveNext(string question, string text, int exitCode = 0)
    {
        if (!_answers.TryGetValue(question, out var answers)) _answers[question] = answers = [];
        answers.Add(new Answer(text, exitCode));
    }

    /// <summary>The text a question gets in the end, for a test that spoils it.</summary>
    public string AnswerTo(string question) => _answers[question][^1].Text;

    /// <summary>The answers as the script reads them.</summary>
    public string WriteAnswers() => JsonSerializer.Serialize(_answers, JsonSerializerOptions.Web);

    /// <summary>What one question gets: the text on stdout, and what the command ends with.</summary>
    private sealed record Answer(string Text, int ExitCode);
}
