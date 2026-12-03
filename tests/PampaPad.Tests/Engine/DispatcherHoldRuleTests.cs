using Microsoft.Extensions.Time.Testing;
using PampaPad.Core;

namespace PampaPad.Tests;

// Desde la 1.6.1 (decisión 49) el programa no obliga a mantener para parar o pausar: pide mantener lo que la biblioteca pone en onHold.
public class DispatcherHoldRuleTests
{
    private const string Config = """
        {
          "version": 1,
          "pages": [ { "id": "p", "name": "P", "keys": [
            { "position": 1, "label": "Parar", "action": "parar", "hotkey": "Ctrl+Alt+P" },
            { "position": 2, "label": "Pausa", "action": "pausar", "onHold": { "action": "seguir" } }
          ] } ],
          "actions": [
            { "id": "parar", "name": "Parar", "steps": [ { "type": "obs.record", "do": "stop" } ] },
            { "id": "pausar", "name": "Pausar", "steps": [ { "type": "obs.record", "do": "pause" } ] },
            { "id": "seguir", "name": "Seguir", "steps": [ { "type": "obs.record", "do": "resume" } ] }
          ]
        }
        """;

    [Fact]
    public async Task A_key_that_stops_with_a_tap_fires_from_the_console_and_from_its_hotkey()
    {
        await using var rig = new DispatcherRig(Config);

        rig.Dispatcher.Receive(new InputEvent("console", "key.1", Gesture.Press));
        rig.Dispatcher.Receive(new InputEvent("console", "key.1", Gesture.Release));
        await Poll.Until(() => rig.Finished.Count == 1);
        Assert.True(rig.Windows.Press("Ctrl+Alt+P"));
        await Poll.Until(() => rig.Finished.Count == 2);

        Assert.Equal(new[] { ("parar", Trigger.Key), ("parar", Trigger.Hotkey) }, rig.Finished.Select(result => (result.ActionId, result.RequestedBy)));
        Assert.Equal(2, rig.Record.Runs.Count);
        Assert.Empty(rig.State.Current.Problems);
    }

    [Fact]
    public async Task On_the_pause_key_a_tap_pauses_and_a_hold_resumes()
    {
        var clock = new FakeTimeProvider();
        await using var rig = new DispatcherRig(Config, clock: clock);

        rig.Dispatcher.Receive(new InputEvent("console", "key.2", Gesture.Press));
        rig.Dispatcher.Receive(new InputEvent("console", "key.2", Gesture.Release));      // un toque: pausar
        await Poll.Until(() => rig.Finished.Count == 1);

        rig.Dispatcher.Receive(new InputEvent("console", "key.2", Gesture.Press));
        for (int i = 0; i < 10; i++)
        {
            clock.Advance(TimeSpan.FromMilliseconds(100));
            rig.Dispatcher.Receive(new InputEvent("console", "key.2", Gesture.Press));
        }

        await Poll.Until(() => rig.Finished.Count == 2);

        Assert.Equal(new[] { "pausar", "seguir" }, rig.Finished.Select(result => result.ActionId));
        Assert.Equal(2, rig.Record.Runs.Count);
    }
}
