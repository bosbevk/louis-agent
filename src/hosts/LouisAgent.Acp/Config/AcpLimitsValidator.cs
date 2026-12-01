using Microsoft.Extensions.Options;

namespace LouisAgent.Acp.Config;

/// <summary>
/// Checks each of the ACP server's limits against its range, the code written by the options source generator from
/// the ranges on <see cref="AcpLimits"/>.
/// </summary>
/// <remarks>Partial because the generator writes its body, as <c>[GeneratedRegex]</c> writes a regex's.</remarks>
/// <seealso href="https://learn.microsoft.com/dotnet/core/extensions/options-validation-generator">Options validation source generator</seealso>
[OptionsValidator]
internal sealed partial class AcpLimitsValidator : IValidateOptions<AcpLimits>;
