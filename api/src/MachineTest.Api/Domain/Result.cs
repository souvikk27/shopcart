namespace MachineTest.Api.Domain;

public sealed record ResultError(string Code, string Message);

public sealed class Result<T>
{
    internal Result(T? value, IReadOnlyList<ResultError> errors)
    {
        Value = value;
        Errors = errors;
    }

    public T? Value { get; }
    public IReadOnlyList<ResultError> Errors { get; }
    public bool IsSuccess => Errors.Count == 0;

}

public static class Result
{
    public static Result<T> Success<T>(T value) => new(value, []);
    public static Result<T> Failure<T>(params ResultError[] errors) => new(default, errors);
}
