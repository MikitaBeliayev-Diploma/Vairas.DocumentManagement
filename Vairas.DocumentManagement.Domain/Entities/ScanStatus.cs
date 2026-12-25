namespace Vairas.DocumentManagement.Domain.Entities;

/// <summary>The verdict of the malware scanner. A file is usable only when it is clean.</summary>
public enum ScanStatus
{
    Pending,
    Clean,
    Rejected,
}
