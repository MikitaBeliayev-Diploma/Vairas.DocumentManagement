namespace Vairas.DocumentManagement.Business.Models;

/// <summary>Something a worker has to look at: the school and the ID of a job, a publication, a file or an enrollment.</summary>
public sealed record WorkItem(Guid SchoolId, Guid ItemId);
