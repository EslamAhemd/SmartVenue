
using System;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SmartVenue.Business.DTOs.Subscriptions;
using SmartVenue.Business.Interfaces.Subscriptions;

namespace SmartVenue.Web.Controllers.Subscription
{
    [Authorize]
    [Route("Subscription")]
    public class SubscriptionController : Controller
    {
        private readonly ISubscriptionService _subscriptionService;

        public SubscriptionController(
            ISubscriptionService subscriptionService)
        {
            _subscriptionService = subscriptionService;
        }

        [HttpGet("Purchase/{planId:int}")]
        public async Task<IActionResult> Purchase(int planId)
        {
            try
            {
                var subscription =
                    await _subscriptionService.SubscribeCustomerAsync(
                        new CreateSubscriptionDto
                        {
                            PlanId = planId
                        });

                return View(subscription);
            }
            catch (UnauthorizedAccessException)
            {
                return Challenge();
            }
            catch (InvalidOperationException ex)
            {
                TempData["SubscriptionError"] = ex.Message;
                return RedirectToAction("Explore", "VenueDiscovery");
            }
        }
        [HttpGet("MySubscriptions")]
        public async Task<IActionResult> MySubscriptions()
        {
            var subscriptions =
                await _subscriptionService.GetCustomerSubscriptionsAsync();

            return View(subscriptions);
        }

        [HttpPost("Cancel/{subscriptionId:int}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Cancel(int subscriptionId)
        {
            try
            {
                var cancelled = await _subscriptionService.CancelSubscriptionAsync(subscriptionId);
                TempData[cancelled ? "SubscriptionSuccess" : "SubscriptionError"] = cancelled
                    ? "Subscription cancelled. Any refund is handled according to the venue policy and payment method."
                    : "This subscription could not be cancelled.";
            }
            catch (UnauthorizedAccessException)
            {
                return Forbid();
            }
            catch (InvalidOperationException ex)
            {
                TempData["SubscriptionError"] = ex.Message;
            }

            return RedirectToAction(nameof(MySubscriptions));
        }
    }

}
