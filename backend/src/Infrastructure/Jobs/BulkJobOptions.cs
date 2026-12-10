namespace Asisya.Infrastructure.Jobs;

public sealed class BulkJobOptions
{
    public const string SectionName = "BulkJobs";

    /// <summary>Permite apagar el trabajador en una instancia (por ejemplo, réplicas que solo atienden HTTP).</summary>
    public bool WorkerEnabled { get; set; } = true;

    /// <summary>Cada cuánto se consulta la cola cuando no llega un aviso local.</summary>
    public double PollIntervalSeconds { get; set; } = 2;

    /// <summary>Tiempo que una instancia conserva un trabajo antes de que otra pueda retomarlo.</summary>
    public double LeaseSeconds { get; set; } = 300;

    public int MaxAttempts { get; set; } = 3;
}
