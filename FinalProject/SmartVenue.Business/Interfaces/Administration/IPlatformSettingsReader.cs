namespace SmartVenue.Business.Interfaces.Administration
{

    public interface IPlatformSettingsReader
    {
        Task<int> GetIntAsync(string key, int defaultValue, CancellationToken ct = default);
    }
}
