using SmartVenue.Business.DTOs.Subscriptions;

namespace SmartVenue.Business.Interfaces.Subscriptions
{
    /// <summary>One set of names only: the V2 reference names (no duplicate aliases).</summary>
    public interface ISubscriptionService
    {
        Task<SubscriptionPlanDto> CreateSubscriptionPlanAsync(CreateSubscriptionPlanDto dto);
        Task<SubscriptionPlanDto?> UpdateSubscriptionPlanAsync(int planId, UpdateSubscriptionPlanDto dto);
        Task<bool> DeactivatePlanAsync(int planId);
        Task<List<SubscriptionPlanDto>> GetSubscriptionPlansAsync(int venueId);

        Task<SubscriptionDto> SubscribeCustomerAsync(CreateSubscriptionDto dto);
        Task<List<SubscriptionDto>> GetCustomerSubscriptionsAsync();
        Task<SubscriptionDto?> GetMySubscriptionByIdAsync(int subscriptionId);
        Task<bool> CancelSubscriptionAsync(int subscriptionId);

        Task<bool> ValidateSubscriptionAsync(int subscriptionId, int venueId);
        Task<bool> ConsumeSubscriptionUseAsync(int subscriptionId, int venueId);
    }
}
