using Asisya.Application.Abstractions.Persistence;
using Asisya.Domain.Entities;
using Asisya.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace Asisya.Infrastructure.Persistence.Repositories;

/// <summary>
/// Cola de trabajos sobre PostgreSQL. Las transiciones son sentencias atómicas con condición sobre el
/// titular (<c>lease_token</c>), de modo que una instancia que perdió el trabajo no puede cerrarlo.
/// </summary>
public sealed class BulkJobRepository(AsisyaDbContext db) : IBulkJobRepository
{
    private const int Queued = (int)BulkJobStatus.Queued;
    private const int Running = (int)BulkJobStatus.Running;
    private const int Loaded = (int)BulkJobStatus.Loaded;
    private const int Failed = (int)BulkJobStatus.Failed;
    private const string ExhaustedMessage = "Se agotaron los reintentos del trabajo.";

    public async Task AddAsync(BulkJob job, CancellationToken cancellationToken) =>
        await db.BulkJobs.AddAsync(job, cancellationToken);

    public Task<BulkJob?> FindAsync(Guid id, CancellationToken cancellationToken) =>
        db.BulkJobs.AsNoTracking().FirstOrDefaultAsync(job => job.Id == id, cancellationToken);

    public async Task<BulkJob?> TryClaimNextAsync(TimeSpan lease, int maxAttempts, CancellationToken cancellationToken)
    {
        var leaseSeconds = lease.TotalSeconds;

        // Un trabajo cuyo titular desapareció y que ya gastó todos sus intentos se da por fallido.
        await db.Database.ExecuteSqlAsync(
            $"""
            UPDATE bulk_jobs
            SET status = {Failed}, error = {ExhaustedMessage}, finished_at = now(), lease_token = NULL, locked_until = NULL
            WHERE status = {Running} AND locked_until < now() AND attempts >= {maxAttempts}
            """,
            cancellationToken);

        // FOR UPDATE SKIP LOCKED: si otra instancia está tomando esa fila, esta pasa a la siguiente sin esperar.
        // Un trabajo ya cargado cuyo titular desapareció también se toma, pero conserva su estado y no gasta
        // un intento: quien lo reciba solo tiene que cerrarlo.
        var claimed = await db.BulkJobs
            .FromSql(
                $"""
                UPDATE bulk_jobs
                SET status = CASE WHEN status = {Loaded} THEN {Loaded} ELSE {Running} END,
                    attempts = CASE WHEN status = {Loaded} THEN attempts ELSE attempts + 1 END,
                    lease_token = gen_random_uuid(),
                    locked_until = now() + make_interval(secs => {leaseSeconds}),
                    started_at = COALESCE(started_at, now())
                WHERE id = (
                    SELECT id
                    FROM bulk_jobs
                    WHERE ((status = {Queued} OR (status = {Running} AND locked_until < now())) AND attempts < {maxAttempts})
                       OR (status = {Loaded} AND locked_until < now())
                    ORDER BY created_at
                    FOR UPDATE SKIP LOCKED
                    LIMIT 1)
                RETURNING *
                """)
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        return claimed.FirstOrDefault();
    }

    public async Task<bool> MarkCompletedAsync(Guid id, CancellationToken cancellationToken)
    {
        // Las fechas del trabajo usan siempre el reloj de la base, igual que el arrendamiento.
        var affected = await db.BulkJobs
            .Where(job => job.Id == id && job.Status == BulkJobStatus.Loaded)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(job => job.Status, BulkJobStatus.Completed)
                    .SetProperty(job => job.FinishedAt, job => DateTime.UtcNow)
                    .SetProperty(job => job.LeaseToken, (Guid?)null)
                    .SetProperty(job => job.LockedUntil, (DateTime?)null),
                cancellationToken);

        return affected == 1;
    }

    public async Task<bool> MarkFailedAsync(Guid id, Guid leaseToken, string reason, CancellationToken cancellationToken)
    {
        var affected = await OwnedBy(id, leaseToken).ExecuteUpdateAsync(
            setters => setters
                .SetProperty(job => job.Status, BulkJobStatus.Failed)
                .SetProperty(job => job.Error, reason)
                .SetProperty(job => job.FinishedAt, job => DateTime.UtcNow)
                .SetProperty(job => job.LeaseToken, (Guid?)null)
                .SetProperty(job => job.LockedUntil, (DateTime?)null),
            cancellationToken);

        return affected == 1;
    }

    public async Task<bool> ReleaseAsync(Guid id, Guid leaseToken, bool refundAttempt, CancellationToken cancellationToken)
    {
        var refund = refundAttempt ? 1 : 0;
        var affected = await OwnedBy(id, leaseToken).ExecuteUpdateAsync(
            setters => setters
                .SetProperty(job => job.Status, BulkJobStatus.Queued)
                .SetProperty(job => job.Attempts, job => job.Attempts - refund)
                .SetProperty(job => job.LeaseToken, (Guid?)null)
                .SetProperty(job => job.LockedUntil, (DateTime?)null),
            cancellationToken);

        return affected == 1;
    }

    private IQueryable<BulkJob> OwnedBy(Guid id, Guid leaseToken) =>
        db.BulkJobs.Where(job => job.Id == id && job.LeaseToken == leaseToken && job.Status == BulkJobStatus.Running);
}
