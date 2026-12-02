using Card_Game_Engine.Controllers;
using Card_Game_Engine.Services;
using Card_Game_Engine.Services.Providers;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddCors(options =>
{
    options.AddPolicy("CorsPolicy",
        builder => builder.WithOrigins("http://localhost:4200")
            .AllowAnyMethod()
            .AllowAnyHeader()
            .AllowCredentials());
});

builder.Services.AddSingleton<RoomsService>();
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

builder.Services.AddControllersWithViews();
// Games travel to the hub as one message (CreateGame); the 32 KB default rejected bigger games and closed the
// connection without a word. 4 MB leaves room for large boards and long rule lists.
builder.Services.AddSignalR(options => options.MaximumReceiveMessageSize = 4 * 1024 * 1024);

var app = builder.Build();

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