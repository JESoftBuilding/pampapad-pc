using System.Text.Json;
using System.Text.Json.Serialization;

namespace PampaPad.Core;

// Los datos del puente (01 §5): uno por pedido, respuesta y evento. Los de los pedidos prohíben los campos desconocidos, porque la
// página es entrada no confiable (Decidido 9, en bloque); los que salen no, porque los escribe el núcleo. El espejo en TypeScript es
// ui/src/bridge/contract.ts, y Contract.cs no deja que se separen.

/// <summary>Un pedido o una respuesta sin datos: viaja como {}.</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record NoData;

/// <summary>log.read (05 §11): cuántas entradas y los filtros. Level es el mínimo: warning trae warning y error.</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record LogReadRequest(int? Count = null, LogLevel? Level = null, Trigger? RequestedBy = null, Guid? RunId = null, string? Script = null);

public sealed record LogReadResponse(IReadOnlyList<LogEntry> Entries);

/// <summary>action.cancel (05 §11): un runId, o All en true para todas. Una de las dos.</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record ActionCancelRequest(Guid? RunId = null, bool All = false);

public sealed record ActionCancelResponse(int Cancelled);

/// <summary>
/// config.save (05 §11): la configuración entera, con lo que la página no conoce incluido (el modelo de config.json es la única excepción a
/// "campos desconocidos prohibidos", 01 §5), y la huella del archivo con que se leyó. Un campo de más en este record sí es invalid_data.
/// </summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record ConfigSaveRequest(Config Config, string ExpectedFingerprint);

/// <summary>La huella de lo que quedó escrito y los problemas que no frenan (los warning del archivo, de los pasos y los atajos que Windows rechazó).</summary>
public sealed record ConfigSaveResponse(string Fingerprint, IReadOnlyList<Problem> Problems);

/// <summary>library.reload (05 §11): lo que dejó la carga. Los problemas son los del archivo; los de los pasos y los atajos llegan con el estado.</summary>
public sealed record LibraryReloadResponse(string Fingerprint, IReadOnlyList<Problem> Problems);

/// <summary>
/// action.test (05 §4.2 y §11): la acción tal como está en el borrador, con todo lo que la página no conoce. Contesta en el acto con el
/// runId; el resultado, paso por paso, llega por el evento action.finished.
/// </summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record ActionTestRequest(Action Action);

public sealed record ActionTestResponse(Guid RunId);

/// <summary>window.dirty (05 §11): la página avisa a la cáscara si tiene cambios sin guardar, para que al cerrar la ventana pregunte (01 §5).</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record WindowDirtyRequest(bool Dirty);

