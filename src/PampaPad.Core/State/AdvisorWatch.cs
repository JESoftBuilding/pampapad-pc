using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;

namespace PampaPad.Core;

/// <summary>
/// Mira cada medio segundo la carpeta de los asesores de voz (%LOCALAPPDATA%\asesores, plan de la 1.7.0) y pone AppState.Advisor.
/// Un .estado vale sólo si su .lock nombra un proceso vivo nacido antes de la hora del lock: un lazo que se cayó no deja la consola clavada.
/// </summary>
public sealed class AdvisorWatch(string folder, StateStore state, TimeProvider clock, Func<int, DateTime?, bool>? alive = null)
{
    public static readonly TimeSpan Period = TimeSpan.FromMilliseconds(500);

    private readonly Func<int, DateTime?, bool> _alive = alive ?? Alive;

    public async Task RunAsync(CancellationToken ct)
    {
        using var timer = new PeriodicTimer(Period, clock);
        try
        {
            while (await timer.WaitForNextTickAsync(ct).ConfigureAwait(false))
            {
                AdvisorState? now;
                try
                {
                    now = Read(folder, _alive);
                }
                catch (Exception error) when (error is not OperationCanceledException)
                {
                    now = null;   // la carpeta se borró o se trabó a mitad de la vuelta: mejor sin asesor que clavado en el último
                }

                state.Update(current => current.Advisor == now ? current : current with { Advisor = now });
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
        }
    }

    /// <summary>El primer .estado vivo en orden alfabético, o null. Un archivo que no se puede leer o no se entiende se salta.</summary>
    public static AdvisorState? Read(string folder, Func<int, DateTime?, bool> alive)
    {
        ArgumentNullException.ThrowIfNull(alive);
        if (!Directory.Exists(folder))
        {
            return null;
        }

        foreach (string path in Directory.EnumerateFiles(folder, "*.estado").Order(StringComparer.Ordinal))
        {
            try
            {
                if (!LockAlive(Path.ChangeExtension(path, ".lock"), alive) || Parse(ReadShared(path)) is not { } advisor)
                {
                    continue;
                }

                string busy = Path.Combine(folder, "ocupado");
                return File.Exists(busy) ? advisor with { BusyAt = new DateTimeOffset(File.GetLastWriteTimeUtc(busy), TimeSpan.Zero) } : advisor;
            }
            catch (IOException)
            {
                // lazo.py lo está reemplazando o borrando: la próxima vuelta lo lee.
            }
            catch (UnauthorizedAccessException)
            {
            }
        }

        return null;
    }

    /// <summary>"Nombre\testado\t#RRGGBB" (lazo.py, Charla.avisar_estado). El color puede faltar.</summary>
    public static AdvisorState? Parse(string text)
    {
        string[] parts = (text ?? "").Trim().Split('\t');
        AdvisorPhase? phase = parts.Length < 2 ? null : parts[1] switch
        {
            "escuchando" => AdvisorPhase.Listening,
            "pensando" => AdvisorPhase.Thinking,
            "hablando" => AdvisorPhase.Speaking,
            _ => null,
        };
        return phase is { } known && parts[0].Length > 0 ? new AdvisorState(parts[0], known, parts.Length > 2 ? parts[2] : "") : null;
    }

    // "pid\thora", la hora local sin zona de datetime.now().isoformat() (lanzador.py, lazo.py). Sin hora legible sólo se mira el PID.
    private static bool LockAlive(string lockPath, Func<int, DateTime?, bool> alive)
    {
        if (!File.Exists(lockPath))
        {
            return false;
        }

        string[] parts = ReadShared(lockPath).Trim().Split('\t');
        if (!int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out int pid) || pid == 0)   // 0 es el proceso Idle
        {
            return false;
        }

        DateTime? since = parts.Length > 1 && DateTime.TryParse(parts[1], CultureInfo.InvariantCulture, DateTimeStyles.AssumeLocal, out DateTime at) ? at : null;
        return alive(pid, since);
    }

    // Sin trabar el os.replace de lazo.py, que en Windows falla si el archivo está abierto sin FileShare.Delete.
    private static string ReadShared(string path)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    // Como vivo() de lanzador.py: si nació más de 2 s después de la hora del lock, es un PID reciclado.
    private static bool Alive(int pid, DateTime? since)
    {
        try
        {
            using var process = Process.GetProcessById(pid);
            return !process.HasExited && (since is not { } lockedAt || process.StartTime <= lockedAt.AddSeconds(2));
        }
        catch (ArgumentException)
        {
            return false;   // no hay proceso con ese PID
        }
        catch (InvalidOperationException)
        {
            return false;   // terminó mientras se lo miraba
        }
        catch (Win32Exception)
        {
            return true;    // existe pero no deja leer su hora: como lanzador.py sin GetProcessTimes
        }
    }
}
