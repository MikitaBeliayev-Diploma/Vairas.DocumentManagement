using System.Linq.Expressions;
using Vairas.DocumentManagement.Domain;

namespace Vairas.DocumentManagement.Business;

public interface IDocumentOwners
{
    Task<DocumentActor> ReadmitAsync(DocumentActor actor, CancellationToken ct);
    Task<DocumentAuthority> AuthorityAsync(Guid school, Guid? enrollment, DocumentActor actor, CancellationToken ct);
    Task<DocumentProfile> ProfileAsync(Guid studentId, CancellationToken ct);

    /// <summary>AC-040: the name of the person who prepared the evidence, or null when User Management does not give one.</summary>
    Task<string?> UserNameAsync(Guid userId, CancellationToken ct) => Task.FromResult<string?>(null);
    Task<EvidencePayload> EvidenceAsync(
        Guid school,
        Guid enrollment,
        string version,
        DocumentActor actor,
        CancellationToken ct
    );
    Task<OwnerDecisionResponse> DecideAsync(Guid operation, OwnerDecisionRequest request, CancellationToken ct);
    Task<OwnerDecisionResponse?> DecisionAsync(Guid school, Guid operation, Guid actor, CancellationToken ct);
    Task<long> RevisionAsync(Guid school, Guid enrollment, CancellationToken ct);
}
