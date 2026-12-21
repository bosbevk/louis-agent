using System.Diagnostics;
using LouisAgent.Abstractions.Tools.Scripts;

namespace LouisAgent.Core.IntegrationTests.Projects;

/// <summary>
/// A stand-in for the gh command line, first on the PATH of the script it runs, which gives the answers the test sets
/// and writes down each request. It ends as the real one does: a refusal fails with its status on the output, and a
/// request with no answer set fails with nothing there, as when GitHub can't be reached.
/// </summary>
internal sealed class StandInGitHub : IDisposable
{
    /// <summary>The first status that is a refusal, on which gh hands back the raw body and fails.</summary>
    private const int FirstRefusal = 400;

    /// <summary>
    /// The command itself. An answer's file is found by the request's method and path; the fields a request sends are
    /// written down behind it.
    /// </summary>
    private const string Command =
        """
        #!/usr/bin/env bash
        method=GET path="" fields=""
        shift
        while [ "$#" -gt 0 ]; do
          case "$1" in
            --include | --paginate) ;;
            --jq) shift ;;
            --method) method="$2"; shift ;;
            -f) fields="$fields $2"; shift ;;
            -*) echo "unknown flag: $1" >&2; exit 1 ;;
            *) path="$1" ;;
          esac
          shift
        done
        echo "$method $path$fields" >> "$STAND_IN/requests"
        request="$method $path"
        answer="$STAND_IN/answers/${request//[^A-Za-z0-9.-]/_}"
        if [ ! -f "$answer" ]; then
          echo "error connecting to api.github.com" >&2
          exit 1
        fi
        cat "$answer"
        read -r _ status _ < "$answer"
        if [ "$status" -ge 400 ]; then
          echo "gh: refused (HTTP $status)" >&2
          exit 1
        fi

        """;

    private readonly string _root;
    private readonly string _bash;

    private StandInGitHub(string root, string bash)
    {
        _root = root;
        _bash = bash;
    }

    /// <summary>A GitHub nobody can reach until it is given an answer. Skips the test where there is no bash.</summary>
    public static StandInGitHub Create()
    {
        string? bash = BashRunner.FindBash(null);
        Outside.Tool(bash is not null, "bash is not installed");

        var gitHub = new StandInGitHub(Directory.CreateTempSubdirectory("stand-in-github-").FullName, bash!);
        Directory.CreateDirectory(gitHub.Answers);
        Directory.CreateDirectory(gitHub.Programs);
        string command = Path.Combine(gitHub.Programs, "gh");
        File.WriteAllText(command, Command);
        if (!OperatingSystem.IsWindows())
            File.SetUnixFileMode(command, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        return gitHub;
    }

    /// <summary>Every request made, in order, as its method, its path and the fields it sent.</summary>
    public string[] Requests => File.Exists(RequestLog) ? File.ReadAllLines(RequestLog) : [];

    /// <summary>
    /// Answers a request, its method and path, with a status and what the script's own filter makes of the body. A
    /// refusal gets GitHub's kind of body in its place, which no filter touches.
    /// </summary>
    public void Answer(string request, int status, string filtered = "")
    {
        string body = status >= FirstRefusal ? $$"""{"message":"refused","status":"{{status}}"}""" : $"{filtered}\n";
        string name = string.Concat(request.Select(letter => IsKept(letter) ? letter : '_'));
        File.WriteAllText(Path.Combine(Answers, name),
            $"HTTP/2.0 {status} Said\nContent-Type: application/json; charset=utf-8\r\n\r\n{body}");
    }

    /// <summary>
    /// Runs a script with bash, under the options its step gives bash, with these variables in its environment.
    /// </summary>
    public ScriptRun Run(string script, IReadOnlyDictionary<string, string> environment, params string[] options)
    {
        var start = new ProcessStartInfo(_bash)
        {
            WorkingDirectory = _root,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true
        };
        foreach (string option in options) start.ArgumentList.Add(option);
        start.ArgumentList.Add(script);

        string? path = Environment.GetEnvironmentVariable("PATH");
        start.Environment["PATH"] = $"{Programs}{Path.PathSeparator}{path}";
        start.Environment["STAND_IN"] = _root;
        foreach (var (name, value) in environment) start.Environment[name] = value;
        return ScriptRun.Of(start);
    }

    /// <summary>Writes a script beside the stand-in, and hands back its path.</summary>
    public string WriteScript(string text)
    {
        string path = Path.Combine(_root, "step.sh");
        File.WriteAllText(path, text);
        return path;
    }

    /// <summary>Removes the command, its answers and what it wrote down.</summary>
    public void Dispose() => Directory.Delete(_root, recursive: true);

    /// <summary>The folder put first on the PATH.</summary>
    private string Programs => Path.Combine(_root, "programs");

    /// <summary>The folder with a file for each answer set.</summary>
    private string Answers => Path.Combine(_root, "answers");

    /// <summary>The file with a line for each request.</summary>
    private string RequestLog => Path.Combine(_root, "requests");

    /// <summary>Whether a letter of a request stays in its answer's file name; the command keeps the same ones.</summary>
    private static bool IsKept(char letter) => char.IsAsciiLetterOrDigit(letter) || letter is '.' or '-';
}
