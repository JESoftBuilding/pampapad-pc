using System.Text.Json;
using PampaPad.Core;
using static PampaPad.Tests.ProjectionCase;

namespace PampaPad.Tests;

/// <summary>El asesor de voz en la consola, la bandeja y el puente (plan de la 1.7.0).</summary>
public class AdvisorTests
{
    private static readonly AdvisorState Trainer = new("Entrenador", AdvisorPhase.Listening, "#2ECC71");

    [Theory]
    [InlineData("Entrenador\tescuchando\t#2ECC71", AdvisorPhase.Listening, "#2ECC71")]
    [InlineData("Entrenador\tpensando\t", AdvisorPhase.Thinking, "")]
    [InlineData("Entrenador\thablando", AdvisorPhase.Speaking, "")]
    public void Parse_reads_name_phase_and_color(string text, AdvisorPhase phase, string color) =>
        Assert.Equal(new AdvisorState("Entrenador", phase, color), AdvisorWatch.Parse(text));

    [Theory]
    [InlineData("")]
    [InlineData("Entrenador")]
    [InlineData("Entrenador\tdurmiendo\t#2ECC71")]
    [InlineData("\tescuchando\t#2ECC71")]
    public void Parse_skips_what_it_does_not_understand(string text) => Assert.Null(AdvisorWatch.Parse(text));

    [Fact]
    public void Read_takes_only_a_state_whose_lock_names_a_live_process()
    {
        using var folder = new TempFolder();
        File.WriteAllText(folder.Combine("aaa.estado"), "Muerto\thablando\t#FF0000");
        File.WriteAllText(folder.Combine("aaa.lock"), "111\t2026-12-21T10:00:00");
        File.WriteAllText(folder.Combine("huerfano.estado"), "Sin lock\thablando\t");
        File.WriteAllText(folder.Combine("entrenador.estado"), "Entrenador\tescuchando\t#2ECC71");
        File.WriteAllText(folder.Combine("entrenador.lock"), "222\t2026-12-21T10:00:00");
        var asked = new List<(int Pid, DateTime? Since)>();

        AdvisorState? advisor = AdvisorWatch.Read(folder.Root, (pid, since) => { asked.Add((pid, since)); return pid == 222; });

        Assert.Equal(Trainer, advisor);
        Assert.Equal(new DateTime(2026, 12, 21, 10, 0, 0), asked.Single(call => call.Pid == 222).Since);
    }

    [Fact]
    public void Read_gives_null_without_folder_or_live_state_and_brings_the_busy_time()
    {
        using var folder = new TempFolder();
        Assert.Null(AdvisorWatch.Read(folder.Combine("no-existe"), (_, _) => true));

        File.WriteAllText(folder.Combine("entrenador.estado"), "Entrenador\tescuchando\t#2ECC71");
        File.WriteAllText(folder.Combine("entrenador.lock"), "222");
        Assert.Null(AdvisorWatch.Read(folder.Root, (_, _) => false));

        File.WriteAllText(folder.Combine("ocupado"), "entrenador");
        var touched = new DateTime(2026, 12, 21, 13, 0, 0, DateTimeKind.Utc);
        File.SetLastWriteTimeUtc(folder.Combine("ocupado"), touched);
        Assert.Equal(new DateTimeOffset(touched), AdvisorWatch.Read(folder.Root, (_, since) => since is null)!.BusyAt);
    }

    [Theory]
    [InlineData(AdvisorPhase.Listening, "ENTRENADOR ESCUCHANDO")]
    [InlineData(AdvisorPhase.Thinking, "ENTRENADOR PENSANDO")]
    [InlineData(AdvisorPhase.Speaking, "ENTRENADOR HABLANDO")]
    public void The_scene_line_names_the_advisor_and_its_phase_with_or_without_obs(AdvisorPhase phase, string line)
    {
        AdvisorState advisor = Trainer with { Phase = phase };

        Assert.Equal(new ConsoleText(line), Project(State() with { Advisor = advisor }).SceneLine);
        Assert.Equal(new ConsoleText(line), Project(State(link: ObsLinkState.Closed) with { Advisor = advisor }).SceneLine);
        Assert.Equal(new ConsoleText("CAMARA"), Project(State()).SceneLine);
    }

