using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using SmartVenue.Business.DTOs.Administration;
using SmartVenue.Business.DTOs.Common;
using SmartVenue.Business.Entities.Administration;
using SmartVenue.Business.Interfaces;
using SmartVenue.Business.Interfaces.Administration;
using System;
using System.Collections.Generic;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace SmartVenue.Business.Services.Administration
{
    public sealed class AuditService : IAuditService
    {
        private const int MaxPageSize = 100;

        private static readonly JsonSerializerOptions Json = new()
        {
            ReferenceHandler = ReferenceHandler.IgnoreCycles,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
        };

        private readonly IAppDbContext _db;
        private readonly ICurrentUserService _currentUser;
        private readonly IHttpContextAccessor _http;

        public AuditService(IAppDbContext db, ICurrentUserService currentUser, IHttpContextAccessor http)
        {
            _db = db;
            _currentUser = currentUser;
            _http = http;
        }

        public async Task CreateAuditLogAsync(CreateAuditLogDto dto, CancellationToken ct = default)
        {
            if (string.IsNullOrWhiteSpace(dto.Action) || string.IsNullOrWhiteSpace(dto.EntityType))
                throw new ArgumentException("Audit log needs an Action and an EntityType.", nameof(dto));

            var log = new AuditLog
            {
                ActorUserId = dto.ActorUserId ?? _currentUser.UserId,
                Action = Trim(dto.Action, 100)!,
                EntityType = Trim(dto.EntityType, 100)!,
                EntityId = Trim(dto.EntityId, 100),
                VenueId = dto.VenueId,
                OldValues = dto.OldValues is null ? null : JsonSerializer.Serialize(dto.OldValues, Json),
                NewValues = dto.NewValues is null ? null : JsonSerializer.Serialize(dto.NewValues, Json),
                IpAddress = _http.HttpContext?.Connection.RemoteIpAddress?.ToString(),
                CreatedAt = DateTime.UtcNow
            };

            _db.AuditLogs.Add(log);
            await _db.SaveChangesAsync(ct);
        }

        public async Task<PagedResultDto<AuditLogDto>> GetAuditLogsAsync(AuditLogFilterDto filter, CancellationToken ct = default)
        {
            var page = Math.Max(1, filter.Page);
            var pageSize = Math.Clamp(filter.PageSize, 1, MaxPageSize);

            var query = _db.AuditLogs.AsNoTracking().AsQueryable();

            if (filter.ActorUserId.HasValue) query = query.Where(a => a.ActorUserId == filter.ActorUserId);
            if (!string.IsNullOrWhiteSpace(filter.Action)) query = query.Where(a => a.Action == filter.Action);
            if (!string.IsNullOrWhiteSpace(filter.EntityType)) query = query.Where(a => a.EntityType == filter.EntityType);
            if (!string.IsNullOrWhiteSpace(filter.EntityId)) query = query.Where(a => a.EntityId == filter.EntityId);
            if (filter.VenueId.HasValue) query = query.Where(a => a.VenueId == filter.VenueId);
            if (filter.From.HasValue) query = query.Where(a => a.CreatedAt >= filter.From.Value);
            if (filter.To.HasValue) query = query.Where(a => a.CreatedAt <= filter.To.Value);

            var total = await query.CountAsync(ct);

            var items = await query
                .OrderByDescending(a => a.CreatedAt).ThenByDescending(a => a.Id)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .Select(a => new AuditLogDto
                {
                    Id = a.Id,
                    ActorUserId = a.ActorUserId,
                    ActorName = _db.ApplicationUsers
                        .Where(u => u.Id == a.ActorUserId)
                        .Select(u => u.FullName)
                        .FirstOrDefault(),
                    Action = a.Action,
                    EntityType = a.EntityType,
                    EntityId = a.EntityId,
                    VenueId = a.VenueId,
                    OldValues = a.OldValues,
                    NewValues = a.NewValues,
                    IpAddress = a.IpAddress,
                    CreatedAt = a.CreatedAt
                })
                .ToListAsync(ct);

            return new PagedResultDto<AuditLogDto>
            {
                Items = items,
                TotalCount = total,
                Page = page,
                PageSize = pageSize
            };
        }

        private static string? Trim(string? value, int max)
            => value is null ? null : (value.Length <= max ? value : value[..max]);
    }
}
