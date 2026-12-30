using System.Collections.Concurrent;
using System.Net;
using System.Security.Cryptography;
using System.Text;

namespace Card_Game_Engine.Services.Library;

/// <summary>What came of trying to sign in.</summary>
/// <param name="Token">The secret for the browser's cookie; null: not signed in.</param>
/// <param name="Wait">How long this address has to wait before it may try again.</param>
public sealed record SignInAnswer(string? Token, TimeSpan? Wait = null, bool Busy = false);

/// <summary>
/// v0.62: who may change the app while it runs: one person, with the password in the variable OWNER_PASSWORD, set by them on
/// the host. It is never written anywhere by the app. Without it (or with a short one) nobody can sign in. While the app is
/// being built (Development) and no password is set, whoever sits at this very computer is the owner, as before.
/// </summary>
public sealed class OwnerAccess
{
    public const string Variable = "OWNER_PASSWORD";
    public const int ShortestPassword = 16;
    public static readonly TimeSpan StaysSignedIn = TimeSpan.FromDays(30);

    /// <summary>So many wrong tries from one address, then it waits.</summary>
    public const int WrongTries = 5;
    public static readonly TimeSpan WaitAfter = TimeSpan.FromMinutes(15);
    /// <summary>All addresses together: a wrong try holds the door for so long, and only so many may stand before it.</summary>
    private const int MostWaiting = 10;
    private const int MostAddresses = 10_000;

    private readonly byte[]? _password;
    private readonly bool _development;
    private readonly TimeSpan _pace;
    private readonly LibraryStore _library;
    private readonly TimeProvider _clock;
    private readonly SemaphoreSlim _door = new(1, 1);
    private readonly Dictionary<string, (int Wrong, DateTimeOffset Until)> _tries = new();
    /// <summary>Who is signed in, and until when. The database only keeps it over a new start, so a full disk doesn't shut the owner out.</summary>
    private readonly ConcurrentDictionary<string, DateTime> _signedIn = new();
    private int _waiting;
    private int _wrong;

    public OwnerAccess(IConfiguration config, IHostEnvironment environment, LibraryStore library, ILogger<OwnerAccess> log)
        : this(config[Variable], environment.IsDevelopment(), library, TimeProvider.System, TimeSpan.FromSeconds(1))
    {
        ServerMark = MarkOf(config["SERVER_MARK"]);
        if (config[Variable] is { Length: > 0 } && _password == null)
            log.LogWarning("{Variable} is too short: it needs {Shortest} characters. Nobody can sign in.", Variable, ShortestPassword);
    }

    public OwnerAccess(string? password, bool development, LibraryStore library, TimeProvider clock, TimeSpan pace)
    {
        _password = password is { Length: >= ShortestPassword } ? Encoding.UTF8.GetBytes(password) : null;
        PasswordTooShort = _password == null && !string.IsNullOrEmpty(password);
        (_development, _library, _clock, _pace) = (development, library, clock, pace);
        if (_password != null) _library.Try(d => { foreach (var (mark, ends) in d.SignIns()) _signedIn[mark] = ends; });
    }

    public bool PasswordTooShort { get; }

    /// <summary>
    /// What tells this server of the app from another one, beside the app's name and in the browser's tab: the variable
    /// SERVER_MARK ("Beta"). Null: this is the usual one.
    /// </summary>
    public string? ServerMark { get; }

    /// <summary>One short word: what is longer is cut, so the title keeps its room on a phone.</summary>
    public static string? MarkOf(string? text)
    {
        var word = new string((text ?? "").Where(c => !char.IsControl(c)).ToArray()).Trim();
        return word.Length == 0 ? null : word.Length > 12 ? word[..12].TrimEnd() : word;
    }

    /// <summary>Whether anybody can sign in here.</summary>
    public bool HasPassword => _password != null;

    /// <summary>Wrong passwords since the server started, for the owner to see.</summary>
    public int Wrong => Volatile.Read(ref _wrong);

    private DateTime Now => _clock.GetUtcNow().UtcDateTime;

    /// <summary>The app is being built (Development) and the call comes from the very computer it runs on.</summary>
    public bool IsLocal(HttpContext call)
    {
        if (!_development || call.Request.Headers.ContainsKey("X-Forwarded-For") || call.Request.Headers.ContainsKey("X-Original-For")) return false;
        // (the name too: another website can point a name of its own at this computer)
        return call.Connection.RemoteIpAddress is { } from && IPAddress.IsLoopback(from) && (call.Request.Host.Host is "localhost" or "127.0.0.1" or "[::1]");
    }

    /// <summary>There no password is needed, unless one is set.</summary>
    public bool IsMaker(HttpContext call) => _password == null && !PasswordTooShort && IsLocal(call);

    public bool IsOwner(HttpContext call) => IsMaker(call) || IsSignedIn(call.Request.Cookies[CookieName(call)]);

    public bool IsSignedIn(string? token) =>
        _password != null && token is { Length: > 20 and < 100 } && _signedIn.TryGetValue(Mark(token), out var ends) && ends > Now;

    /// <summary>The name __Host- makes browsers keep the cookie to this very address, over https only. Without https (a PC) it can't be used.</summary>
    public static string CookieName(HttpContext call) => call.Request.IsHttps ? "__Host-cge-owner" : "cge-owner";

