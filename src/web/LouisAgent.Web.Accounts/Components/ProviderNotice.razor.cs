using LouisAgent.Accounts.Contracts;
using LouisAgent.Web.Accounts.Client;
using LouisAgent.Web.Accounts.Text;
using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Accounts.Components;

/// <summary>
/// Says why a provider's sign-in stopped, from the words the sign-in page's address carries. A provider the API
/// doesn't list is spoken of without a name.
/// </summary>
public partial class ProviderNotice
{
    private string? _message;

    [Inject] private AccountApi Api { get; set; } = null!;
    [Inject] private AccountText Text { get; set; } = null!;

    /// <summary>Why the sign-in stopped, as the address says it (<see cref="LoginQuery"/>).</summary>
    [Parameter]
    public string? Failed { get; set; }

    /// <summary>The provider's wire name, as the address says it.</summary>
    [Parameter]
    public string? Provider { get; set; }

    /// <summary>Picks the words for this stop; an address with none of them says nothing.</summary>
    protected override async Task OnParametersSetAsync() => _message = Failed switch
    {
        LoginQuery.FailedExternal => Text.ExternalFailed,
        LoginQuery.FailedSignInFirst => Fill(await FindLabelAsync(), Text.SignInFirst, Text.SignInFirstUnnamed),
        LoginQuery.FailedUnproved => Fill(await FindLabelAsync(), Text.EmailUnproved, Text.EmailUnprovedUnnamed),
        _ => null
    };

    /// <summary>The words with the provider's label in them, or the words that need no name.</summary>
    private static string Fill(string? label, string named, string unnamed) =>
        label is null ? unnamed : string.Format(named, label);

    /// <summary>The API's label for the address's provider; none when it doesn't list one.</summary>
    private async Task<string?> FindLabelAsync()
    {
        try
        {
            var reply = await Api.ProvidersAsync();
            return reply.Providers.FirstOrDefault(provider => provider.Name == Provider)?.Label;
        }
        catch (Exception ex) when (ex is AccountApiException or HttpRequestException)
        {
            return null;
        }
    }
}
