namespace Vairas.DocumentManagement.Domain.Entities;

/// <summary>What a stored file is used for. A file of one purpose is never accepted where another is expected.</summary>
public enum FilePurpose
{
    Template,
    SignedCopy,
    Rendered,
    SourceBasis,
}
