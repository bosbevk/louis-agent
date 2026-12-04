namespace LouisAgent.Testing.Secrets.StandIns;

/// <summary>The exit codes the stand-in docker ends its questions with: listing, describing, a volume's.</summary>
public sealed record StandInAnswers
{
    /// <summary>What listing the containers ends with.</summary>
    public int ListExit { get; init; }

    /// <summary>What describing the containers ends with.</summary>
    public int DescribeExit { get; init; }

    /// <summary>What describing the volumes ends with.</summary>
    public int VolumeExit { get; init; }
}
