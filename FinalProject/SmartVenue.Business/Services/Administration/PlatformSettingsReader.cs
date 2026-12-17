using System.Globalization;
using Microsoft.EntityFrameworkCore;
using SmartVenue.Business.Interfaces;
using SmartVenue.Business.Interfaces.Administration;

namespace SmartVenue.Business.Services.Administration
{
    public sealed class PlatformSettingsReader : IPlatformSettingsReader
    {
        private readonly IAppDbContext _db;

        public PlatformSettingsReader(IAppDbContext db)
        {
            _db = db;
        }

        public async Task<int> GetIntAsync(string key, int defaultValue, CancellationToken ct = default)
        {
            var raw = await _db.PlatformSettings
                .AsNoTracking()
                .Where(s => s.Key == key)
                .Select(s => s.Value)
                .FirstOrDefaultAsync(ct);

            return int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value)
                ? value
                : defaultValue;
        }
    }
}
