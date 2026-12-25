namespace Vairas.DocumentManagement.Integrations;

public interface IWorkloadTokenProvider
{
    Task<string> GetAsync(CancellationToken ct);
}
