namespace LouisAgent.Web.Evals.Public.Checks;

/// <summary>What the check found in a run that a stranger shouldn't read.</summary>
public enum PublishProblemKind
{
    /// <summary>
    /// Something shaped like a key: a key or token the framework's programs hold, a secret setting's value, or a
    /// password in a connection string or an address.
    /// </summary>
    Key,

    /// <summary>An e-mail address outside <c>example.com</c>.</summary>
    EmailAddress,

    /// <summary>A path on a person's machine, under <c>C:\Users</c> or <c>/home</c>.</summary>
    MachinePath,

    /// <summary>A person's note on a flip, which is internal words.</summary>
    FlipNote
}
