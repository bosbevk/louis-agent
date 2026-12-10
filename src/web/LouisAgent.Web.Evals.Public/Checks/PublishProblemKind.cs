namespace LouisAgent.Web.Evals.Public.Checks;

/// <summary>What the check found in a run that a stranger shouldn't read.</summary>
public enum PublishProblemKind
{
    /// <summary>Something shaped like a key: an Anthropic or GitHub key, a bearer token, an ApiKey's value.</summary>
    Key,

    /// <summary>An e-mail address outside <c>example.com</c>.</summary>
    EmailAddress,

    /// <summary>A path on a person's machine, under <c>C:\Users</c> or <c>/home</c>.</summary>
    MachinePath,

    /// <summary>A person's note on a flip, which is internal words.</summary>
    FlipNote
}