    [Fact]
    public void Busy_shows_five_seconds_in_amber_and_a_failed_action_still_wins()
    {
        AppState busy = State() with { Advisor = Trainer with { BusyAt = Now - TimeSpan.FromSeconds(4) } };
        AppState old = State() with { Advisor = Trainer with { BusyAt = Now - TimeSpan.FromSeconds(5) } };
        AppState failed = busy with { RecentFailure = new RecentFailure(Notifier.ActionFailed, "Banco", 2, Now) };

        Assert.Equal(new ConsoleText("OCUPADO: ENTRENADOR", 1), Project(busy).SceneLine);
        Assert.Equal(new ConsoleText("ENTRENADOR ESCUCHANDO"), Project(old).SceneLine);
        Assert.StartsWith("FALLO", Project(failed).SceneLine.Text, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(AdvisorPhase.Listening, 0x0B, 0x33, 0x1C, LedEffect.Steady)]
    [InlineData(AdvisorPhase.Thinking, 0x2E, 0xCC, 0x71, LedEffect.Blink1Hz)]
    [InlineData(AdvisorPhase.Speaking, 0x2E, 0xCC, 0x71, LedEffect.Steady)]
    public void The_strip_takes_the_advisor_color_by_phase(AdvisorPhase phase, byte r, byte g, byte b, LedEffect effect)
    {
        ConsoleFrame frame = Project(State() with { Advisor = Trainer with { Phase = phase } });

        Assert.All(frame.Strip, led => Assert.Equal(new LedColor(r, g, b, effect), led));
    }

    [Fact]
    public void Recording_and_a_bad_color_keep_the_strip_as_before()
    {
        Assert.Equal(new LedColor(255, 0, 0), Project(State(RecordingState.Recording) with { Advisor = Trainer }).Strip[0]);
        Assert.Equal(LedColor.Off, Project(State() with { Advisor = Trainer with { Color = "verde" } }).Strip[0]);
        Assert.Equal(LedColor.Off, Project(State() with { Advisor = Trainer with { Color = "" } }).Strip[0]);
    }

    [Fact]
    public void The_tray_and_the_bridge_name_the_advisor()
    {
        AppState state = State() with { Advisor = Trainer with { Phase = AdvisorPhase.Speaking } };

        Assert.Contains("Entrenador · hablando", TraySummary.From(state).Tooltip, StringComparison.Ordinal);
        Assert.DoesNotContain("Entrenador", TraySummary.From(State()).Tooltip, StringComparison.Ordinal);
        Assert.Contains("\"advisor\":{\"name\":\"Entrenador\",\"phase\":\"speaking\",\"color\":\"#2ECC71\"}",
            JsonSerializer.Serialize(StateView.From(state), Json.Compact), StringComparison.Ordinal);
        Assert.DoesNotContain("advisor", JsonSerializer.Serialize(StateView.From(State()), Json.Compact), StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_watch_puts_the_advisor_in_the_state_and_takes_it_away()
    {
        using var folder = new TempFolder();
        await using var state = new StateStore();
        using var stop = new CancellationTokenSource();
        Task loop = new AdvisorWatch(folder.Root, state, TimeProvider.System, (_, _) => true).RunAsync(stop.Token);

        File.WriteAllText(folder.Combine("entrenador.lock"), "1");
        File.WriteAllText(folder.Combine("entrenador.estado"), "Entrenador\tpensando\t#2ECC71");
        await Until(() => state.Current.Advisor?.Phase == AdvisorPhase.Thinking);
        File.Delete(folder.Combine("entrenador.estado"));
        await Until(() => state.Current.Advisor is null);

        await stop.CancelAsync();
        await loop;
    }

    private static async Task Until(Func<bool> done)
    {
        for (int i = 0; i < 50 && !done(); i++)
        {
            await Task.Delay(100);
        }

        Assert.True(done());
    }
}
