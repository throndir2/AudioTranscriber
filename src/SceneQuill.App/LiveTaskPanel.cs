using System.Text.Json;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;
using SceneQuill.App.Templates;

namespace SceneQuill.App;

internal sealed class LiveTaskPanel : Grid
{
    private readonly ComboBox picker = new() { HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Stretch };
    private readonly TextBox name = new() { Watermark = "Task name" };
    private readonly TextBox instructions = new() { Watermark = "Instructions", AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, MinHeight = 100 };
    private readonly TextBox profile = new() { Watermark = "Session name or live folder (blank for all)" };
    private readonly ComboBox connection = new() { PlaceholderText = "Default connection" };
    private readonly TextBox model = new() { Watermark = "Model (blank for connection model)" };
    private readonly TextBox files = new() { Watermark = "Reference file paths, one per line", AcceptsReturn = true };
    private readonly TextBox speakers = new() { Watermark = "Speakers, separated by commas" };
    private readonly TextBox phrases = new() { Watermark = "Keywords or phrases, one per line", AcceptsReturn = true };
    private readonly TextBox pattern = new() { Watermark = "Regular expression (optional)" };
    private readonly CheckBox contextual = new() { Content = "Let the model decide when to give advice" };
    private readonly CheckBox automatic = new() { Content = "Monitor new segments when enabled" };
    private readonly CheckBox sound = new() { Content = "Play a sound for new advice", IsVisible = OperatingSystem.IsWindows() };
    private readonly TextBox settings = new() { AcceptsReturn = true, TextWrapping = TextWrapping.Wrap };
    private readonly CheckBox external = new() { Content = "Allow this server to receive the transcript and files" };
    private string? approvalUrl;
    private readonly TextBox question = new() { Watermark = "Ask a follow-up" };
    private readonly TextBlock status = Label(), error = Label(), history = Label(), latest = Label(20), compact = Label(18);
    private LiveTask draft = new();
    private Window? floating;
    private readonly LiveTasks tasks;
    private readonly TemplatesViewModel notes;
    private static TextBlock Label(int size = 14) => new() { TextWrapping = TextWrapping.Wrap, FontSize = size };

    public LiveTaskPanel(Window owner, LiveTasks tasks, TemplatesViewModel notes)
    {
        this.tasks = tasks;
        this.notes = notes;
        ColumnDefinitions = new("*,1.2*");
        Margin = new Thickness(12);
        ColumnSpacing = 16;
        connection.ItemsSource = notes.Connections;
        connection.SelectionChanged += (_, _) => external.IsChecked = false;
        external.IsCheckedChanged += (_, _) => approvalUrl = external.IsChecked == true ? SelectedUrl() : null;
        files.TextChanging += (_, _) => external.IsChecked = false;
        profile.TextChanging += (_, _) => external.IsChecked = false;
        picker.SelectionChanged += (_, _) => { if (picker.SelectedItem is LiveTask t) Edit(t); };
        var edit = new StackPanel { Spacing = 6, Children =
        {
            picker, Buttons(("New", () => Edit(new())), ("Turn advisor", () => Edit(Advisor())),
                ("Duplicate", () => Edit(Current() with { Id = Guid.NewGuid(), Enabled = false, Name = draft.Name + " copy" }))),
            name, instructions, profile, connection, Buttons(("Use default", () => connection.SelectedIndex = -1)),
            model, files, external, automatic, speakers, phrases, pattern, contextual, sound,
            new Expander { Header = "Timing, window and limits (JSON)", Content = settings },
            Buttons(("Save", Save), ("Delete", () => tasks.Delete(Current().Id))), error
        }};
        var read = new StackPanel { Spacing = 10, Children =
        {
            status, latest,
            Buttons(("Pause", () => tasks.Save(Current() with { Enabled = false })),
                ("Resume", () => tasks.Save(Current() with { Enabled = true })),
                ("Run / regenerate", () => tasks.Run(Current().Id)), ("Dismiss", () => tasks.State(Current().Id).Dismissed = true),
                ("Float", () =>
                {
                    if (floating != null) return;
                    floating = new Window { Title = "Live Tasks", Width = 390, Height = 210, Topmost = true, ShowActivated = false,
                        Content = new ScrollViewer { Content = compact, Margin = new Thickness(12) } };
                    floating.Closed += (_, _) => { ((ScrollViewer)floating!.Content!).Content = null; floating = null; };
                    floating.Show(owner);
                })),
            question, Buttons(("Ask", () => { if (!string.IsNullOrWhiteSpace(question.Text)) tasks.Run(Current().Id, question.Text); })),
            new TextBlock { Text = "Previous recommendations", FontWeight = FontWeight.Bold }, history
        }};
        Children.Add(new ScrollViewer { Content = edit });
        var right = new ScrollViewer { Content = read };
        SetColumn(right, 1);
        Children.Add(right);
        tasks.Changed += Reload;
        tasks.Recommended += t =>
        {
            if (t.Sound && OperatingSystem.IsWindows()) MessageBeep(0x40);
        };
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(160) };
        timer.Tick += (_, _) => Refresh();
        owner.Closed += (_, _) => timer.Stop();
        Reload();
        timer.Start();
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern bool MessageBeep(uint type);

    private WrapPanel Buttons(params (string Title, Action Click)[] actions)
    {
        var panel = new WrapPanel();
        foreach (var (title, click) in actions)
        {
            var button = new Button { Content = title };
            button.Click += (_, _) =>
            {
                error.Text = "";
                try { click(); }
                catch (Exception e) { error.Text = e.Message; }
            };
            panel.Children.Add(button);
        }
        return panel;
    }

