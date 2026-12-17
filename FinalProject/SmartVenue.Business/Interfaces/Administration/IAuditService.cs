using SmartVenue.Business.DTOs.Administration;
using SmartVenue.Business.DTOs.Common;
using System;
using System.Collections.Generic;
using System.Text;

namespace SmartVenue.Business.Interfaces.Administration
{
    public interface IAuditService
    {
        /// <summary>
        /// Appends one row to AuditLog. Uses the same scoped DbContext as the caller, so when called inside a
        /// transaction the log row commits or rolls back together with the operation it describes.
        /// Call it only for the operations listed in AuditActions.
        /// </summary>
        Task CreateAuditLogAsync(CreateAuditLogDto dto, CancellationToken ct = default);

        Task<PagedResultDto<AuditLogDto>> GetAuditLogsAsync(AuditLogFilterDto filter, CancellationToken ct = default);
    }
}
