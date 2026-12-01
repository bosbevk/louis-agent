using LouisAgent.Core.Config.Limits;
using Microsoft.Extensions.Options;

namespace LouisAgent.Core.Config.Settings.Limits;

/// <summary>
/// Checks each limit against its range, every part's, the code written by the options source generator from the
/// ranges on <see cref="EngineLimits"/> and its parts.
/// </summary>
/// <remarks>Partial because the generator writes its body, as <c>[GeneratedRegex]</c> writes a regex's.</remarks>
/// <seealso href="https://learn.microsoft.com/dotnet/core/extensions/options-validation-generator">Options validation source generator</seealso>
[OptionsValidator]
internal sealed partial class EngineLimitsValidator : IValidateOptions<EngineLimits>;
