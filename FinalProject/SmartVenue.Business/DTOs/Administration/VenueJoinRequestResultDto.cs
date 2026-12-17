using System;
using System.Collections.Generic;
using System.Text;

namespace SmartVenue.Business.DTOs.Administration
{
    public class VenueJoinRequestResultDto
    {
        public bool Succeeded { get; init; }
        public VenueJoinRequestDto? Request { get; init; }
        public IReadOnlyList<string> Errors { get; init; } = Array.Empty<string>();

        public static VenueJoinRequestResultDto Success(VenueJoinRequestDto? request)
            => new() { Succeeded = true, Request = request };

        public static VenueJoinRequestResultDto Failure(params string[] errors)
            => new() { Succeeded = false, Errors = errors };

        public static VenueJoinRequestResultDto Failure(IEnumerable<string> errors)
            => new() { Succeeded = false, Errors = errors.ToList() };
    }
}
