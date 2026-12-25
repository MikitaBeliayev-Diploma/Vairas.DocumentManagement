namespace Vairas.DocumentManagement.Business.Interfaces;

public interface IGenerationJobProcessor
{
    /// <summary>
    /// Carries out one generation job, unless it is finished, not due yet or held by another worker. A failure is
    /// stored with the job and never thrown.
    /// </summary>
    Task ProcessAsync(Guid schoolId, Guid jobId, CancellationToken ct);
}
