
namespace SmartVenue.Business.DTOs.Subscriptions
{
    public class SubscriptionPlanDto
    {
        public int Id { get; set; }

        public int VenueId { get; set; }

        public int? VenueOfferingId { get; set; }

        public string Name { get; set; } = string.Empty;

        public string? Description { get; set; }

        // Monthly = 0, VisitPack = 1
        public int PlanType { get; set; }

        public int? DurationDays { get; set; }

        public int? TotalUses { get; set; }

        public decimal Price { get; set; }

        public bool IsActive { get; set; }
    }
}
