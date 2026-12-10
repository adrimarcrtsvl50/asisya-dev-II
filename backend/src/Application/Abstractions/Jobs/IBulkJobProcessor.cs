namespace Asisya.Application.Abstractions.Jobs;

public interface IBulkJobProcessor
{
    /// <summary>Toma el siguiente trabajo pendiente y lo ejecuta. Devuelve <c>false</c> si no había ninguno.</summary>
    Task<bool> ProcessNextAsync(CancellationToken cancellationToken);
}
