namespace Vairas.DocumentManagement.Rendering;

/// <summary>
/// The fields a template may contain. A field is a content control of the DOCX document whose tag is one of these
/// names; the renderer replaces its content with the value of the document being generated.
/// </summary>
public static class TemplateFields
{
    public const string SchoolName = "schoolName";
    public const string StudentName = "studentName";
    public const string SchoolId = "schoolId";
    public const string EnrollmentId = "enrollmentId";
    public const string Category = "category";
    public const string Kind = "kind";
    public const string GeneratedAt = "generatedAt";
    public const string SnapshotVersion = "snapshotVersion";
    public const string Readiness = "readiness";
    public const string MissingItems = "missingItems";

    /// <summary>The only field that is filled with a table: one row for each training record.</summary>
    public const string EvidenceRows = "evidenceRows";
    public const string ProgramVersion = "programVersion";
    public const string ChecklistVersion = "checklistVersion";
    public const string RuleSources = "ruleSources";
    public const string PreparedBy = "preparedBy";
    public const string PreparedAt = "preparedAt";
    public const string ConfirmedTraining = "confirmedTraining";

    public static readonly IReadOnlyList<string> All =
    [
        SchoolName,
        StudentName,
        SchoolId,
        EnrollmentId,
        Category,
        Kind,
        GeneratedAt,
        SnapshotVersion,
        Readiness,
        MissingItems,
        EvidenceRows,
        ProgramVersion,
        ChecklistVersion,
        RuleSources,
        PreparedBy,
        PreparedAt,
        ConfirmedTraining,
    ];
}
