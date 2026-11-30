namespace LouisAgent.Packs.Shell.Messages.Holes;

/// <summary>The package specifier pip won't be given, since it isn't a plain package name and version.</summary>
public sealed record PackageSpecifierInvalidHoles(string Specifier);
