namespace Pero.Application.Common.Models;

/// <summary>
/// Резултат от операция: или стойност, или грешка с код.
/// Грешната парола не е изключение, а очакван резултат — затова не се хвърля.
/// </summary>
public class Result<T>
{
    private Result(bool succeeded, T? value, string? code, string? error)
    {
        Succeeded = succeeded;
        Value = value;
        Code = code;
        Error = error;
    }

    public bool Succeeded { get; }

    public T? Value { get; }

    public string? Code { get; }

    public string? Error { get; }

    public static Result<T> Success(T value) => new(true, value, null, null);

    public static Result<T> Failure(string code, string error) => new(false, default, code, error);
}