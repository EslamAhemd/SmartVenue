using System;
using System.Collections.Generic;
using System.Text;

namespace SmartVenue.Business.DTOs.Identity
{
    public class AuthResultDto
    {
        public bool Succeeded { get; init; }
        public UserDto? User { get; init; }
        public IReadOnlyList<string> Errors { get; init; } = Array.Empty<string>();

        public static AuthResultDto Success(UserDto? user = null)
            => new() { Succeeded = true, User = user };

        public static AuthResultDto Failure(params string[] errors)
            => new() { Succeeded = false, Errors = errors };

        public static AuthResultDto Failure(IEnumerable<string> errors)
            => new() { Succeeded = false, Errors = errors.ToList() };
    }
}