    public async Task<SignInAnswer> SignIn(string? given, string address, CancellationToken stop)
    {
        if (_password == null) return new SignInAnswer(null);
        if (Waits(address) is { } wait) return new SignInAnswer(null, wait);
        if (Interlocked.Increment(ref _waiting) > MostWaiting)
        {
            Interlocked.Decrement(ref _waiting);
            return new SignInAnswer(null, Busy: true);
        }

        try
        {
            await _door.WaitAsync(stop);
            try
            {
                if (Waits(address) is { } meanwhile) return new SignInAnswer(null, meanwhile);
                if (!Same(given))
                {
                    var until = Missed(address);
                    // (not given up when the caller hangs up: hanging up would make guessing faster)
                    await Task.Delay(_pace, CancellationToken.None);
                    return new SignInAnswer(null, until);
                }

                lock (_tries) _tries.Remove(address);
                var token = Convert.ToHexString(RandomNumberGenerator.GetBytes(32)).ToLowerInvariant();
                var (mark, ends) = (Mark(token), Now + StaysSignedIn);
                foreach (var (old, until) in _signedIn) if (until <= Now) _signedIn.TryRemove(old, out _);
                _signedIn[mark] = ends;
                _library.Try(d =>
                {
                    d.ForgetSignIns(Now);
                    d.AddSignIn(mark, ends);
                });
                return new SignInAnswer(token);
            }
            finally
            {
                _door.Release();
            }
        }
        finally
        {
            Interlocked.Decrement(ref _waiting);
        }
    }

    public void SignOut(string? token)
    {
        if (_password == null || token == null) return;
        _signedIn.TryRemove(Mark(token), out _);
        _library.Try(d => d.EndSignIn(Mark(token)));
    }

    public void SignOutEverywhere()
    {
        _signedIn.Clear();
        _library.Try(d => d.EndAllSignIns());
    }

    /// <summary>Both are hashed first, so how long it takes says nothing about the password, not even its length.</summary>
    private bool Same(string? given) =>
        given is { Length: <= 1000 } && CryptographicOperations.FixedTimeEquals(SHA256.HashData(Encoding.UTF8.GetBytes(given)), SHA256.HashData(_password!));

    /// <summary>What the database keeps of a sign-in. The password is part of it: another password ends every sign-in, and nobody can guess it from here.</summary>
    private string Mark(string token) => Convert.ToHexString(HMACSHA256.HashData(_password!, Encoding.UTF8.GetBytes(token))).ToLowerInvariant();

    private TimeSpan? Waits(string address)
    {
        lock (_tries)
            return _tries.TryGetValue(address, out var tries) && tries.Wrong >= WrongTries && tries.Until > _clock.GetUtcNow() ? tries.Until - _clock.GetUtcNow() : null;
    }

    private TimeSpan? Missed(string address)
    {
        Interlocked.Increment(ref _wrong);
        lock (_tries)
        {
            var now = _clock.GetUtcNow();
            if (_tries.Count >= MostAddresses)
                foreach (var old in _tries.Where(t => t.Value.Until <= now).Select(t => t.Key).ToList()) _tries.Remove(old);
            if (_tries.Count >= MostAddresses) _tries.Clear(); // (so many at once: the door's own pace is what holds them)
            var tries = _tries.TryGetValue(address, out var before) && before.Until > now ? before.Wrong + 1 : 1;
            _tries[address] = (tries, now + WaitAfter);
            return tries >= WrongTries ? WaitAfter : null;
        }
    }
}

/// <summary>An address under api/owner that visitors may call (signing in). Everything else there is for the owner.</summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class OpenToVisitorsAttribute : Attribute;

/// <summary>
/// v0.62: the one gate before everything under api/owner. It stands before any of it is read, and what isn't marked as open is
/// closed, so a new address can't be forgotten. A change also has to come from our own page: another website can make a browser
/// send the cookie along, but neither the header nor the right origin.
/// </summary>
public static class OwnerGate
{
    public const string Path = "/api/owner", Header = "X-Owner";

    public static void UseOwnerGate(this WebApplication app) => app.Use(async (call, next) =>
    {
        if (!call.Request.Path.StartsWithSegments(Path))
        {
            await next();
            return;
        }

        call.Response.Headers.CacheControl = "no-store";
        if (!HttpMethods.IsGet(call.Request.Method) && !FromOurPage(call.Request))
        {
            call.Response.StatusCode = StatusCodes.Status403Forbidden;
            return;
        }

        if (call.GetEndpoint()?.Metadata.GetMetadata<OpenToVisitorsAttribute>() == null && !call.RequestServices.GetRequiredService<OwnerAccess>().IsOwner(call))
        {
            call.Response.StatusCode = StatusCodes.Status401Unauthorized;
            return;
        }

        await next();
    });

    private static bool FromOurPage(HttpRequest request)
    {
        if (!request.Headers.ContainsKey(Header)) return false;
        if (request.Headers["Sec-Fetch-Site"].ToString() is { Length: > 0 } site) return site == "same-origin";
        // An older browser says at least where the page is from; no browser at all says neither
        return request.Headers.Origin.ToString() is not { Length: > 0 } origin || Uri.TryCreate(origin, UriKind.Absolute, out var from) && from.Authority == request.Host.Value;
    }
}
