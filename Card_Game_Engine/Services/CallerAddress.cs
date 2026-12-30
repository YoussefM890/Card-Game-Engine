using System.Net;
using System.Net.Sockets;

namespace Card_Game_Engine.Services;

/// <summary>
/// Whose calls are counted together, to hold back who calls too often. Behind Railway its own edge says who calls (X-Real-IP, which
/// it always writes itself); elsewhere that header could say anything. An IPv6 home has a whole /64 of addresses.
/// </summary>
public sealed class CallerAddress(bool behindHost)
{
    public static CallerAddress Of(IConfiguration config) => new(!string.IsNullOrEmpty(config["RAILWAY_ENVIRONMENT_ID"]));

    public string Of(HttpContext call)
    {
        var from = behindHost && IPAddress.TryParse(call.Request.Headers["X-Real-IP"].ToString(), out var real) ? real : call.Connection.RemoteIpAddress;
        if (from == null) return "?";
        if (from.IsIPv4MappedToIPv6) from = from.MapToIPv4();
        return from.AddressFamily == AddressFamily.InterNetworkV6 ? Convert.ToHexString(from.GetAddressBytes()[..8]) : from.ToString();
    }
}
