namespace Vairas.DocumentManagement.Domain.Entities;

/// <summary>What a template is for and what a generated document is. The names are stored and returned as text.</summary>
public enum DocumentKind
{
    TrainingContract,
    PracticalJournal,
    CompletionReport,
}
