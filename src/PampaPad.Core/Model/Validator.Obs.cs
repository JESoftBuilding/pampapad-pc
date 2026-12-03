using System.Text.Json;

namespace PampaPad.Core;

// La regla del validador que mira pasos de OBS (02 §10, problema 12). Va aparte por el tope de 300 líneas (01 §1).
// Como el resto del validador, no usa el catálogo de pasos: mira el type y los parámetros tal como están en el archivo.
// El problema 10 (parar y pausar con un toque) se sacó en la 1.6.1, decisión 49: si una tecla pide mantener lo decide su onHold.
public static partial class Validator
{
    // Problema 12: con OBS no se usan combinaciones de teclas (Decidido 10).
    private static void CheckRequests(Config config, List<Problem> found)
    {
        foreach ((int actionIndex, Action action) in config.Actions.Indexed())
        {
            foreach ((int stepIndex, Step step) in action.Steps.Indexed())
            {
                if (step.Type == ObsRequestStep.TypeId && Parameter(step, "requestType") is { } type && ObsRequestStep.Forbidden.Contains(type))
                {
                    found.Add(Error(
                        $"actions[{actionIndex}].steps[{stepIndex}].requestType",
                        ProblemCodes.RequestForbidden,
                        $"obs.request no admite {type}: con OBS no se usan combinaciones de teclas (decisión 10)."));
                }
            }
        }
    }

    private static string? Parameter(Step step, string name) =>
        step.Parameters.TryGetValue(name, out JsonElement value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;
}