/// <summary>
/// Las listas de opciones que pide options.list (05 §4.2): lo que un campo de un paso ofrece elegir. PcLightZones son las zonas de OpenRGB
/// para la tarjeta Luces de la PC (plan de la 1.6.0, decisión 7): Name es la zona y Detail el dispositivo.
/// </summary>
public enum OptionsList
{
    Scenes,
    Inputs,
    Scripts,
    Windows,
    PcLightZones,
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record OptionsListRequest(OptionsList List);

/// <summary>Una opción: Name es lo que se guarda y se muestra; Uuid, el de una escena o entrada de OBS (se guardan los dos, 02 §4.8); Detail, un dato para distinguirla (la ficha de un script, el proceso de una ventana).</summary>
public sealed record OptionItem(string Name, string? Uuid = null, string? Detail = null);

/// <summary>La lista, o Unavailable con el motivo cuando no se puede dar (OBS cerrado): el campo acepta el texto escrito a mano (05 §4.2).</summary>
public sealed record OptionsListResponse(IReadOnlyList<OptionItem> Items, string? Unavailable = null);

/// <summary>hotkeys.suspend (05 §6 y §11): true suelta los atajos globales para grabar una combinación; false los reanuda.</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record HotkeysSuspendRequest(bool Suspended);

/// <summary>console.preview (05 §11; plan de la 9b, decisión 13): el borrador, el estado de muestra y la página que se mira en Teclas. Contesta el ConsoleFrame.</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record ConsolePreviewRequest(Config? Config, ConsolePreviewSample State, string? Page = null);

/// <summary>
/// app.snapshot (01 §5 y 05 §11): versión, versión del esquema, configuración con su huella, estado con su seq, tipos de paso y de
/// condición, y ajustes. Los problemas van dentro del estado, que es donde los junta el Dispatcher.
/// </summary>
public sealed record AppSnapshot(
    string Version,
    int SchemaVersion,
    Config Config,
    string Fingerprint,
    StateView State,
    IReadOnlyList<StepTypeView> StepTypes,
    IReadOnlyList<ConditionTypeView> ConditionTypes,
    SettingsView Settings);

/// <summary>Un tipo de paso con sus campos, de donde sale el formulario de la pantalla Acciones (01 §6).</summary>
public sealed record StepTypeView(string Id, string Name, string Group, IReadOnlyList<Field> Fields)
{
    public static StepTypeView From(IStepType type)
    {
        ArgumentNullException.ThrowIfNull(type);
        return new StepTypeView(type.Id, type.Name, type.Group, type.Fields);
    }
}

/// <summary>Un tipo de condición con sus campos (02 §5): de acá sale el formulario de un "sólo si" y de una comprobación del chequeo.</summary>
public sealed record ConditionTypeView(string Id, string Name, IReadOnlyList<Field> Fields)
{
    public static ConditionTypeView From(ConditionType type)
    {
        ArgumentNullException.ThrowIfNull(type);
        return new ConditionTypeView(type.Id, type.Name, type.Fields);
    }
}

/// <summary>
/// El estado tal como viaja: el de AppState, con el tiempo grabado en milisegundos y el enlace con OBS con guion bajo. Alert es el aviso
/// grave a la vista (9b). PcLights, las luces de la PC con su zona (1.6.0, decisión 8): por app.snapshot llega también a state_read.
/// Advisor, la charla de voz que corre (1.7.0); falta si no hay ninguna.
/// </summary>
public sealed record StateView(
    long Seq,
    UpdateState Update,
    ObsView Obs,
    LibraryState Library,
    IReadOnlyList<Problem> Problems,
    HotkeysState Hotkeys,
    string BasePage,
    string ActivePage,
    IReadOnlyList<RunningAction> Running,
    ActionFailure? LastFailure,
    ConsoleLink Console,
    GraveAlert? Alert,
    string? OverlayPage,
    PcLightsLink PcLights,
    AdvisorState? Advisor = null)
{
    public static StateView From(AppState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        return new StateView(
            state.Seq,
            state.Update,
            ObsView.From(state.Obs),
            state.Library,
            state.Problems,
            state.Hotkeys,
            state.BasePage,
            state.ActivePage,
            state.Running,
            state.LastFailure,
            state.Console,
            state.Alert,
            state.OverlayPage,
            state.PcLights,
            state.Advisor);
    }
}

public sealed record ObsView(
    string Link,
    RecordingState Recording,
    bool Streaming,
    long RecordedMs,
    string? SceneName,
    string? MicName,
    bool MicMuted,
    bool SupportsMarkers,
    bool TakeInProgress)
{
    public static ObsView From(ObsState obs)
    {
        ArgumentNullException.ThrowIfNull(obs);
        return new ObsView(
            LinkName(obs.Link),
            obs.Recording,
            obs.Streaming,
            (long)obs.Recorded.TotalMilliseconds,
            obs.SceneName,
            obs.MicName,
            obs.MicMuted,
            obs.SupportsMarkers,
            obs.TakeInProgress);
    }

    /// <summary>
    /// Con guion bajo, como lo escriben 03 §2 y el glosario (no_websocket, auth_failed): pregunta abierta 59, escrito (b), "convertir
    /// ese enum a mano". Los demás enums viajan en camelCase, por Json.cs.
    /// </summary>
    public static string LinkName(ObsLinkState link) => JsonNamingPolicy.SnakeCaseLower.ConvertName(link.ToString());
}

/// <summary>action.finished: el ActionResult de la acción que terminó, con la duración en milisegundos.</summary>
public sealed record ActionFinishedView(
    string ActionId,
    Guid RunId,
    Trigger RequestedBy,
    bool Ok,
    int? StepNumber,
    string? StepType,
    Failure? Failure,
    long DurationMs,
    IReadOnlyList<StepReport> Steps)
{
    public static ActionFinishedView From(ActionResult result)
    {
        ArgumentNullException.ThrowIfNull(result);
        return new ActionFinishedView(
            result.ActionId,
            result.RunId,
            result.RequestedBy,
            result.Ok,
            result.StepNumber,
            result.StepType,
            result.Failure,
            (long)result.Duration.TotalMilliseconds,
            result.Steps);
    }
}

/// <summary>config.changed: la configuración que quedó después de cargar o de guardar, con la huella de esa misma carga. Los problemas llegan con el estado.</summary>
public sealed record ConfigChangedView(Config Config, string Fingerprint);
