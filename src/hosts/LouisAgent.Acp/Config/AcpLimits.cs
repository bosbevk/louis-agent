// The data annotations' Range, the one the options validator reads.

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;
using SettingRange = System.ComponentModel.DataAnnotations.RangeAttribute;

namespace LouisAgent.Acp.Config;

/// <summary>
/// The ACP server's own limits, <c>Acp:Limits</c>: how much of a file the person attaches in Rider the model reads.
/// </summary>
/// <remarks>
/// The options pattern, bound from the host's configuration where the server starts, since an ACP program builds a
/// plain host; a value outside its range stops the start and names its key, as the API's limits do.
/// </remarks>
/// <seealso href="https://learn.microsoft.com/dotnet/core/extensions/options">Options pattern in .NET</seealso>
public sealed class AcpLimits
{
    /// <summary>The section the limits are read from.</summary>
    public const string Section = "Acp:Limits";

    /// <summary>
    /// The most of an attached file the model reads, in characters: 100,000, enough for any normal source file and
    /// small enough that one attachment can't fill the context window; a longer one is cut and says so.
    /// </summary>
    [SettingRange(1, int.MaxValue)]
    public int AttachmentCharacters { get; set; } = 100_000;

    /// <summary>The limits the host's configuration sets, today's where none is set; one out of range throws.</summary>
    public static AcpLimits From(IConfiguration configuration)
    {
        var limits = new AcpLimits();
        configuration.GetSection(Section).Bind(limits);

        var checkedLimits = new AcpLimitsValidator().Validate(Options.DefaultName, limits);
        if (checkedLimits.Failed)
            throw new OptionsValidationException(Section, typeof(AcpLimits), checkedLimits.Failures);
        return limits;
    }
}
