namespace SmartVenue.Business.DTOs.Payments
{
    /// <summary>Revenue totals for one daily or monthly period.</summary>
    public class RevenueSeriesDto
    {
        public DateTime PeriodStartUtc { get; set; }

        public decimal TotalRevenue { get; set; }

        public int TotalPaidTransactions { get; set; }
    }
}