using LouisAgent.Abstractions.Messages;
using LouisAgent.AuditCheck.Messages;
using LouisAgent.AuditCheck.Messages.Holes.Chain;
using LouisAgent.Core.Audit.Verification;

namespace LouisAgent.AuditCheck;

/// <summary>
/// The tool's one command: check the audit folder it is given and say the verdict. A command object, so a test runs
/// it with a writer of its own instead of the console.
/// </summary>
public static class AuditCheckCommand
{
    /// <summary>The chain holds.</summary>
    public const int Intact = 0;

    /// <summary>The chain breaks.</summary>
    public const int Broken = 1;

    /// <summary>The folder can't be read as a record, or no folder was given.</summary>
    public const int CannotCheck = 2;

    /// <summary>
    /// Checks the one folder in <paramref name="args"/> with core's verifier, prints the verdict to
    /// <paramref name="output"/> and gives the exit code: 0 when the chain holds, 1 when it breaks, 2 when it can't
    /// be checked.
    /// </summary>
    public static int Run(string[] args, TextWriter output)
    {
        if (args.Length != 1)
        {
            output.WriteLine(MessageText.Format(AuditCheckText.Usage));
            return CannotCheck;
        }

        AuditVerdict verdict;
        try
        {
            verdict = AuditVerifier.Verify(args[0]);
        }
        catch (Exception ex) when (ex is InvalidOperationException or IOException or UnauthorizedAccessException)
        {
            output.WriteLine(MessageText.Format(AuditCheckText.CannotCheck, new ReasonHoles(ex.Message)));
            return CannotCheck;
        }

        foreach (string line in AuditReport.Of(verdict)) output.WriteLine(line);
        return verdict.IsIntact ? Intact : Broken;
    }
}
