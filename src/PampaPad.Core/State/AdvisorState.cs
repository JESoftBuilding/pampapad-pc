namespace PampaPad.Core;

/// <summary>En qué anda el asesor de voz (plan de la 1.7.0): lo escribe lazo.py en su .estado.</summary>
public enum AdvisorPhase
{
    Listening,
    Thinking,
    Speaking,
}

/// <summary>
/// La charla de voz que corre (plan de la 1.7.0): el nombre de asesores.json, el estado y el color "#RRGGBB" o vacío. BusyAt es la hora
/// del último toque a otro asesor mientras éste corría (el archivo ocupado del lanzador); la consola lo muestra 5 s.
/// </summary>
public sealed record AdvisorState(string Name, AdvisorPhase Phase, string Color, DateTimeOffset? BusyAt = null);
