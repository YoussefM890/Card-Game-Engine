using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.SignalR;
using Card_Game_Engine.Controllers;
using Card_Game_Engine.Services;
using Card_Game_Engine.Services.Providers;

Card_Game_Engine.Engine.Bots.QuietConsole.Install();
var builder = WebApplication.CreateBuilder(args);

// Hosts (Railway, Render, ...) say which port to listen on in PORT; locally the app keeps port 5000 (appsettings.json).
if (Environment.GetEnvironmentVariable("PORT") is { Length: > 0 } port)
    builder.Configuration["Kestrel:Endpoints:Http:Url"] = $"http://*:{port}";

// Other sites allowed to call the server (the Angular dev server in development; nothing when hosted, where the
// app and the server share one address). Set in appsettings: "Cors": { "Origins": [ ... ] }.
var corsOrigins = builder.Configuration.GetSection("Cors:Origins").Get<string[]>()
                  ?? (builder.Environment.IsDevelopment() ? new[] { "http://localhost:4200" } : Array.Empty<string>());
builder.Services.AddCors(options =>
{
    options.AddPolicy("CorsPolicy",
        policy => policy.WithOrigins(corsOrigins)
            .AllowAnyMethod()
            .AllowAnyHeader()
            .AllowCredentials());
});

// Hosts (Railway, Render, ...) end HTTPS in front of the app and pass the real address and scheme in headers.
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    options.KnownIPNetworks.Clear();
    options.KnownProxies.Clear();
});

builder.Services.AddSingleton<RoomsService>();
builder.Services.AddSingleton<LibraryHealth>();     // whether each Library game still works
builder.Services.AddSingleton<IUserIdProvider, PlayerIdentity>(); // people keep their seat across reconnects
builder.Services.AddHostedService<DroppedPlayersSweep>();         // removes people who dropped and never came back
builder.Services.AddSingleton<GameBroadcaster>();   // sends game state (used by the hub and by bots)
builder.Services.AddSingleton<BotService>();        // plays bot seats

builder.Services.AddHttpClient("AiProxy");         // Named client for AI provider requests
builder.Services.AddScoped<AiProxyService>();       // AI proxy service (scoped per request)
// Every IAiProvider class in the app is a chat provider: register them all, so adding one is just adding a class.
foreach (var providerType in typeof(IAiProvider).Assembly.GetTypes()
             .Where(t => t is { IsClass: true, IsAbstract: false } && typeof(IAiProvider).IsAssignableFrom(t)))
{
    builder.Services.AddScoped(typeof(IAiProvider), providerType);
}

// A game nests its rules (an if in a for in a rule): as deep as the hub and the engine read it, not the 32 levels of a
// controller, which refused a game with nine ifs inside each other.
builder.Services.AddControllersWithViews().AddJsonOptions(options => options.JsonSerializerOptions.MaxDepth = 64);
// Games travel to the hub as one message (CreateGame); the 32 KB default rejected bigger games and closed the
// connection without a word. 4 MB leaves room for large boards and long rule lists.
builder.Services.AddSignalR(options => options.MaximumReceiveMessageSize = 4 * 1024 * 1024);

var app = builder.Build();

app.UseForwardedHeaders();

if (!app.Environment.IsDevelopment())
{
    app.UseHsts();
}

app.UseCors("CorsPolicy");
// app.UseHttpsRedirection();
app.UseDefaultFiles();
app.UseStaticFiles();
app.UseRouting();

app.MapHub<GameEngineController>("/connect"); // Map the GameHub SignalR hub
app.MapGet("/health", () => Results.Ok("ok")); // for the host's health check

app.MapControllerRoute(
    name: "default",
    pattern: "{controller}/{action=Index}/{id?}");

// Unknown api/ addresses are "not found", not the Angular page (an HTML reply there breaks JSON callers).
app.Map("api/{**path}", context =>
{
    context.Response.StatusCode = StatusCodes.Status404NotFound;
    return Task.CompletedTask;
});

app.MapFallbackToFile("index.html");
app.Run();