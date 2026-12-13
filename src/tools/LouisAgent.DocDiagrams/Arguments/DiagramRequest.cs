using LouisAgent.Abstractions.Messages;
using LouisAgent.DocDiagrams.Messages;
using LouisAgent.DocDiagrams.Messages.Holes;

namespace LouisAgent.DocDiagrams.Arguments;

/// <summary>
/// What the tool was asked to draw or check: the folders to look in, the folder printed paths are relative to, and
/// whether to only check.
/// </summary>
public sealed record DiagramRequest(IReadOnlyList<string> Roots, string RelativeTo, bool Check)
{
    private const string CheckOption = "--check", DocsOption = "--docs", OptionStart = "--";

    /// <summary>
    /// Reads the arguments; false means they are refused, and the refusal says why. The repository is looked for
    /// only when no <c>--docs</c> is given.
    /// </summary>
    public static bool TryParse(string[] args, Func<string> findRepoRoot, out DiagramRequest request,
        out string refusal)
    {
        request = new DiagramRequest([], "", args.Contains(CheckOption));
        refusal = "";
        int at = Array.IndexOf(args, DocsOption);
        if (at < 0)
        {
            string repoRoot = findRepoRoot();
            request = request with
            {
                Roots = DiagramSync.Roots(repoRoot),
                RelativeTo = repoRoot
            };
            return true;
        }

        // The folder is the argument right after --docs, and it can't be another option.
        bool hasFolder = at + 1 < args.Length && !args[at + 1].StartsWith(OptionStart, StringComparison.Ordinal);
        if (!hasFolder)
        {
            refusal = MessageText.Format(DocDiagramsUserText.DocsNeedsFolder);
            return false;
        }

        string folder = Path.GetFullPath(args[at + 1]);
        if (!Directory.Exists(folder))
        {
            var missing = new DocsFolderMissingHoles(folder);
            refusal = MessageText.Format(DocDiagramsUserText.DocsFolderMissing, missing);
            return false;
        }

        request = request with
        {
            Roots = [folder],
            RelativeTo = folder
        };
        return true;
    }
}
