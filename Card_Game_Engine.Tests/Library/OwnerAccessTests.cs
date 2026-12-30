using System.Net;
using System.Security.Cryptography;
using Card_Game_Engine.Services;
using Card_Game_Engine.Services.Library;
using Microsoft.AspNetCore.Http;

namespace Card_Game_Engine.Tests.Library;

/// <summary>v0.62: who may change the app: the password, wrong tries, and what counts as "this very computer".</summary>
public class OwnerAccessTests : IDisposable
{
    private sealed class Clock : TimeProvider
    {
        public DateTimeOffset Time = new(2027, 1, 1, 12, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => Time;
    }

    /// <summary>A password nobody has seen: each run makes its own.</summary>
    public static string NewPassword() => Convert.ToHexString(RandomNumberGenerator.GetBytes(12));

    private readonly LibraryBench _bench = new();
    private readonly LibraryStore _library;
    private readonly Clock _clock = new();
    private readonly string _password = NewPassword();

    public OwnerAccessTests() => _library = _bench.Open();

    private OwnerAccess Access(string? password, bool development = false) => new(password, development, _library, _clock, TimeSpan.Zero);

    private static Task<SignInAnswer> Try(OwnerAccess owner, string? password, string from = "1.2.3.4") => owner.SignIn(password, from, default);

    [Fact]
    public async Task After_five_wrong_passwords_an_address_waits_a_quarter_of_an_hour()
    {
        var owner = Access(_password);
        for (var i = 1; i < OwnerAccess.WrongTries; i++) Assert.Equal(new SignInAnswer(null), await Try(owner, $"{_password}{i}"));
        Assert.Equal(OwnerAccess.WaitAfter, (await Try(owner, "wrong")).Wait);
        // Now the right one doesn't help either, or guessing would go on
        _clock.Time += OwnerAccess.WaitAfter - TimeSpan.FromSeconds(1);
        Assert.Equal(TimeSpan.FromSeconds(1), (await Try(owner, _password)).Wait);
        Assert.NotNull((await Try(owner, _password, "5.6.7.8")).Token);
        _clock.Time += TimeSpan.FromSeconds(1);
        Assert.NotNull((await Try(owner, _password)).Token);
        Assert.Equal(OwnerAccess.WrongTries, owner.Wrong);
    }

    [Fact]
    public async Task Many_wrong_tries_at_once_count_one_by_one()
    {
        var owner = Access(_password);
        var answers = await Task.WhenAll(Enumerable.Range(0, 200).Select(i => Task.Run(() => Try(owner, $"wrong {i}"))));
        Assert.All(answers, a => Assert.Null(a.Token));
        Assert.Equal(OwnerAccess.WrongTries, owner.Wrong); // the others found the door shut
        Assert.NotNull((await Try(owner, _password)).Wait);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("fifteen letters")]
    public async Task Without_a_good_password_nobody_signs_in(string? password)
    {
        var owner = Access(password);
        Assert.False(owner.HasPassword);
        Assert.Equal(!string.IsNullOrEmpty(password), owner.PasswordTooShort);
        foreach (var tried in new[] { null, "", password, _password }) Assert.Null((await Try(owner, tried)).Token);
        Assert.False(owner.IsSignedIn(""));
    }

    [Fact]
    public async Task A_sign_in_ends_after_its_time_by_signing_out_and_with_another_password()
    {
        var owner = Access(_password);
        var (one, two) = ((await Try(owner, _password)).Token!, (await Try(owner, _password)).Token!);
        Assert.NotEqual(one, two);
        Assert.True(Access(_password).IsSignedIn(one)); // it lasts over a new start
        Assert.False(Access(NewPassword()).IsSignedIn(one));
        Assert.False(Access(null).IsSignedIn(one));
        owner.SignOut(one);
        Assert.False(owner.IsSignedIn(one));
        Assert.True(owner.IsSignedIn(two));
        _clock.Time += OwnerAccess.StaysSignedIn - TimeSpan.FromSeconds(1);
        Assert.True(owner.IsSignedIn(two));
        _clock.Time += TimeSpan.FromSeconds(1);
        Assert.False(owner.IsSignedIn(two));
        var three = (await Try(owner, _password)).Token!;
        owner.SignOutEverywhere();
        Assert.False(owner.IsSignedIn(three));
    }

    [Fact]
    public async Task Neither_the_password_nor_a_sign_in_is_written_to_the_disk()
    {
        var token = (await Try(Access(_password), _password)).Token!;
        Assert.Equal(LibraryAnswerEnum.Done, _library.Save(null, null, LibraryBench.Draft("One"), true).Kind); // (this makes a copy too)
        _library.Dispose();
        foreach (var file in Directory.GetFiles(_bench.Folder, "*", SearchOption.AllDirectories))
        {
            var text = System.Text.Encoding.Latin1.GetString(File.ReadAllBytes(file));
            Assert.DoesNotContain(_password, text);
            Assert.DoesNotContain(token, text, StringComparison.OrdinalIgnoreCase);
        }
    }

    private static HttpContext Call(string from, string host, params (string, string)[] headers)
    {
        var call = new DefaultHttpContext();
        call.Connection.RemoteIpAddress = IPAddress.Parse(from);
        call.Request.Host = new HostString(host);
        foreach (var (name, value) in headers) call.Request.Headers[name] = value;
        return call;
    }

    [Fact]
    public void Only_the_computer_the_app_is_built_on_needs_no_password()
    {
        var here = Call("127.0.0.1", "localhost:5000");
        Assert.True(Access(null, development: true).IsOwner(here));
        Assert.True(Access(null, development: true).IsOwner(Call("::1", "localhost:5000")));
        Assert.False(Access(null).IsOwner(here)); // hosted
        Assert.False(Access(_password, development: true).IsOwner(here)); // a password is set: it is asked for
        Assert.False(Access("too short", development: true).IsOwner(here));
        // From another computer, through a tunnel, or from a website that gave this computer a name of its own
        Assert.False(Access(null, development: true).IsOwner(Call("192.168.1.20", "192.168.1.5:5000")));
        Assert.False(Access(null, development: true).IsOwner(Call("127.0.0.1", "localhost:5000", ("X-Forwarded-For", "8.8.8.8"))));
        Assert.False(Access(null, development: true).IsOwner(Call("127.0.0.1", "localhost:5000", ("X-Original-For", "127.0.0.1:1"))));
        Assert.False(Access(null, development: true).IsOwner(Call("127.0.0.1", "evil.example:5000")));
    }

    [Fact]
    public void A_caller_can_not_say_another_address_unless_our_host_says_it()
    {
        var call = Call("10.0.0.1", "cge.example", ("X-Real-IP", "9.9.9.9"));
        Assert.Equal("10.0.0.1", new CallerAddress(false).Of(call));
        Assert.Equal("9.9.9.9", new CallerAddress(true).Of(call));
        Assert.Equal("10.0.0.1", new CallerAddress(true).Of(Call("::ffff:10.0.0.1", "cge.example", ("X-Real-IP", "no address"))));
        // One home has many IPv6 addresses
        Assert.Equal(new CallerAddress(false).Of(Call("2001:db8:1:2::1", "x")), new CallerAddress(false).Of(Call("2001:db8:1:2:ffff::9", "x")));
        Assert.NotEqual(new CallerAddress(false).Of(Call("2001:db8:1:2::1", "x")), new CallerAddress(false).Of(Call("2001:db8:1:3::1", "x")));
    }

    public void Dispose()
    {
        _library.Dispose();
        _bench.Dispose();
    }
}
