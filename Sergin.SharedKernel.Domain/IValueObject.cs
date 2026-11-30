namespace Sergin.SharedKernel.Domain;

/// <summary>
/// Marks a type as a domain value object: it has no identity, it is immutable, and two instances holding the same
/// values are equal. Declare one as a <c>sealed record</c>, which gives value equality for free. A value object that
/// wraps a single value implements <see cref="IValueObject{TValue}"/> instead; one made of several values (a
/// <c>ValidityPeriod</c>) implements this marker alone.
/// </summary>
public interface IValueObject;

/// <summary>
/// A value object wrapping one primitive <see cref="Value"/> — a strongly typed id (<c>UserId(Guid Value)</c>) or a
/// constrained primitive (<c>DeviceId(string Value)</c>). The wrapped value is what a value converter stores.
/// </summary>
/// <typeparam name="TValue">The wrapped primitive's type.</typeparam>
public interface IValueObject<out TValue> : IValueObject
{
    TValue Value { get; }
}
