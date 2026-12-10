namespace Asisya.Application.Common;

public static class TimeProviderExtensions
{
    /// <summary>
    /// Hora actual en UTC con la precisión que guarda la base (microsegundos). Así la fecha que se devuelve
    /// al crear un registro es exactamente la que se leerá después.
    /// </summary>
    public static DateTime GetStorableUtcNow(this TimeProvider clock)
    {
        ArgumentNullException.ThrowIfNull(clock);

        var now = clock.GetUtcNow().UtcDateTime;
        return new DateTime(now.Ticks - (now.Ticks % TimeSpan.TicksPerMicrosecond), DateTimeKind.Utc);
    }
}
