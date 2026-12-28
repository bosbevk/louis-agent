namespace LouisAgent.Accounts.Messages.Holes.SignInKeys;

/// <summary>
/// The sign-in keys' folder and the agent's workspace that holds it, each as it was given and, where a link sends it
/// somewhere else, with where it leads.
/// </summary>
public sealed record SignInKeysInsideWorkspaceHoles(
    string Folder,
    string FolderLeadsTo,
    string Workspace,
    string WorkspaceLeadsTo);
