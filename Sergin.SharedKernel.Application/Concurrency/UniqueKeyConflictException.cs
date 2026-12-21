namespace Sergin.SharedKernel.Application.Concurrency;

/// <summary>
/// A save hit a unique index: someone saved the same value meanwhile, after the validator's lookup passed. Thrown by
/// SerginDbContext in place of EF's DbUpdateException over Postgres' unique violation (23505), so the Application layer can
/// catch it without referencing EF or Npgsql. <see cref="ConstraintName"/> names the index, for the few callers that
/// expect one particular duplicate; UniqueKeyConflictPipelineBehavior ignores it.
/// </summary>
public sealed class UniqueKeyConflictException : Exception
{
    private const string DefaultMessage = "A save hit a unique index.";

    public UniqueKeyConflictException()
        : base(DefaultMessage)
    {
    }

    public UniqueKeyConflictException(string message)
        : base(message)
    {
    }

    /// <summary>
    /// The one SerginDbContext uses. The string is the index's name, not a message: the message stays generic so a log
    /// line above Debug never carries a constraint name.
    /// </summary>
    public UniqueKeyConflictException(string? constraintName, Exception innerException)
        : base(DefaultMessage, innerException) =>
        ConstraintName = constraintName;

    /// <summary>The unique index or constraint the save hit, as Postgres names it; null when it did not say.</summary>
    public string? ConstraintName { get; }
}
