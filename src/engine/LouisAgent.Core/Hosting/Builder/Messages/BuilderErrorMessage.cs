using System.ComponentModel;
using LouisAgent.Composition.Messages;
using LouisAgent.Core.Hosting.Builder.Messages.Holes;
using LouisAgent.Core.Hosting.Builder.Messages.Holes.Settings;

namespace LouisAgent.Core.Hosting.Builder.Messages;

/// <summary>Why the builder refuses a host's catalogue at start-up, and what the host does about it.</summary>
public enum BuilderErrorMessage
{
    [Description(
        """
        The catalogue was given whole with AddCatalog and also part by part with {Parts}.
        Give it one way or the other.
        """)]
    [Holes(typeof(CatalogFromTwoSourcesHoles))]
    CatalogFromTwoSources,

    [Description(
        """
        The {Kind} '{Name}' was added twice, each with settings of its own.
        Add it once, with the settings the host owns.
        """)]
    [Holes(typeof(AddedTwiceHoles))]
    AddedTwice,

    [Description(
        """
        The {Kind} '{Name}' takes settings the builder can't read from the host's configuration.
        Give it settings that name their section, or the host adds it as {Add}(new {Name}(…)).
        """)]
    [Holes(typeof(NeedsItsSettingsHoles))]
    NeedsItsSettings,

    [Description("{Key}: {Reason}")]
    [Holes(typeof(PackSettingRefusedHoles))]
    PackSettingRefused,

    [Description(
        """
        The settings type '{Type}' implements IPackOptions<{Declared}>, so the builder can't bind it.
        A pack's settings name themselves: {Type} : IPackOptions<{Type}>.
        """)]
    [Holes(typeof(SettingsNameAnotherTypeHoles))]
    SettingsNameAnotherType,

    [Description(
        """
        The {Kind} '{Name}' was asked for by an abstract type, so nothing can be built from it.
        Ask for a concrete type, or add an instance.
        """)]
    [Holes(typeof(AbstractTypeAskedForHoles))]
    AbstractTypeAskedFor,

    [Description(
        """
        There is no appsettings.json in {Folder}, the folder this program was started in, so it has none of its settings.
        Start it from the program's own folder, as Rider does, and type dotnet run there.
        """)]
    [Holes(typeof(NoAppSettingsHoles))]
    NoAppSettings
}
