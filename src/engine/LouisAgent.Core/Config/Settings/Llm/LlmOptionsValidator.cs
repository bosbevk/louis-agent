using Microsoft.Extensions.Options;

namespace LouisAgent.Core.Config.Settings.Llm;

/// <summary>
/// Checks a model profile's settings against their ranges, the code written by the options source generator from the
/// ranges on <see cref="LlmOptions"/>.
/// </summary>
/// <remarks>Partial because the generator writes its body, as <c>[GeneratedRegex]</c> writes a regex's.</remarks>
/// <seealso href="https://learn.microsoft.com/dotnet/core/extensions/options-validation-generator">Options validation source generator</seealso>
[OptionsValidator]
internal sealed partial class LlmOptionsValidator : IValidateOptions<LlmOptions>;