    private LiveTask Current() => tasks.Get(draft.Id);
    private void Reload()
    {
        var items = tasks.Items.ToArray();
        var selected = items.FirstOrDefault(t => t.Id == draft.Id) ?? items.FirstOrDefault();
        picker.ItemsSource = items;
        if (selected != null) picker.SelectedItem = selected;
        else Edit(new());
        error.Text = tasks.Error;
    }

    private void Edit(LiveTask t)
    {
        draft = t;
        if (!tasks.Items.Contains(t)) picker.SelectedIndex = -1;
        name.Text = t.Name;
        instructions.Text = t.Instructions;
        profile.Text = t.Profile;
        connection.SelectedItem = notes.Connections.FirstOrDefault(c => c.Id == t.ConnectionId);
        model.Text = t.Model;
        files.Text = string.Join(Environment.NewLine, t.Files);
        speakers.Text = string.Join(", ", t.Speakers);
        phrases.Text = string.Join(Environment.NewLine, t.Phrases);
        pattern.Text = t.Pattern;
        contextual.IsChecked = t.Contextual;
        automatic.IsChecked = t.Automatic;
        sound.IsChecked = t.Sound;
        external.IsChecked = false;
        try { external.IsChecked = tasks.Approved(t); }
        catch (Exception e) when (e is InvalidOperationException or FormatException or LlmException) { error.Text = e.Message; }
        settings.Text = JsonSerializer.Serialize(new { t.Enabled, t.MatchAny,
            t.WindowSegments, t.IntervalSeconds, t.CooldownSeconds, t.DebounceMs, t.CallsPerMinute,
            t.PricePerMillion, t.SessionBudgetUsd }, LiveTasks.Json);
    }

    private string? SelectedUrl() => ((connection.SelectedItem as LlmConnection) ?? notes.DefaultConnection)?.BaseUrl;

    private void Save()
    {
        if (external.IsChecked == true && (approvalUrl == null || approvalUrl != SelectedUrl()))
        {
            external.IsChecked = false;
            throw new InvalidOperationException("The server changed. Check the destination and approve it again.");
        }
        var t = JsonSerializer.Deserialize<LiveTask>(settings.Text ?? "", LiveTasks.Json) ?? throw new JsonException();
        const StringSplitOptions split = StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries;
        tasks.Save(t with { Id = draft.Id, Name = name.Text ?? "", Instructions = instructions.Text ?? "",
            Speakers = (speakers.Text ?? "").Split(',', split), Phrases = (phrases.Text ?? "").Split('\n', split),
            Pattern = pattern.Text ?? "", Contextual = contextual.IsChecked == true, Automatic = automatic.IsChecked == true,
            Sound = sound.IsChecked == true,
            Profile = profile.Text?.Trim() ?? "", ConnectionId = (connection.SelectedItem as LlmConnection)?.Id,
            Model = model.Text?.Trim() ?? "", Files = (files.Text ?? "").Split('\n', split) },
            external.IsChecked == true);
    }

    private void Refresh()
    {
        if (approvalUrl != null && approvalUrl != SelectedUrl()) external.IsChecked = false;
        external.Content = Uri.TryCreate(SelectedUrl(), UriKind.Absolute, out var server)
            ? $"Allow {server.Authority} to receive the transcript and files" : "Select a server before approval";
        if (picker.SelectedItem is not LiveTask t)
        {
            status.Text = "Save a task. Select Resume to start monitoring.";
            compact.Text = latest.Text = history.Text = "";
            return;
        }
        var s = tasks.State(t.Id);
        var mode = s.Running ? "Running" : !t.Enabled ? "Paused" : !t.Automatic ? "Manual" : s.Pending ? "Waiting" : "Enabled";
        status.Text = $"{mode} · {tasks.Recording?.Name ?? "Not recording"} · {s.LastExecution?.LocalDateTime:T} {s.Reason}\n" +
            $"{(s.Estimated ? "~" : "")}{s.Tokens} tokens {(s.CostUsd.HasValue ? $"USD {s.CostUsd:F5}" : "")}\n{s.Error}";
        latest.Text = compact.Text = s.Preview.Length > 0 ? s.Preview : s.Dismissed ? "" : s.History.LastOrDefault()?.Text ?? "";
        if (IsEffectivelyVisible) history.Text = string.Join("\n\n", s.History.AsEnumerable().Reverse().Select(r => $"{r.At.LocalDateTime:T} · {r.Text}"));
    }

    private static LiveTask Advisor() => new()
    {
        Name = "Zylnaris - Live Turn Advisor", Profile = "Thursday game", Contextual = true,
        Files = [Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "AudioTranscriber",
            "Live transcripts", "Thursday game", "Zylnaris.md")],
        Instructions = """
            Advise the player in real time in Starfinder 2e. Respond only when the GM calls on Zylnaris
            (Zilnaris, Silnaris), the turn approaches, or the party needs this character's input.
            Skip unrelated talk and other turns. Under 120 words: one situation sentence, best action,
            skill and actual modifier, exact words to the GM, one in-character line and one alternative.
            Zylnaris is a Dragonkin Solarian and professional butler. Address companions as masters,
            especially Master Argus. Be formal, courteous, composed and occasionally dry.
            Favor actual strong skills and creative Butler Lore. Never invent abilities or modifiers.
            Separate confirmed rules from suggestions needing GM approval. Track attempts, rulings,
            failed checks, successful strategies and remaining resources.
            """
    };
}
