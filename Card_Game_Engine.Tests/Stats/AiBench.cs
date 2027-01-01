using System.Net;
using System.Text;
using System.Text.Json.Nodes;
using Card_Game_Engine.Controllers;
using Card_Game_Engine.Services;
using Card_Game_Engine.Services.Providers;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;

namespace Card_Game_Engine.Tests.Stats;

/// <summary>Asks the AIs as the page does. No AI is asked: what they stream is made up (<see cref="MadeWeb"/>).</summary>
public sealed class AiBench(StatsBench bench)
{
    public const string Key = "sk-ant-api03-Made_up-0123456789abcdef";

    public MadeWeb Web { get; } = new();

    /// <summary>In place of the internet: answers with what the test wrote.</summary>
    public sealed class MadeWeb : HttpMessageHandler, IHttpClientFactory
    {
        public string Answer = "";
        public HttpStatusCode Status = HttpStatusCode.OK;
        public int Asked;
        public Action? WhileItAnswers;
        /// <summary>The connection breaks after the answer, instead of ending.</summary>
        public bool Breaks;
        public HttpClient CreateClient(string name) => new(this, false);

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken stop)
        {
            Asked++;
            WhileItAnswers?.Invoke();
            HttpContent content = Breaks ? new StreamContent(new Breaking(Encoding.UTF8.GetBytes(Answer))) : new StringContent(Answer, Encoding.UTF8, "text/event-stream");
            return Task.FromResult(new HttpResponseMessage(Status) { Content = content });
        }

        private sealed class Breaking(byte[] all) : MemoryStream(all)
        {
            public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken stop = default) =>
                await base.ReadAsync(buffer, stop) is > 0 and var read ? read : throw new IOException("The response ended prematurely.");
        }
    }

    private sealed class Env : IWebHostEnvironment
    {
        private static string Root([System.Runtime.CompilerServices.CallerFilePath] string here = "") => Path.Combine(Path.GetDirectoryName(here)!, "..", "..", "Card_Game_Engine");
        public string ContentRootPath { get; set; } = Path.GetFullPath(Root());
        public string WebRootPath { get; set; } = "";
        public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
        public string ApplicationName { get; set; } = "Card_Game_Engine";
        public string EnvironmentName { get; set; } = "Development";
    }

    public static string Event(string json) => $"event: {JsonNode.Parse(json)!["type"]}\ndata: {json}\n\n";

    /// <summary>A stream as the Claude docs show it (build-with-claude/streaming), as far as its last word.</summary>
    public static string ClaudeBegins(string text) =>
        Event("""{"type":"message_start","message":{"id":"msg_1","type":"message","role":"assistant","content":[],"model":"claude-sonnet-5-5","stop_reason":null,"usage":{"input_tokens":25,"cache_creation_input_tokens":300,"cache_read_input_tokens":41000,"output_tokens":1}}}""")
        + Event("""{"type":"content_block_start","index":0,"content_block":{"type":"text","text":""}}""") + Event("""{"type":"ping"}""")
        + string.Concat(text.Chunk(7).Select(part => Event(new JsonObject { ["type"] = "content_block_delta", ["index"] = 0, ["delta"] = new JsonObject { ["type"] = "text_delta", ["text"] = new string(part) } }.ToJsonString())));

    /// <summary>The whole stream, with this text.</summary>
    public static string Claude(string text, string stop = "end_turn") => ClaudeBegins(text)
        + Event("""{"type":"content_block_stop","index":0}""") + Event("""{"type":"message_delta","delta":{"stop_reason":null},"usage":{"output_tokens":9}}""")
        + Event("""{"type":"message_delta","delta":{"stop_reason":"STOP","stop_sequence":null},"usage":{"output_tokens":15}}""".Replace("STOP", stop)) + Event("""{"type":"message_stop"}""");

    /// <summary>A stream as Gemini sends it (streamGenerateContent?alt=sse). Without <paramref name="stop"/> it doesn't say that it has said all.</summary>
    public static string Gemini(string text, string? stop = "STOP")
    {
        var parts = text.Chunk(9).Select(part => new string(part)).ToList();
        return string.Concat(parts.Select((part, i) =>
        {
            var candidate = new JsonObject { ["content"] = new JsonObject { ["parts"] = new JsonArray(new JsonObject { ["text"] = part }), ["role"] = "model" }, ["index"] = 0 };
            if (i == parts.Count - 1 && stop != null) candidate["finishReason"] = stop;
            return "data: " + new JsonObject { ["candidates"] = new JsonArray(candidate), ["modelVersion"] = "gemini-3.8-flash", ["responseId"] = "r1" }.ToJsonString() + "\r\n\r\n";
        }));
    }

    /// <summary>Asks as the page does, from this address. Returns what the page gets.</summary>
    public async Task<string> Ask(long chat, string? said = "A game with dragons", bool noted = true, string? key = Key, string provider = "claude", string? sent = null, string phase = "generating",
        string address = "10.1.2.3", CancellationToken stop = default, string? ours = null)
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["Ai:AnthropicApiKey"] = ours }).Build();
        var proxy = new AiProxyService(new IAiProvider[] { new ClaudeProvider(Web, config), new GeminiProvider(Web, config) }, new Env());
        var http = new DefaultHttpContext();
        http.Connection.RemoteIpAddress = IPAddress.Parse(address);
        http.Request.Headers.Cookie = "cge-browser=u-0123456789abcdef";
        var page = new MemoryStream();
        http.Response.Body = page;
        var controller = new AiController(proxy, bench.Counts, bench.Switches, bench.Problems, bench.Chats, CallerAddress.Of(config)) { ControllerContext = new ControllerContext { HttpContext = http } };
        await controller.Chat(new Models.Ai.AiChatRequest
        {
            Provider = provider, Phase = phase, ApiKey = key, Messages = new() { new() { Role = "user", Content = sent ?? said ?? "Go on." } }, Chat = new() { Id = chat, Said = said, Noted = noted },
        }, stop);
        return Encoding.UTF8.GetString(page.ToArray());
    }

    /// <summary>What the page was sent, one event after the other ("[DONE]" too).</summary>
    public static List<JsonObject> Events(string page) => page.Split("\n\n", StringSplitOptions.RemoveEmptyEntries).Select(e => e["data: ".Length..])
        .Select(e => e == "[DONE]" ? new JsonObject { ["done"] = true } : JsonNode.Parse(e)!.AsObject()).ToList();

    /// <summary>The text of the answer as the page puts it together.</summary>
    public static string TextOf(string page) => string.Concat(Events(page).Select(e => (string?)e["text"]));

    /// <summary>The number the page was given for the answer (null: none).</summary>
    public static long? NumberOf(string page) => (long?)Events(page).SingleOrDefault(e => e.ContainsKey("answer"))?["answer"];
}
