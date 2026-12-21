using LouisAgent.Abstractions.Messages;
using LouisAgent.Core.Mcp.Credentials;
using LouisAgent.Core.Mcp.Messages;
using LouisAgent.Core.Mcp.Messages.Holes.Settings.Credentials;

namespace LouisAgent.Core.Mcp.Config.Credentials;

/// <summary>
/// Checks one server's pins: each reads as a pin, and none is set for a plain http address, which shows no certificate.
/// No message holds what a person wrote.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0146-a-server-is-trusted-by-its-pin-and-given-a-products-token.md">ADR 0146: a server is trusted by its pin and given a product's token</seealso>
internal static class ServerPinChecks
{
    /// <summary>Every check that fails for this server's pins, each naming its key.</summary>
    public static List<string> FindFailures(string server, McpServerOptions settings)
    {
        List<string> failures = [];
        string key = McpServersOptions.KeyOf(server, nameof(McpServerOptions.Pins));
        for (int place = 0; place < settings.Pins.Count; place++)
        {
            if (CertificatePin.TryParse(settings.Pins[place], out _))
                continue;

            var unread = new PinNotReadHoles($"{key}:{place}");
            failures.Add(MessageText.Format(McpCredentialsErrorMessage.PinNotRead, unread));
        }

        if (settings.Pins.Count > 0 && ServerAddressChecks.IsPlainHttp(settings.Address))
        {
            var plain = new PinOnPlainHttpHoles(key);
            failures.Add(MessageText.Format(McpCredentialsErrorMessage.PinOnPlainHttp, plain));
        }

        return failures;
    }
}
