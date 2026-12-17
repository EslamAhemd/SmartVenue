using System;
using System.Collections.Generic;
using System.Text;

namespace SmartVenue.Business.DTOs.Common
{
    public class OperationResultDto
    {
        public bool Succeeded { get; init; }
        public bool NotFound { get; init; }
        public IReadOnlyList<string> Errors { get; init; } = Array.Empty<string>();

        public static OperationResultDto Success() => new() { Succeeded = true };
        public static OperationResultDto Failure(params string[] errors) => new() { Errors = errors };
        public static OperationResultDto Missing(string message) => new() { NotFound = true, Errors = new[] { message } };
    }

    public sealed class OperationResultDto<T> : OperationResultDto
    {
        public T? Value { get; init; }

        public static OperationResultDto<T> Success(T value) => new() { Succeeded = true, Value = value };
        public new static OperationResultDto<T> Failure(params string[] errors) => new() { Errors = errors };
        public new static OperationResultDto<T> Missing(string message) => new() { NotFound = true, Errors = new[] { message } };
    }
}
