using System.Text.Json;
using System.Text.Json.Nodes;

namespace SceneQuill.App.Mcp;

internal static class LiveTools
{
    public static IReadOnlyList<McpTool> Create(LiveTasks tasks)
    {
        var id = ("id", "string", "Live task GUID", true);
        var consent = ("external_consent", "boolean", "Only with explicit user permission to send transcript and files to the selected external server. False revokes.", false);
        var config = ("task", "object", "Partial task settings. Fields and defaults: " +
            JsonSerializer.Serialize(new LiveTask(), LiveTasks.Json) +
            ". Omit id. Use connectionId from list_llm_connections, or null for default. Profile matches session name or live folder. " +
            "Speakers, phrases and pattern combine with AND unless matchAny. Contextual lets AI skip irrelevant events. Files are absolute paths.", true);
        Guid Id(McpArguments args) => args.RequireGuid("id");
        McpToolResult Save(McpArguments args, LiveTask? old)
        {
            var patch = args.Values["task"] as JsonObject ?? throw new ArgumentException("Provide a task object.");
            var source = old ?? new LiveTask();
            var obj = JsonSerializer.SerializeToNode(source, LiveTasks.Json)!.AsObject();
            foreach (var (key, value) in patch)
            {
                if (!obj.ContainsKey(key) || key == "id") throw new ArgumentException($"Unknown or read-only field: {key}");
                obj[key] = value?.DeepClone();
            }
            return Describe(tasks.Save(obj.Deserialize<LiveTask>(LiveTasks.Json)!, args.Values["external_consent"]?.GetValue<bool>()));
        }
        McpToolResult Describe(LiveTask task) => McpToolResult.Json(JsonSerializer.SerializeToNode(task, LiveTasks.Json)!);
        return
        [
            McpTool.Create("list_live_tasks", "List saved live tasks.", _ => McpToolResult.Json(JsonSerializer.SerializeToNode(tasks.Items, LiveTasks.Json)!)),
            McpTool.Create("get_live_task", "Read a task.", a => Describe(tasks.Get(Id(a))), id),
            McpTool.Create("create_live_task", "Create a task with name and instructions. Set enabled=true to monitor now and on future recordings.", a => Save(a, null), config, consent),
            McpTool.Create("update_live_task", "Patch settings without restarting. Changing files, profile or connection clears external consent.", a => Save(a, tasks.Get(Id(a))), id, config, consent),
            McpTool.Create("duplicate_live_task", "Make a disabled copy without external consent.", a =>
            {
                var task = tasks.Get(Id(a));
                return Describe(tasks.Save(task with { Id = Guid.NewGuid(), Name = task.Name + " copy", Enabled = false }));
            }, id),
            McpTool.Create("delete_live_task", "Cancel and remove a task.", a => { tasks.Delete(Id(a)); return McpToolResult.Text("Deleted"); }, id),
            McpTool.Create("enable_live_task", "Enable monitoring.", a => Describe(tasks.Save(tasks.Get(Id(a)) with { Enabled = true })), id),
            McpTool.Create("disable_live_task", "Cancel and pause monitoring.", a => Describe(tasks.Save(tasks.Get(Id(a)) with { Enabled = false })), id),
            McpTool.Create("attach_task_context", "Attach a local reference. Renew external consent separately.", a =>
            {
                var task = tasks.Get(Id(a));
                return Describe(tasks.Save(task with { Files = task.Files.Append(a.RequireString("path")).Distinct().ToArray() }));
            }, id, ("path", "string", "Absolute reference file path", true)),
            McpTool.Create("run_live_task", "Run once or ask a follow-up. Poll status for streaming text.", a =>
                McpToolResult.Json(tasks.Run(Id(a), a.String("question"))), id, ("question", "string", "Follow-up question", false)),
            McpTool.Create("get_live_task_status", "Status, streaming preview, reason, usage and error.", a => McpToolResult.Json(new
                { tasks.Get(Id(a)).Enabled, state = tasks.State(Id(a)), tasks.Error }), id),
            McpTool.Create("get_live_task_results", "Last 50 recommendations, oldest first.", a => McpToolResult.Json(tasks.State(Id(a)).History), id),
            McpTool.Create("get_active_recording", "Current recording and profile.", _ => tasks.Recording is { } r
                ? McpToolResult.Json(new { recording = true, r.Id, r.Name, r.Profile }) : McpToolResult.Json(new { recording = false })),
            McpTool.Create("get_live_transcript", "Recent untrusted transcript segments.", a =>
                McpToolResult.Json(tasks.Recording?.Lines.TakeLast(Math.Clamp(a.Int("limit", 40), 1, 500)).ToArray() ?? []),
                ("limit", "integer", "1 to 500 segments", false))
        ];
    }
}
