namespace UrlShortener.Domain.Exceptions;

// ---------------------------------------------------------------------------
// AliasConflictException is thrown by the repository when a user-chosen alias
// violates the unique constraint on the ShortCode column.
//
// Why throw here instead of doing a pre-check SELECT?
//   A SELECT-then-INSERT pattern has a race condition: two concurrent requests
//   could both find the alias free and then both attempt the INSERT. The DB
//   unique constraint is the true enforcement point. We let the DB enforce it
//   and translate the constraint violation into this domain exception.
//
// GlobalExceptionMiddleware maps this → HTTP 409 Conflict.
// ---------------------------------------------------------------------------
public sealed class AliasConflictException(string alias)
    : Exception($"The alias '{alias}' is already taken.");
