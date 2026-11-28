using LouisAgent.Web.Usage;

namespace LouisAgent.Web.Components;

/// <summary>The currency picker: choosing one converts every cost from then on.</summary>
public partial class CurrencySwitcher : IDisposable
{
    /// <summary>Listens for changes, then loads the rates.</summary>
    protected override async Task OnInitializedAsync()
    {
        Currency.Changed += Redraw;
        await Currency.LoadAsync();
    }

    /// <summary>Whatever changed the currency, draw it again.</summary>
    private void Redraw() => InvokeAsync(StateHasChanged);

    /// <summary>The codes a cost can be shown in, in the order the rates gave them.</summary>
    private List<string> Codes => [.. Currency.Choices.Select(choice => choice.Code)];

    /// <summary>A code, with its symbol where the symbol isn't the code itself.</summary>
    private string WordsOf(string code) =>
        Currency.Choices.FirstOrDefault(choice => choice.Code == code) is { Symbol: var symbol } && symbol != code
            ? $"{code} ({symbol})"
            : code;

    /// <summary>What the costs mean in this currency: converted at a rate on a day, or as charged.</summary>
    private string TitleOf(CurrencyChoice current) => current.Converts
        ? string.Format(Text.ConvertedAt, current.Base, current.Rate, current.Code, current.AsOf)
        : Text.AsCharged;

    /// <summary>Applies the chosen currency.</summary>
    private Task ChangeAsync(string chosen) => Currency.ChooseAsync(chosen);

    /// <summary>Stops listening when the picker goes.</summary>
    public void Dispose() => Currency.Changed -= Redraw;
}
