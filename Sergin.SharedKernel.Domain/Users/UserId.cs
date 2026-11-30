namespace Sergin.SharedKernel.Domain.Users;

public sealed record UserId(Guid Value) : IValueObject<Guid>;
