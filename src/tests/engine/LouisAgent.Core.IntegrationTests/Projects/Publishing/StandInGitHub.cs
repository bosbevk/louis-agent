using System.Diagnostics;
using System.IO.Compression;
using LouisAgent.Abstractions.Tools.Scripts;

namespace LouisAgent.Core.IntegrationTests.Projects.Publishing;

/// <summary>
/// A stand-in for GitHub as a script reaches it, through gh and curl, which gives the answers the test sets and writes
/// down each request. The two commands are first on the script's PATH and end as the real ones do: a refusal, and a
/// request with no answer set, fail.
/// </summary>
internal sealed class StandInGitHub : IDisposable
{
    /// <summary>The first status that is a refusal, on which gh hands back the raw body and fails.</summary>
    private const int FirstRefusal = 400;

    /// <summary>
    /// The gh command line. An answer's file is found by the request's method and path; the fields a request sends are
    /// written down behind it.
    /// </summary>
    private const string Gh =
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

    /// <summary>
    /// The curl command line, as the feed answers a download: refused without the token, which must come in the config
    /// on its input, never among its arguments, where every process on the machine could read it.
    /// </summary>
    private const string Curl =
        """
        #!/usr/bin/env bash
        case "$*" in
          *"$GH_TOKEN"*) echo "curl: the token is among the arguments" >&2; exit 2 ;;
        esac
        url="" output="" config=""
        while [ "$#" -gt 0 ]; do
          case "$1" in
            --silent | --show-error | --fail | --location) ;;
            --config) [ "$2" = - ] && config=$(cat); shift ;;
            --output) output="$2"; shift ;;
            -*) echo "curl: unknown option $1" >&2; exit 2 ;;
            *) url="$1" ;;
          esac
          shift
        done
        echo "GET $url" >> "$STAND_IN/requests"
        if [[ "$config" != 'user = "'*":$GH_TOKEN\"" ]]; then
          echo "curl: (22) The requested URL returned error: 401" >&2
          exit 22
        fi
        request="GET $url"
        answer="$STAND_IN/answers/${request//[^A-Za-z0-9.-]/_}"
        if [ ! -f "$answer" ]; then
          echo "curl: (22) The requested URL returned error: 404" >&2
          exit 22
        fi
        cp "$answer" "$output"

        """;

    /// <summary>
    /// The machine's own unzip, or, where it has none, as Git Bash hasn't, the text of the package as it stands, which
    /// holds the nuspec as it was written since the stand-in's packages are never compressed.
    /// </summary>
    private const string Unzip =
        """
        #!/usr/bin/env bash
        mapfile -t found < <(type -ap unzip)
        if [ "${#found[@]}" -gt 1 ]; then exec "${found[1]}" "$@"; fi
        tr -cd '\n\40-\176' < "$2"

        """;

    /// <summary>What the script's bash runs first: it finds the stand-in commands before any other.</summary>
    private const string CommandsFirst =
        """
        unset BASH_ENV
        PATH="$(cd "$STAND_IN/programs" && pwd):$PATH"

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
        gitHub.WriteProgram("gh", Gh);
        gitHub.WriteProgram("curl", Curl);
        gitHub.WriteProgram("unzip", Unzip);
        File.WriteAllText(gitHub.Startup, CommandsFirst);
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
        File.WriteAllText(NameAnswer(request),
            $"HTTP/2.0 {status} Said\nContent-Type: application/json; charset=utf-8\r\n\r\n{body}");
    }

    /// <summary>Answers a download with a package, a zip as every package is, that holds this nuspec.</summary>
    public void AnswerPackage(string request, string nuspec)
    {
        using var package = ZipFile.Open(NameAnswer(request), ZipArchiveMode.Create);
        using var writer = new StreamWriter(
            package.CreateEntry("LouisAgent.Package.nuspec", CompressionLevel.NoCompression).Open());
        writer.Write(nuspec);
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

        // Bash reads this file before the script. The PATH it is started with isn't enough: Git Bash puts its own
        // folders before that one, the real curl among them.
        start.Environment["BASH_ENV"] = Startup;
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

    /// <summary>Removes the commands, their answers and what they wrote down.</summary>
    public void Dispose() => Directory.Delete(_root, recursive: true);

    /// <summary>Writes one of the commands, which Linux runs only when it is marked as a program.</summary>
    private void WriteProgram(string name, string text)
    {
        string path = Path.Combine(Programs, name);
        File.WriteAllText(path, text);
        if (!OperatingSystem.IsWindows())
            File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
    }

    /// <summary>The file a request's answer is in.</summary>
    private string NameAnswer(string request) =>
        Path.Combine(Answers, string.Concat(request.Select(letter => IsKept(letter) ? letter : '_')));

    /// <summary>A folder a script may write in, as a runner's temporary one.</summary>
    public string Temp => _root;

    /// <summary>The folder with the commands, first on the script's PATH.</summary>
    private string Programs => Path.Combine(_root, "programs");

    /// <summary>The file bash reads before the script.</summary>
    private string Startup => Path.Combine(_root, "startup.sh");

    /// <summary>The folder with a file for each answer set.</summary>
    private string Answers => Path.Combine(_root, "answers");

    /// <summary>The file with a line for each request.</summary>
    private string RequestLog => Path.Combine(_root, "requests");

    /// <summary>Whether a letter of a request stays in its answer's file name, as the commands have it.</summary>
    private static bool IsKept(char letter) => char.IsAsciiLetterOrDigit(letter) || letter is '.' or '-';
}
