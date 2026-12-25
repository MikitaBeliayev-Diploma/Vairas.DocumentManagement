namespace Vairas.DocumentManagement.Business.Services;

/// <summary>The checks of command arguments that several services share.</summary>
public static class DocumentCommandValidator
{
    public static void RequireId(Guid id)
    {
        if (id == Guid.Empty)
        {
            throw new BadRequestException();
        }
    }

    /// <summary>A name, a reason or another text the user has to give: not blank and not longer than allowed.</summary>
    public static void RequireText(string? text, int maxLength = StateEventMetadata.ReasonMaxLength)
    {
        if (string.IsNullOrWhiteSpace(text) || text.Length > maxLength)
        {
            throw new BadRequestException();
        }
    }

    /// <summary>A command is carried out only against the revision the user saw.</summary>
    public static void RequireRevision(long actual, long expected)
    {
        if (actual != expected)
        {
            throw new ConflictException(ErrorMessages.RevisionConflict);
        }
    }

    public static void RequireUsable(FileObject file, FilePurpose purpose)
    {
        if (!file.IsUsableAs(purpose))
        {
            throw new UnprocessableEntityException(ErrorMessages.CleanFileRequired);
        }
    }

    public static DocumentKind ParseKind(string? kind)
    {
        return TryParseExact<DocumentKind>(kind, out var parsed) ? parsed : throw new BadRequestException();
    }

    /// <summary>
    /// Reads a value the way it is written in the API and in the database: by its exact name. Numbers and names in
    /// another letter case are not accepted.
    /// </summary>
    public static bool TryParseExact<TEnum>(string? value, out TEnum parsed)
        where TEnum : struct, Enum
    {
        return Enum.TryParse(value, out parsed) && parsed.ToString() == value;
    }
}
