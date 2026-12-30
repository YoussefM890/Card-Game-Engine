using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using Card_Game_Engine.Controllers;
using Card_Game_Engine.Services.Library;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Card_Game_Engine.Tests.Library;

/// <summary>
/// The app itself, started by its own Program on a free port of this computer, with a folder of a test's own. So what stands
/// before what (the gate, the pages, the addresses) is tested as it really is.
/// </summary>
public sealed class RunningApp : IDisposable
{
    private static readonly SemaphoreSlim OneAtATime = new(1, 1);

    private readonly IHost _host;
    private readonly Thread _thread;
    public HttpClient Web { get; }

    private RunningApp(IHost host, Thread thread)
    {
        (_host, _thread) = (host, thread);
        var address = host.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single();
        Web = new HttpClient(new SocketsHttpHandler { UseCookies = false, AllowAutoRedirect = false, Expect100ContinueTimeout = TimeSpan.FromSeconds(20) }) { BaseAddress = new Uri(address) };
    }

    public T Get<T>() where T : notnull => _host.Services.GetRequiredService<T>();
    public LibraryStore Library => Get<LibraryStore>();
    public IReadOnlyList<RouteEndpoint> Addresses => Get<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>().ToList();

    public static RunningApp Start(LibraryBench bench, string? password, string environment = "Production")
    {
        OneAtATime.Wait();
        try
        {
            IHost? built = null;
            var ready = new ManualResetEventSlim();
            using var listening = DiagnosticListener.AllListeners.Subscribe(new Each<DiagnosticListener>(source =>
            {
                if (source.Name == "Microsoft.Extensions.Hosting")
                    source.Subscribe(new Each<KeyValuePair<string, object?>>(e =>
                    {
                        if (e.Key != "HostBuilt" || built != null) return;
                        built = (IHost)e.Value!;
                        built.Services.GetRequiredService<IHostApplicationLifetime>().ApplicationStarted.Register(ready.Set);
                    }));
            }));
            var given = new List<string>
            {
                "--environment", environment, "--contentRoot", bench.Root, "--applicationName", "Card_Game_Engine", "--urls", "http://127.0.0.1:0",
                "--Library:Folder", bench.Folder, "--Logging:LogLevel:Default", "Error",
            };
            if (password != null) given.AddRange(new[] { "--" + OwnerAccess.Variable, password });
            Exception? failed = null;
            var thread = new Thread(() =>
            {
                try
                {
                    typeof(OwnerController).Assembly.EntryPoint!.Invoke(null, new object[] { given.ToArray() });
                }
                catch (Exception e)
                {
                    failed = e;
                    ready.Set();
                }
            }) { IsBackground = true };
            thread.Start();
            Assert.True(ready.Wait(TimeSpan.FromSeconds(60)), "The app did not start.");
            Assert.True(failed == null, $"The app did not start: {failed}");
            return new RunningApp(built!, thread);
        }
        finally
        {
            OneAtATime.Release();
        }
    }

    /// <summary>A call as our own page makes it: with the header, and with the owner's cookie when there is one.</summary>
    public async Task<HttpResponseMessage> Call(string method, string path, HttpContent? body = null, string? cookie = null, bool header = true,
        params (string Name, string Value)[] more)
    {
        using var call = new HttpRequestMessage(new HttpMethod(method), path) { Content = body };
        if (header) call.Headers.Add(OwnerGate.Header, "1");
        if (cookie != null) call.Headers.Add("Cookie", cookie);
        foreach (var (name, value) in more) call.Headers.TryAddWithoutValidation(name, value);
        return await Web.SendAsync(call);
    }

    public async Task<HttpStatusCode> Status(string method, string path, HttpContent? body = null, string? cookie = null, bool header = true,
        params (string Name, string Value)[] more)
    {
        using var answer = await Call(method, path, body, cookie, header, more);
        return answer.StatusCode;
    }

    /// <summary>Signs in and gives the cookie as the browser would send it back.</summary>
    public async Task<string> SignIn(string password)
    {
        using var answer = await Call("POST", "/api/owner/sign-in", JsonContent.Create(new { password, stay = true }));
        Assert.Equal(HttpStatusCode.NoContent, answer.StatusCode);
        return answer.Headers.GetValues("Set-Cookie").Single().Split(';')[0];
    }

    public void Dispose()
    {
        Web.Dispose();
        _host.Services.GetRequiredService<IHostApplicationLifetime>().StopApplication();
        Assert.True(_thread.Join(TimeSpan.FromSeconds(30)), "The app did not stop.");
    }

    private sealed class Each<T>(Action<T> tell) : IObserver<T>
    {
        public void OnNext(T value) => tell(value);
        public void OnCompleted() { }
        public void OnError(Exception error) { }
    }
}
