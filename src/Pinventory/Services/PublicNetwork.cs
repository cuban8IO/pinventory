using System.Net;
using System.Net.Sockets;

namespace Pinventory.Services;

/// <summary>
/// Verbindungen nur ins öffentliche Internet – für Downloads von Adressen, die Nutzer oder Mouser vorgeben
/// (Datenblätter, Produktbilder). Ohne diese Sperre könnte eine eingetragene Datenblatt-Adresse den Server
/// Anfragen an sich selbst oder an Geräte im Heimnetz schicken lassen (Router, NAS, Cloud-Metadaten).
/// </summary>
public static class PublicNetwork
{
    /// <summary>
    /// Handler, der vor jedem Verbindungsaufbau die tatsächliche Ziel-IP prüft – also auch nach Weiterleitungen
    /// und wenn ein Name zwischen Prüfung und Verbindung auf eine andere Adresse zeigt (DNS-Rebinding).
    /// Ohne Proxy: über einen Proxy ließe sich die Ziel-IP nicht prüfen.
    /// </summary>
    public static SocketsHttpHandler CreateHandler() => new()
    {
        UseProxy = false,
        AllowAutoRedirect = true,
        MaxAutomaticRedirections = 5,
        PooledConnectionLifetime = TimeSpan.FromMinutes(5),
        ConnectCallback = ConnectAsync,
    };

    private static async ValueTask<Stream> ConnectAsync(SocketsHttpConnectionContext context, CancellationToken ct)
    {
        var host = context.DnsEndPoint.Host;
        var addresses = IPAddress.TryParse(host, out var literal) ? [literal] : await Dns.GetHostAddressesAsync(host, ct);
        var allowed = addresses.Where(IsPublic).ToArray();
        if (allowed.Length == 0)
            throw new HttpRequestException($"{host} ist keine öffentliche Adresse – Download nicht erlaubt.");

        var socket = new Socket(SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
        try
        {
            await socket.ConnectAsync(allowed, context.DnsEndPoint.Port, ct);
            return new NetworkStream(socket, ownsSocket: true);
        }
        catch
        {
            socket.Dispose();
            throw;
        }
    }

    /// <summary>True für Adressen im öffentlichen Internet; false für lokale, private und reservierte Bereiche.</summary>
    public static bool IsPublic(IPAddress address)
    {
        if (address.IsIPv4MappedToIPv6) address = address.MapToIPv4();

        if (address.AddressFamily == AddressFamily.InterNetwork)
        {
            var b = address.GetAddressBytes();
            return !(b[0] is 0 or 10 or 127 or >= 224                  // "dieses Netz", privat, Loopback, Multicast/reserviert
                     || b[0] == 100 && b[1] is >= 64 and <= 127         // Carrier-Grade-NAT 100.64/10
                     || b[0] == 169 && b[1] == 254                      // Link-local (u.a. Cloud-Metadaten 169.254.169.254)
                     || b[0] == 172 && b[1] is >= 16 and <= 31          // privat 172.16/12
                     || b[0] == 192 && b[1] == 168                      // privat 192.168/16
                     || b[0] == 192 && b[1] == 0 && b[2] is 0 or 2      // IETF-Protokolle, Dokumentation
                     || b[0] == 198 && b[1] is 18 or 19                 // Benchmark-Netz 198.18/15
                     || b[0] == 198 && b[1] == 51 && b[2] == 100        // Dokumentation
                     || b[0] == 203 && b[1] == 0 && b[2] == 113);       // Dokumentation
        }

        if (address.AddressFamily == AddressFamily.InterNetworkV6)
        {
            if (IPAddress.IsLoopback(address) || address.Equals(IPAddress.IPv6None) || address.IsIPv6LinkLocal
                || address.IsIPv6SiteLocal || address.IsIPv6UniqueLocal || address.IsIPv6Multicast)
                return false;
            var b = address.GetAddressBytes();
            // 2001:db8::/32 Dokumentation
            if (b[0] == 0x20 && b[1] == 0x01 && b[2] == 0x0d && b[3] == 0xb8) return false;
            // Eingebettete IPv4-Adressen: NAT64 64:ff9b::/96, 6to4 2002::/16, IPv4-kompatibel ::/96
            if (b[0] == 0x00 && b[1] == 0x64 && b[2] == 0xff && b[3] == 0x9b && b[4..12].All(x => x == 0))
                return IsPublic(new IPAddress(b[12..16]));
            if (b[0] == 0x20 && b[1] == 0x02)
                return IsPublic(new IPAddress(b[2..6]));
            if (b[..12].All(x => x == 0))
                return false;
            return true;
        }

        return false;
    }
}
