using System.IO.Pipes;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using SceneQuill.App.Mcp;
using SceneQuill.App.Templates;
using Xunit;

namespace SceneQuill.App.Tests;

public sealed class LiveTaskTests : IDisposable
{
    private readonly string root = Directory.CreateTempSubdirectory("scenequill-live-").FullName;
    public void Dispose() => Directory.Delete(root, true);

    [Fact]
    public async Task DesktopPipeCreatesAndActivatesDuringRecordingAndStreamsOnlyOnce()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(12));
        var token = timeout.Token;
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var url = $"http://127.0.0.1:{((IPEndPoint)listener.LocalEndpoint).Port}/v1";
        var target = new LiveEndpoint(Guid.NewGuid(), url, "first", null);
        var recording = new LiveRecording(Guid.NewGuid(), "Game", "", []);
        Guid? active = recording.Id;
        using var tasks = new LiveTasks(root, _ => target, () => active);
        Directory.CreateDirectory(Path.Combine(root, "sessions", recording.Id.ToString("N")));
        tasks.Observe(recording, DateTimeOffset.UtcNow);
        var server = DesktopBridge.ListenAsync(root, LiveTools.Create(tasks), e => throw e, token);
        using var input = new AnonymousPipeServerStream(PipeDirection.Out);
        using var output = new AnonymousPipeServerStream(PipeDirection.In);
        using var source = new AnonymousPipeClientStream(PipeDirection.In, input.ClientSafePipeHandle);
        using var sink = new AnonymousPipeClientStream(PipeDirection.Out, output.ClientSafePipeHandle);
        var proxy = Task.Run(() => DesktopBridge.ForwardAsync(root, source, sink, 2000));
        using var reader = new StreamReader(output);
        async Task<JsonNode> Call(string name, object arguments)
        {
            var json = JsonSerializer.Serialize(new { jsonrpc = "2.0", id = 1, method = "tools/call", @params = new { name, arguments } });
            await input.WriteAsync(Encoding.UTF8.GetBytes(json + "\n"), token);
            var result = JsonNode.Parse((await reader.ReadLineAsync(token))!)!["result"]!;
            var text = result["content"]![0]!["text"]!.GetValue<string>();
            Assert.False(result["isError"]?.GetValue<bool>() == true, text);
            return JsonNode.Parse(text)!;
        }
        var file = Path.Combine(root, "sheet.md");
        await File.WriteAllTextAsync(file, "Fictional skill +7", token);
        var created = await Call("create_live_task", new { task = new { name = "Advisor", instructions = "Recommend", profile = "Game",
            speakers = new[] { "GM" }, pattern = "your turn", debounceMs = 0, windowSegments = 2, files = new[] { file } } });
        var id = Guid.Parse(created["id"]!.GetValue<string>());
        await Call("enable_live_task", new { id });
        await Call("update_live_task", new { id, task = new { model = "second" } });
        Assert.Equal(recording.Id, (await Call("get_active_recording", new { }))["Id"]!.GetValue<Guid>());
        recording = recording with { Lines = [new("1", "GM", "excluded", 0), new("2", "Other", "Your turn", 1), new("3", "GM", "Your turn", 2)] };
        var now = DateTimeOffset.UtcNow;
        tasks.Observe(recording, now);
        using var client = await listener.AcceptTcpClientAsync(token);
        var stream = client.GetStream();
        using var request = new StreamReader(stream);
        var body = new StringBuilder();
        while (await request.ReadLineAsync(token) is { Length: > 0 } header) body.AppendLine(header);
        Assert.Contains("POST /v1/chat/completions", body.ToString());
        var payload = await request.ReadLineAsync(token);
        if (body.ToString().Contains("chunked")) payload = await request.ReadLineAsync(token);
        Assert.Contains("second", payload);
        Assert.Contains("Fictional skill", payload);
        Assert.DoesNotContain("excluded", payload);
        await stream.WriteAsync(Encoding.UTF8.GetBytes("HTTP/1.1 200 OK\r\nContent-Type: text/event-stream\r\nConnection: close\r\n\r\n" +
            "data: {\"choices\":[{\"delta\":{\"content\":\"Use skill\"}}]}\n\n"), token);
        while (tasks.State(id).Preview.Length == 0) await Task.Delay(10, token);
        Assert.Equal("Use skill", tasks.State(id).Preview);
        await stream.WriteAsync(Encoding.UTF8.GetBytes("data: {\"choices\":[{\"delta\":{\"content\":\" +7|||Round one\"}}],\"usage\":{\"total_tokens\":42}}\n\ndata: [DONE]\n\n"), token);
        while (tasks.State(id).Running) await Task.Delay(10, token);
        tasks.Observe(recording, now.AddMinutes(2));
        Assert.False(tasks.State(id).Running);
        Assert.Equal(42, tasks.State(id).Tokens);
        Assert.Equal("Round one", tasks.State(id).Summary);
        Assert.Equal("Use skill +7", Assert.Single((await Call("get_live_task_results", new { id })).AsArray())!["Text"]!.GetValue<string>());
        using var reopened = new LiveTasks(root, _ => target, () => active);
        reopened.Load();
        Assert.True(reopened.Get(id).Enabled);
        reopened.Observe(recording, now.AddMinutes(3));
        Assert.Equal("Round one", reopened.State(id).Summary);
        Assert.False(reopened.State(id).Running);
        active = null;
        Assert.Throws<InvalidOperationException>(() => reopened.Run(id));
        await timeout.CancelAsync();
        await server;
        Assert.True(await proxy.WaitAsync(TimeSpan.FromSeconds(2)));
    }

    [Fact]
    public void FiltersDebounceAndConsentApplyBeforeSending()
    {
        var target = new LiveEndpoint(Guid.NewGuid(), "https://example.invalid/v1", "test", null);
        var session = new LiveRecording(Guid.NewGuid(), "Other", "", [new("a", "Lead", "decision", 1)]);
        using var tasks = new LiveTasks(root, _ => target, () => session.Id);
        var task = tasks.Save(new() { Name = "Meeting", Instructions = "Summarize", Speakers = ["Lead"], Phrases = ["decision"],
            Enabled = true, Profile = "Team", DebounceMs = 200, IntervalSeconds = 2 });
        var now = DateTimeOffset.UtcNow;
        tasks.Observe(session, now);
        var state = tasks.State(task.Id);
        Assert.False(state.Pending);
        session = session with { Profile = "Team", Lines = [new("b", "Other", "decision", 2)] };
        tasks.Observe(session, now);
        Assert.False(state.Pending);
        session = session with { Lines = [new("c", "Lead", "Decision", 3)] };
        tasks.Observe(session, now.AddMilliseconds(1999));
        tasks.Observe(session, now.AddSeconds(2));
        Assert.True(state.Pending);
        Assert.Null(state.Error);
        tasks.Observe(session, now.AddSeconds(3));
        Assert.Contains("consent", state.Error);
        Assert.Null(state.LastExecution);
        tasks.Save(task, true);
        Assert.True(tasks.Approved(task));
        target = target with { Url = "https://other.invalid/v1" };
        Assert.Throws<InvalidOperationException>(() => tasks.Run(task.Id));
        tasks.Delete(task.Id);
        Assert.Empty(tasks.Items);
    }
}
