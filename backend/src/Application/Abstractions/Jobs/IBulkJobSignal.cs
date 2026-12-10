namespace Asisya.Application.Abstractions.Jobs;

/// <summary>Despierta al trabajador local cuando esta instancia encola un trabajo, sin esperar al siguiente sondeo.</summary>
public interface IBulkJobSignal
{
    void Notify();

    /// <summary>Espera un aviso o, como máximo, el tiempo indicado.</summary>
    Task WaitAsync(TimeSpan timeout, CancellationToken cancellationToken);
}
