using Microsoft.Extensions.Options;

namespace LouisAgent.Acp.Rider;

/// <summary>
/// Checks Rider's settings as the host starts, the code written by the options source generator from the attributes
/// on <see cref="RiderOptions"/>: an endpoint that isn't a web address stops the start, naming it.
/// </summary>
/// <remarks>Partial because the generator writes its body, as <c>[GeneratedRegex]</c> writes a regex's.</remarks>
/// <seealso href="https://learn.microsoft.com/dotnet/core/extensions/options-validation-generator">Options validation source generator</seealso>
[OptionsValidator]
internal sealed partial class RiderOptionsValidator : IValidateOptions<RiderOptions>;
