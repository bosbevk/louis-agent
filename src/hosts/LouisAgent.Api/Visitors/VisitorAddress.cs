using System.Net;
using System.Net.Sockets;

namespace LouisAgent.Api.Visitors;

/// <summary>
/// What a visitor counts under for the day's cap: their own IPv4 address, or their whole IPv6 network, since one
/// person is handed all of it and could take a new address for every chat.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0099-the-guide-answers-without-a-sign-in-within-a-cap.md">ADR 0099: the guide answers without a sign-in, within a cap</seealso>
public static class VisitorAddress
{
    /// <summary>The one count every caller with no address shares.</summary>
    private const string Unknown = "unknown";

    /// <summary>How many leading bits of an IPv6 address name the network, the same for everyone in it.</summary>
    private const int NetworkBits = 64;

    /// <summary>The text a visitor at this address counts under.</summary>
    public static string Of(IPAddress? address) =>
        address switch
        {
            null => Unknown,
            { IsIPv4MappedToIPv6: true } => address.MapToIPv4().ToString(),
            { AddressFamily: AddressFamily.InterNetworkV6 } => NetworkOf(address),
            _ => address.ToString()
        };

    /// <summary>The network an IPv6 address is in, as <c>2001:db8:1:2::/64</c>.</summary>
    private static string NetworkOf(IPAddress address)
    {
        // The half that names the machine becomes zeros; made from the bytes alone, it has no scope id either.
        byte[] bytes = address.GetAddressBytes();
        bytes.AsSpan(NetworkBits / 8).Clear();
        return $"{new IPAddress(bytes)}/{NetworkBits}";
    }
}
