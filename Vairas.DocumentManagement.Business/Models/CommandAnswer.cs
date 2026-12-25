namespace Vairas.DocumentManagement.Business.Models;

/// <summary>The answer of a command, and whether it is the saved answer of an earlier run of the same command.</summary>
public sealed record CommandAnswer<T>(T Value, bool Replayed);
