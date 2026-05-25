namespace UrlShortener.Domain.Exceptions;

public sealed class AliasConflictException(string alias)
    : Exception($"The alias '{alias}' is already taken.");
