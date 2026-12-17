using System;
using System.Collections.Generic;
using System.Text;

namespace SmartVenue.Business.Exceptions
{
    public abstract class AppException : Exception
    {
        protected AppException(string message) : base(message) { }
    }

    public sealed class NotFoundException : AppException
    {
        public NotFoundException(string message) : base(message) { }
        public NotFoundException(string entity, object key) : base($"{entity} ({key}) was not found.") { }
    }

    public sealed class ConflictException : AppException
    {
        public ConflictException(string message) : base(message) { }
    }

    /// <summary>Request is valid in shape but violates a business rule (400).</summary>
    public sealed class BusinessRuleException : AppException
    {
        public BusinessRuleException(string message) : base(message) { }
    }

    public sealed class UnauthenticatedException : AppException
    {
        public UnauthenticatedException(string message = "Authentication is required.") : base(message) { }
    }

    public sealed class ForbiddenException : AppException
    {
        public ForbiddenException(string message = "You do not have permission to do this.") : base(message) { }
    }

    public sealed class AppValidationException : AppException
    {
        public IReadOnlyDictionary<string, string[]> Errors { get; }

        public AppValidationException(IReadOnlyDictionary<string, string[]> errors)
            : base("One or more validation errors occurred.") => Errors = errors;

        public AppValidationException(string field, string message)
            : this(new Dictionary<string, string[]> { [field] = new[] { message } }) { }
    }

}
