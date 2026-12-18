using System.Net.Http.Json;
using System.Text;
using System.Text.Json.Nodes;

namespace SceneQuill.App.Templates;

internal sealed record LiveEndpoint(Guid Id, string Url, string Model, string? Key)
{
    public Uri Address => new(LlmClient.ChatUrl(Url));
    public bool Local => Address.Host is "localhost" or "127.0.0.1" or "[::1]";
}

internal sealed record LiveAnswer(string Text, int Tokens, bool Estimated, decimal? Cost);

public static partial class LlmClient
{
    private static readonly HttpClient LiveHttp = new(new HttpClientHandler { AllowAutoRedirect = false });

    internal static async Task<LiveAnswer> StreamLiveAsync(LiveEndpoint endpoint, string instructions, string context,
        Action<string> show, CancellationToken token)
    {
        using var request = Request(HttpMethod.Post, endpoint.Address.AbsoluteUri, endpoint.Key);
        request.Content = JsonContent.Create(new
        {
            model = endpoint.Model, stream = true, max_tokens = 512,
            stream_options = new { include_usage = true },
            messages = new[] { new { role = "system", content = instructions }, new { role = "user", content = context } }
        });
        using var response = await LiveHttp.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, token);
        response.EnsureSuccessStatusCode();
        using var reader = new StreamReader(await response.Content.ReadAsStreamAsync(token));
        var text = new StringBuilder();
        int? tokens = null;
        decimal? cost = null;
        var streaming = response.Content.Headers.ContentType?.MediaType == "text/event-stream";
        while (true)
        {
            var line = streaming ? await reader.ReadLineAsync(token) : await reader.ReadToEndAsync(token);
            if (line is null) break;
            if (streaming && !line.StartsWith("data:", StringComparison.Ordinal)) continue;
            var data = streaming ? line[5..].Trim() : line;
            if (data == "[DONE]") break;
            var chunk = JsonNode.Parse(data);
            if (chunk?["error"] != null) throw new LlmException("The provider returned an error during the response.");
            tokens = chunk?["usage"]?["total_tokens"]?.GetValue<int>() ?? tokens;
            cost = chunk?["usage"]?["cost"]?.GetValue<decimal>() ?? cost;
            if (chunk?["choices"] is JsonArray { Count: > 0 } choices &&
                choices[0]?[streaming ? "delta" : "message"]?["content"]?.GetValue<string>() is { Length: > 0 } part)
            {
                text.Append(part);
                var current = StripThinking(text.ToString()).Split("<think>", StringSplitOptions.None)[0];
                var visible = current.Split("|||", StringSplitOptions.None)[0].Trim();
                if (visible.Length > 0 && !"SKIP".StartsWith(visible, StringComparison.Ordinal) && !visible.StartsWith("SKIP"))
                    show(visible);
            }
            if (!streaming) break;
        }
        var answer = StripThinking(text.ToString()).Trim();
        if (answer.Length == 0) throw new LlmException("The model returned no text.");
        return new(answer, tokens ?? (instructions.Length + context.Length + text.Length + 2) / 3, tokens is null, cost);
    }
}
