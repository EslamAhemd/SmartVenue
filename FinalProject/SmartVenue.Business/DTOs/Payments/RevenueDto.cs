namespace SmartVenue.Business.DTOs.Payments
{
    public class RevenueDto
    {
        public int VenueId { get; set; }

        public decimal TotalRevenue { get; set; }

        public int TotalPaidTransactions { get; set; }

        public decimal CashRevenue { get; set; }

        public decimal SimulatedRevenue { get; set; }
    }
}