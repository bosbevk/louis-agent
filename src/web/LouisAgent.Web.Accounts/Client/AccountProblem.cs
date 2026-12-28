using System.Text.Json;
using LouisAgent.Accounts.Contracts.Refusals;
using LouisAgent.Choices;

namespace LouisAgent.Web.Accounts.Client;

/// <summary>
/// What an account route said went wrong, read from its problem-details body (RFC 7807, the shape Identity's routes
/// answer): a code in <c>detail</c> for a refused sign-in (<c>Failed</c>, <c>LockedOut</c>, <c>NotAllowed</c>,
/// <c>RequiresTwoFactor</c>), or the messages under <c>errors</c> for a body that didn't pass.
/// </summary>
public sealed record AccountProblem(string? Detail, IReadOnlyList<string> Errors)
{
    /// <summary>Nothing readable: an empty body, or not JSON.</summary>
    public static readonly AccountProblem None = new(null, []);

    /// <summary>The names the messages came under; Identity's own rules have theirs there too.</summary>
    private IReadOnlyList<string> Names { get; init; } = [];

    /// <summary>
    /// Whether the route refused for this reason. A failure of the host's own names none, so it is never taken for a
    /// refusal.
    /// </summary>
    public bool Is(AccountRefusal refusal) => Detail == refusal.Wire() || Names.Contains(refusal.Wire());

    /// <summary>Reads the body; anything that isn't a problem document reads as <see cref="None"/>.</summary>
    public static AccountProblem Read(string? body)
    {
        if (string.IsNullOrWhiteSpace(body)) return None;
        try
        {
            using var json = JsonDocument.Parse(body);
            if (json.RootElement.ValueKind != JsonValueKind.Object) return None;
            var problem = new AccountProblem(DetailOf(json.RootElement), []);
            var errors = ErrorsOf(json.RootElement);
            return errors.Count == 0
                ? problem
                : problem with { Errors = MessagesOf(errors), Names = [.. errors.Select(error => error.Name)] };
        }
        catch (JsonException)
        {
            return None;
        }
    }

    /// <summary>The <c>detail</c>, when it's text.</summary>
    private static string? DetailOf(JsonElement root) =>
        root.TryGetProperty("detail", out var detail) && detail.ValueKind == JsonValueKind.String
            ? detail.GetString()
            : null;

    /// <summary>What is under <c>errors</c>, in order; Identity keys its messages by its own error codes.</summary>
    private static IReadOnlyList<JsonProperty> ErrorsOf(JsonElement root) =>
        root.TryGetProperty("errors", out var errors) && errors.ValueKind == JsonValueKind.Object
            ? [.. errors.EnumerateObject()]
            : [];

    /// <summary>Every message of these, in order.</summary>
    private static IReadOnlyList<string> MessagesOf(IReadOnlyList<JsonProperty> errors) =>
    [
        .. errors.Where(error => error.Value.ValueKind == JsonValueKind.Array)
            .SelectMany(error => error.Value.EnumerateArray().Select(message => message.GetString()).OfType<string>())
    ];
}
