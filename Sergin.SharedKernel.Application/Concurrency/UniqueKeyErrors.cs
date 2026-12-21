namespace Sergin.SharedKernel.Application.Concurrency;

/// <summary>
/// The error a duplicate save answers: a Conflict, shown with one generic text (common.errors.unique-key-taken). It never
/// names the index or the value.
/// </summary>
public static class UniqueKeyErrors
{
    public const string TakenCode = "General.UniqueKeyTaken";

    public static Error Taken { get; } = Error.Conflict(
        TakenCode,
        "Someone saved the same value meanwhile. Reload and try again.");

    public static bool IsTaken(Error error) => error.Type == ErrorType.Conflict && error.Code == TakenCode;
}
