using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.SignalR;

namespace Card_Game_Engine.Services;

/// <summary>
/// Who a hub connection belongs to. Each browser tab keeps a secret id (sessionStorage) and sends it as
/// <c>?pid=</c> when connecting; the person's user id is a hash of it. So a dropped connection, an automatic
/// reconnect or a page reload is the same person, and the room gives them back their seat and host role.
/// Other people in the room only ever see the hash, which can't be turned back into the secret, so nobody can
/// connect as someone else. A connection without a valid secret is identified by its connection id (as before).
/// </summary>
public partial class PlayerIdentity : IUserIdProvider
{
    public string? GetUserId(HubConnectionContext connection)
    {
        var secret = connection.GetHttpContext()?.Request.Query["pid"].ToString();
        return FromSecret(secret) ?? connection.ConnectionId;
    }

    /// <summary>The public user id for a secret, or null when the secret isn't a well-formed one.</summary>
    public static string? FromSecret(string? secret)
    {
        if (string.IsNullOrEmpty(secret) || !SecretShape().IsMatch(secret)) return null;
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes("cge-player:" + secret));
        return "u-" + Convert.ToHexString(hash, 0, 12).ToLowerInvariant();
    }

    [GeneratedRegex("^[A-Za-z0-9-]{16,64}$")]
    private static partial Regex SecretShape();
}
