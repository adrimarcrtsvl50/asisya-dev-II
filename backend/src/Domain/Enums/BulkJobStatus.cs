namespace Asisya.Domain.Enums;

public enum BulkJobStatus
{
    Queued = 0,

    Running = 1,

    Completed = 2,

    Failed = 3,

    /// <summary>
    /// Las filas ya están confirmadas en la base, pero falta invalidar la caché y cerrar el trabajo.
    /// Es un estado interno: hacia fuera el trabajo sigue «en curso» hasta que pasa a <see cref="Completed"/>,
    /// de modo que quien lo ve terminado ya no puede leer datos anteriores a la carga.
    /// </summary>
    Loaded = 4
}
