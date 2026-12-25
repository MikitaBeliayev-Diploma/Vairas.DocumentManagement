namespace Vairas.DocumentManagement.Business.Constants;

/// <summary>The messages of other services the service listens to. Each only hints that evidence may have changed.</summary>
public static class SourceEvents
{
    public const int SupportedVersion = 1;

    public const string LearningProducer = "learning";
    public const string SchoolProducer = "school";

    public const string TrainingEvidenceInvalidated = "TrainingEvidenceInvalidated";
    public const string PracticalRecordConfirmed = "PracticalRecordConfirmed";
    public const string PracticalRecordRevised = "PracticalRecordRevised";
    public const string StudentEnrollmentStarted = "StudentEnrollmentStarted";
    public const string StudentEnrollmentCompleted = "StudentEnrollmentCompleted";
    public const string StudentEnrollmentEnded = "StudentEnrollmentEnded";

    public static bool IsSupported(string producer, string eventType)
    {
        return producer switch
        {
            LearningProducer => eventType
                is TrainingEvidenceInvalidated
                    or PracticalRecordConfirmed
                    or PracticalRecordRevised,
            SchoolProducer => eventType
                is StudentEnrollmentStarted
                    or StudentEnrollmentCompleted
                    or StudentEnrollmentEnded,
            _ => false,
        };
    }
}
