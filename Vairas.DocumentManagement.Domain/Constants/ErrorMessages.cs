namespace Vairas.DocumentManagement.Domain.Constants;

/// <summary>Messages of the expected errors. They are shown to clients and must not carry internal details.</summary>
public static class ErrorMessages
{
    public const string AccessDenied = "Access denied.";
    public const string ActiveContentForbidden = "The template contains macros or other active content.";
    public const string ActiveTemplateRequired = "There is no active template for this kind of document.";
    public const string AdmissionExpired = "The check of the session took too long. Repeat the request.";
    public const string ArtifactsIncomplete = "The rendered files of this version are incomplete.";
    public const string AuthenticationRequired = "Authentication required.";
    public const string AuthorityExpired = "The check of the school authority took too long. Repeat the request.";
    public const string BlockContentControlRequired = "A field of the template must stand in a paragraph of its own.";
    public const string BodyContentControlsRequired = "Fields are allowed only in the body of the template.";
    public const string BusinessRuleRejected = "The command violates a business rule.";
    public const string CandidateNoLongerPublishable = "The version can no longer be published.";
    public const string CleanFileRequired = "The file is not scanned yet, was rejected or serves another purpose.";
    public const string ContentControlNotValid = "A field of the template is not valid.";
    public const string ContractCancelled = "The contract is cancelled.";
    public const string ContractChanged = "The contract or its signed copy has changed. Ask for a new link.";
    public const string CurrentPublicationRequired = "Only the current published version can be used this way.";
    public const string CurrentVersionMismatch = "This version is not the current version of the document.";
    public const string DependencyUnavailable = "A required dependency is unavailable.";
    public const string DocumentChanged = "The document has changed. Ask for a new link.";
    public const string DocumentTransitionNotAllowed = "The current state of the version does not allow this change.";
    public const string DocxNotValid = "The file is not a valid DOCX document.";
    public const string DocxRequired = "A template must be a DOCX document.";
    public const string DocxStructureNotValid = "The structure of the DOCX document is not valid.";
    public const string DownloadFormatNotValid = "The format must be pdf or docx.";
    public const string EnrollmentNotEligible = "A contract cannot be generated for this enrollment.";
    public const string EventAggregateNotValid = "The message names another enrollment than its envelope.";
    public const string EventEnvelopeNotValid = "The envelope of the message is not valid.";
    public const string EventIdReused = "The event ID was already used for a different message.";
    public const string EventNotValid = "The message is not a supported event.";
    public const string EventRevisionNotValid = "The message names another revision than its envelope.";
    public const string EvidenceMismatch = "The training evidence does not belong to this request.";
    public const string EvidenceNotCurrent = "The training evidence of this version is no longer current.";
    public const string EvidenceStale = "The training evidence has changed. Prepare the document again.";
    public const string ExternalRelationshipForbidden = "The template refers to content outside the file.";
    public const string FileIntegrityFailure = "The stored file does not match its recorded size and checksum.";
    public const string FileSizeNotValid = "The recorded size of the stored file is not valid.";
    public const string FileStorageNotConfigured = "The file storage is not configured.";
    public const string IdempotencyKeyRequired = "The Idempotency-Key header must be a non-empty UUID.";
    public const string IdempotencyKeyReused = "The idempotency key was already used for a different request.";
    public const string InvalidIdentity = "A valid user token with a session is required.";
    public const string NoCurrentDocument = "The document has no current version.";
    public const string NotFound = "Resource not found or not visible.";
    public const string OperationPending = "The same operation is still being carried out.";
    public const string PdfConversionFailed = "The document could not be converted to PDF.";
    public const string PdfOutputNotValid = "The renderer did not produce a PDF file.";
    public const string PdfRequired = "A signed copy must be a PDF file.";
    public const string PreparedVersionRequired = "Only a prepared version can be reviewed.";
    public const string ProfileEvidenceNotValid = "User Management returned a profile that cannot be used.";
    public const string PublishedVersionRequired = "Only a published version of this document can be selected.";
    public const string ReadyEvidenceRequired =
        "The training evidence is incomplete; the version can be published for review only.";
    public const string RenderBasisChanged = "The data of the document changed while it was being rendered.";
    public const string RendererTimeout = "The renderer did not finish in time.";
    public const string RendererUnavailable = "The renderer is unavailable.";
    public const string RequestNotValid = "The request is not valid.";
    public const string RequiredTemplateFieldsMissing =
        "The template lacks fields that are required for this kind of document.";
    public const string ResourceConflict = "The request conflicts with the current state of the resource.";
    public const string ReviewedPreparedVersionRequired = "Only a prepared version that was reviewed can be published.";
    public const string RevisionConflict = "The resource has changed since it was read.";
    public const string SchoolEvidenceNotValid = "School Management returned an authority that cannot be used.";
    public const string SessionInvalid = "The session is not active.";
    public const string SignedCopyChanged = "The signed copy was replaced. Ask for a new link.";
    public const string SigningDateInFuture = "The declared signing date is in the future.";
    public const string SourceSnapshotVersionNotValid = "The source snapshot version is not valid.";
    public const string StoredAnswerNotValid = "The saved answer of the operation cannot be read.";
    public const string StudentBindingNotValid = "User Management returned a student binding that cannot be used.";
    public const string StudentBindingRequired = "The enrollment is not bound to a student.";
    public const string TemplateFieldUnknown = "The template contains a field the service does not know.";
    public const string TemplateNoLongerActive = "The template version is no longer active.";
    public const string TemplateSelectionRequired = "Several templates of this kind are active; name the template.";
    public const string TemplateSizeNotValid = "The template is empty or too large.";
    public const string TemplateTransitionNotAllowed =
        "The current status of the template version does not allow this change.";
    public const string TemplateUnsafe = "The template archive is not safe to open.";
    public const string UploadNotValid = "The purpose or the size of the upload is not valid.";
    public const string UploadSizeNotValid = "The uploaded file is empty or too large.";
    public const string WorkloadTokenUnavailable = "The service could not obtain its own access token.";
}
