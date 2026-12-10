using Asisya.Domain.Enums;
using Asisya.Domain.Exceptions;

namespace Asisya.Domain.Entities;

/// <summary>
/// Trabajo de carga masiva en segundo plano. Se crea con <see cref="Queue"/>; las transiciones posteriores
/// (tomar, completar, fallar, liberar) las hace el repositorio con actualizaciones atómicas en la base,
/// para que varias instancias puedan competir por el mismo trabajo sin duplicarlo.
/// </summary>
public sealed class BulkJob
{
    public const int RequestedByMaxLength = 80;

    public const int ErrorMaxLength = 1000;

    private BulkJob()
    {
    }

    public Guid Id { get; private set; }

    public int RequestedCount { get; private set; }

    public string[] CategoryNames { get; private set; } = [];

    public string RequestedBy { get; private set; } = string.Empty;

    public BulkJobStatus Status { get; private set; }

    public int InsertedCount { get; private set; }

    public long ElapsedMilliseconds { get; private set; }

    public string? Error { get; private set; }

    public int Attempts { get; private set; }

    /// <summary>Identifica a quien tiene tomado el trabajo. Solo ese titular puede cerrarlo.</summary>
    public Guid? LeaseToken { get; private set; }

    public DateTime? LockedUntil { get; private set; }

    public DateTime CreatedAt { get; private set; }

    public DateTime? StartedAt { get; private set; }

    public DateTime? FinishedAt { get; private set; }

    public bool IsFinished => Status is BulkJobStatus.Completed or BulkJobStatus.Failed;

    public static BulkJob Queue(
        Guid id,
        int requestedCount,
        IEnumerable<string>? categoryNames,
        string requestedBy,
        DateTime createdAt)
    {
        if (id == Guid.Empty)
        {
            throw new DomainException("El identificador del trabajo es obligatorio.");
        }

        if (requestedCount < 1)
        {
            throw new DomainException("El trabajo debe pedir al menos un producto.");
        }

        if (string.IsNullOrWhiteSpace(requestedBy))
        {
            throw new DomainException("El trabajo debe registrar quién lo pidió.");
        }

        return new BulkJob
        {
            Id = id,
            RequestedCount = requestedCount,
            CategoryNames = categoryNames?
                .Where(name => !string.IsNullOrWhiteSpace(name))
                .Select(name => name.Trim())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToArray() ?? [],
            RequestedBy = requestedBy.Trim(),
            Status = BulkJobStatus.Queued,
            CreatedAt = createdAt
        };
    }
}
