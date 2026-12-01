using System.ComponentModel;
using LouisAgent.Composition.Messages;
using LouisAgent.Core.Hosting.Builder.Messages.Holes;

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
        The {Kind} '{Name}' was asked for by an abstract type, so nothing can be built from it.
        Ask for a concrete type, or add an instance.
        """)]
    [Holes(typeof(AbstractTypeAskedForHoles))]
    AbstractTypeAskedFor
}
