namespace LouisAgent.Core.Tests.Layout.Reading;

/// <summary>How a file reaches what it depends on, so a rule's failure can say which way in was used.</summary>
public enum DependencyKind
{
    /// <summary>A plain <c>using</c> directive.</summary>
    Using,

    /// <summary>A <c>global using</c>, which reaches every file of the project.</summary>
    GlobalUsing,

    /// <summary>A <c>using X = …;</c>, a name for a namespace or a type.</summary>
    AliasUsing,

    /// <summary>A <c>using static …;</c>, a type's members in scope.</summary>
    StaticUsing,

    /// <summary>A name written out in full in code, with no using.</summary>
    QualifiedName,

    /// <summary>A project file's <c>Using</c> item, which the SDK turns into a global using.</summary>
    ProjectUsing,

    /// <summary>A project file's <c>ProjectReference</c>, by the referenced project's name.</summary>
    ProjectReference,

    /// <summary>A project file's <c>PackageReference</c>, by the package's id.</summary>
    PackageReference,
}
