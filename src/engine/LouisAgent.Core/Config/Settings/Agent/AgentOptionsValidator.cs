using Microsoft.Extensions.Options;

namespace LouisAgent.Core.Config.Settings.Agent;

/// <summary>
/// Checks each of core's settings against its range, the code written by the options source generator from the
/// ranges on <see cref="AgentOptions"/>.
/// </summary>
/// <remarks>Partial because the generator writes its body, as <c>[GeneratedRegex]</c> writes a regex's.</remarks>
/// <seealso href="https://learn.microsoft.com/dotnet/core/extensions/options-validation-generator">Options validation source generator</seealso>
[OptionsValidator]
internal sealed partial class AgentOptionsValidator : IValidateOptions<AgentOptions>;
