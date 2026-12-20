namespace QimErp.Shared.Common.ExceptionHandlers;

/// <summary>Deliberately not a <see cref="DomainException"/>: validation helpers swallow those.</summary>
public sealed class AppSettingScopeViolationException(string message) : Exception(message);
