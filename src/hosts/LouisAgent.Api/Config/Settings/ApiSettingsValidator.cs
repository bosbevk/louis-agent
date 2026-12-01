using Microsoft.Extensions.Options;

namespace LouisAgent.Api.Config.Settings;

/// <summary>
/// Checks each of the API's values against its range, the door's cap and how long a chat is kept, the code written by
/// the options source generator from the ranges on <see cref="ApiSettings"/>'s parts.
/// </summary>
/// <remarks>Partial because the generator writes its body, as <c>[GeneratedRegex]</c> writes a regex's.</remarks>
/// <seealso href="https://learn.microsoft.com/dotnet/core/extensions/options-validation-generator">Options validation source generator</seealso>
[OptionsValidator]
internal sealed partial class ApiSettingsValidator : IValidateOptions<ApiSettings>;
