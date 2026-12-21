using PampaPad.Core;

namespace PampaPad.App;

// La charla de voz que corre (plan de la 1.7.0), aparte por el tope de 300 líneas (01 §1).
internal sealed partial class Composition
{
    // La escribe lazo.py en %LOCALAPPDATA%\asesores, fuera de la carpeta del programa: la copia de desarrollo y la instalada ven la misma.
    private void StartAdvisorWatch()
    {
        string folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "asesores");
        _loops.Add(new AdvisorWatch(folder, _state, TimeProvider.System).RunAsync(_life.Token));
    }
}
