namespace SmartVenue.Business.DTOs.Administration
{
    public sealed class ChartSeriesDto
    {
        public string Name { get; set; } = string.Empty;
        public List<string> Labels { get; set; } = new();
        public List<decimal> Values { get; set; } = new();
    }
}
