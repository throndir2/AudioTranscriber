using Avalonia.Threading;
using SceneQuill.App.Templates;
using SceneQuill.Application;

namespace SceneQuill.App.Mcp;

internal static class DesktopTools
{
    public static IReadOnlyList<McpTool> Create(AppController controller, LiveTasks tasks, TemplatesViewModel notes)
    {
        var id = ("id", "string", "Note GUID", true);
        var connection = ("connection_id", "string", "Configured connection GUID, otherwise default", false);
        var consent = ("external_consent", "boolean", "Requires explicit user permission for this external note run, including all configured inputs", false);
        OutputTemplate Find(McpArguments a) => notes.Templates.First(t => t.Id == a.RequireGuid("id"));
        LlmConnection Connection(Guid? key) => (key == null ? notes.DefaultConnection : notes.Connections.FirstOrDefault(c => c.Id == key))
            ?? throw new InvalidOperationException("Select an existing LLM connection.");
        void Check(McpArguments a, Guid? key)
        {
            var c = Connection(key);
            if (!new LiveEndpoint(c.Id, c.BaseUrl, c.Model, null).Local && !a.Bool("external_consent", false))
                throw new InvalidOperationException("Explicit external consent required.");
        }
        McpToolResult Edit(McpArguments a, OutputTemplate t)
        {
            if (t.IsRunning) throw new InvalidOperationException("Wait for the note to finish.");
            var key = a.String("connection_id") == null ? t.ConnectionId : Connection(a.RequireGuid("connection_id")).Id;
            if (t.AutoUpdate) Check(a, key);
            t.Name = a.String("name") ?? t.Name;
            t.Prompt = a.String("instructions") ?? t.Prompt;
            t.ConnectionId = key;
            notes.SaveAgentNote(t);
            return McpToolResult.Json(new { t.Id, t.Name, t.Prompt, t.ConnectionId });
        }
        McpTool[] extra =
        [
            .. LiveTools.Create(tasks),
            McpTool.Create("list_llm_connections", "Configured connections without keys.", _ =>
                McpToolResult.Json(notes.Connections.Select(c => new { c.Id, c.Name, c.Kind, c.Model, c.IsDefault }))),
            McpTool.Create("set_llm_model", "Change the saved connection model for subsequent requests immediately.", a =>
            {
                var c = Connection(a.String("connection_id") == null ? null : a.RequireGuid("connection_id"));
                notes.SetAgentModel(c, a.RequireString("model"));
                return McpToolResult.Json(new { c.Id, c.Model });
            }, connection, ("model", "string", "Model identifier", true)),
            McpTool.Create("list_notes", "List output templates.", _ => McpToolResult.Json(notes.Templates.Select(t =>
                new { t.Id, t.Name, t.ConnectionId, t.AutoUpdate, t.IsRunning, t.Status }))),
            McpTool.Create("get_note", "Read a template and its last output.", a =>
            {
                var t = Find(a);
                return McpToolResult.Json(new { t.Id, t.Name, t.Prompt, t.ConnectionId, t.Output, t.Status });
            }, id),
            McpTool.Create("create_note", "Save a manual output template using the transcript.", a =>
                Edit(a, new OutputTemplate { Name = a.RequireString("name"), Prompt = a.RequireString("instructions"),
                    AutoUpdate = false, UseReferences = false, UseTranscript = true }),
                ("name", "string", "Name", true), ("instructions", "string", "Prompt", true), connection),
            McpTool.Create("update_note", "Edit a saved template in the running app.", a => Edit(a, Find(a)),
                id, ("name", "string", "Name", false), ("instructions", "string", "Prompt", false), connection, consent),
            McpTool.Create("run_note", "Generate a note for the recording or selected session. Check get_note for output.", a =>
            {
                var t = Find(a);
                Check(a, t.ConnectionId);
                if (t.IsRunning) throw new InvalidOperationException("Note already running.");
                _ = notes.RunAgentNoteAsync(t);
                return McpToolResult.Json(new { t.IsRunning, t.Status });
            }, id, consent)
        ];
        return [.. new HeadlessMcpTools(controller).Tools, .. extra.Select(tool => tool with
        {
            Handler = async (args, token) => await await Dispatcher.UIThread.InvokeAsync<Task<McpToolResult>>(
                () => tool.Handler(args, token), DispatcherPriority.Normal, token)
        })];
    }
}
