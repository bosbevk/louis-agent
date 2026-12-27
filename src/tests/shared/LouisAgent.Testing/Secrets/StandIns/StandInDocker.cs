using System.Text.Json;

namespace LouisAgent.Testing.Secrets.StandIns;

/// <summary>
/// The PowerShell a stand-in docker runs: it answers the questions the stacks' scripts ask docker (the variables a
/// compose file reads, the running containers and their mounts), and for anything else keeps its arguments and the
/// folders it was handed, prints one line and ends with the exit code it was given.
/// </summary>
public static class StandInDocker
{
    /// <summary>The variables the stacks' compose files read, as compose would list them.</summary>
    public static readonly IReadOnlyList<string> ComposeVariables =
    [
        "REPOSITORIES_PATH", "LLM_PROFILE", "API_PORT", "STACK_SECRETS_FOLDER", "SITE_STACK_SECRETS_FOLDER",
        "SITE_PORT", "FRAMEWORK_PORT", "STARTER_STACK_SECRETS_FOLDER", "STARTER_PORT"
    ];

    /// <summary>
    /// The script's lines, with one stopped container that bind mounts this folder when one is given, listed only
    /// when every container is asked for; asking for the containers, or describing them, ends with the exit code given.
    /// </summary>
    public static string[] Script(int exitCode, string? mounted, int listExit = 0, int describeExit = 0)
    {
        StandInMount[] mounts = mounted is null ? [] : [new StandInMount("bind", mounted)];
        var answers = new StandInAnswers { ListExit = listExit, DescribeExit = describeExit };
        return Script(exitCode, mounts, [], answers);
    }

    /// <summary>
    /// The script's lines, with one stopped container that holds these mounts when there are any, and these
    /// volumes for <c>docker volume inspect</c>; each question ends with the exit code its answers give.
    /// </summary>
    public static string[] Script(
        int exitCode, IReadOnlyList<StandInMount> mounts, IReadOnlyList<StandInVolume> volumes, StandInAnswers answers)
    {
        var variables = ComposeVariables.ToDictionary(name => name, name => new ComposeVariable(name));
        string variablesJson = Quoted(JsonSerializer.Serialize(variables));
        var containers = new[] { new Container(mounts) };
        string containersJson = Quoted(JsonSerializer.Serialize(containers));
        string volumesJson = Quoted(JsonSerializer.Serialize(volumes));
        string running = mounts.Count == 0 || answers.ListExit != 0 ? "" : "'c0ffee'; ";
        return
        [
            $"if ($args[0] -eq 'ps' -and $args -ccontains '-aq') {{ {running}exit {answers.ListExit} }}",
            $"if ($args[0] -eq 'ps') {{ exit {answers.ListExit} }}",
            $"if ($args[0] -eq 'volume' -and $args[1] -eq 'inspect') {{ {volumesJson}; exit {answers.VolumeExit} }}",
            $"if ($args[0] -eq 'inspect') {{ {containersJson}; exit {answers.DescribeExit} }}",
            $"if ($args -contains '--variables') {{ {variablesJson}; exit 0 }}",
            "$args | Set-Content -LiteralPath (Join-Path $PSScriptRoot 'docker-args.txt')",
            "$folders = \"$env:STACK_SECRETS_FOLDER|$env:SITE_STACK_SECRETS_FOLDER\"",
            "$folders | Set-Content (Join-Path $PSScriptRoot 'docker-env.txt')",
            "\"$env:STARTER_STACK_SECRETS_FOLDER\" | Set-Content (Join-Path $PSScriptRoot 'docker-starter.txt')",
            "\"$env:REPOSITORIES_PATH\" | Set-Content (Join-Path $PSScriptRoot 'docker-repositories.txt')",
            "'compose says hello'",
            $"exit {exitCode}"
        ];
    }

    /// <summary>A text as a PowerShell literal, which reads every character as it is.</summary>
    private static string Quoted(string text) => $"'{text.Replace("'", "''")}'";

    /// <summary>One variable as <c>docker compose config --variables --format json</c> lists it.</summary>
    private sealed record ComposeVariable(string Name);

    /// <summary>A container as <c>docker inspect</c> describes it, its mounts alone.</summary>
    private sealed record Container(IReadOnlyList<StandInMount> Mounts);
}
