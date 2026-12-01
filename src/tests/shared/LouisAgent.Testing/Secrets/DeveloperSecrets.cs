namespace LouisAgent.Testing.Secrets;

/// <summary>
/// The secrets store a developer's local runs read: .NET's user secrets, kept outside the repository under one id
/// the coding programs share, so a key set once reaches each of them; the sites and the starter keep stores of their
/// own.
/// </summary>
/// <seealso href="https://learn.microsoft.com/aspnet/core/security/app-secrets">Safe storage of app secrets in development</seealso>
public static class DeveloperSecrets
{
    /// <summary>The id every coding program's project file names.</summary>
    public const string Id = "louis-agent";

    /// <summary>The attribute a project's <c>UserSecretsId</c> puts on its assembly, read by name.</summary>
    private const string IdAttribute = "Microsoft.Extensions.Configuration.UserSecrets.UserSecretsIdAttribute";

    /// <summary>
    /// The user secrets id the program a type lives in carries, which its host reads in Development. Read by the
    /// attribute's name, so this library needs no package of the program's own.
    /// </summary>
    public static string? IdOf(Type programType) =>
        programType.Assembly.GetCustomAttributesData()
            .FirstOrDefault(attribute => attribute.AttributeType.FullName == IdAttribute)
            ?.ConstructorArguments[0].Value as string;
}
