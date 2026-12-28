using LouisAgent.Abstractions.Messages;
using LouisAgent.Accounts.Messages;
using LouisAgent.Accounts.Messages.Holes.SignInKeys;
using LouisAgent.Core.Hosting.Audit;

namespace LouisAgent.Accounts.Hosting;

/// <summary>
/// Stops the start while the sign-in keys' folder lies in the agent's workspace, where the agent's file tools work,
/// by the check that keeps the audit record out of it.
/// </summary>
internal static class SignInKeysWorkspaceGuard
{
    /// <summary>
    /// Compares the two through every link on the way, and stops on a folder inside the workspace, on no workspace to
    /// compare with, and on a path that can't be followed.
    /// </summary>
    public static void Check(string folder, string workspaceRoot)
    {
        if (WorkspaceComparison.Of(folder, workspaceRoot, NotFollowed) is not { } compared)
            throw new InvalidOperationException(MessageText.Format(AccountErrorMessage.SignInKeysWithoutWorkspace));
        if (!compared.IsInside) return;

        var inside = new SignInKeysInsideWorkspaceHoles(folder, compared.FolderLeadsTo, workspaceRoot,
            compared.WorkspaceLeadsTo);
        throw new InvalidOperationException(MessageText.Format(AccountErrorMessage.SignInKeysInsideWorkspace, inside));
    }

    /// <summary>What stops the start over a folder the file system can't follow, naming it and the error.</summary>
    private static InvalidOperationException NotFollowed(string folder, Exception error)
    {
        var why = new SignInKeysFolderNotFollowedHoles(folder, error.Message);
        return new InvalidOperationException(
            MessageText.Format(AccountErrorMessage.SignInKeysFolderNotFollowed, why), error);
    }
}
