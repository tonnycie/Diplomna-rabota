namespace Pero.Application.Common.Exceptions;

/// <summary>Търсеното го няма. Превръща се в 404.</summary>
public class NotFoundException : Exception
{
    public NotFoundException(string message) : base(message)
    {
    }

    public NotFoundException(string what, object key)
        : base($"{what} с идентификатор {key} не беше намерен.")
    {
    }
}

/// <summary>Действието противоречи на текущото състояние. Превръща се в 409.</summary>
public class ConflictException : Exception
{
    public ConflictException(string message) : base(message)
    {
    }
}

/// <summary>Потребителят е влязъл, но не му е позволено. Превръща се в 403.</summary>
public class ForbiddenException : Exception
{
    public ForbiddenException(string message = "Няма достъп до този ресурс.") : base(message)
    {
    }
}

/// <summary>Данните не минават правилата. Превръща се в 400 със списък по поле.</summary>
public class ValidationException : Exception
{
    public ValidationException(IDictionary<string, string[]> errors)
        : base("Данните не са валидни.")
    {
        Errors = errors;
    }

    public IDictionary<string, string[]> Errors { get; }
}