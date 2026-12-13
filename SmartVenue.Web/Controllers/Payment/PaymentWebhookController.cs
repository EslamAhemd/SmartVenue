using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SmartVenue.Business.Interfaces.Payments;

namespace SmartVenue.Web.Controllers.Payment
{
    [AllowAnonymous]
    [IgnoreAntiforgeryToken]
    [Route("PaymentWebhook")]
    public sealed class PaymentWebhookController : ControllerBase
    {
        private readonly IPaymentService _paymentService;
        private readonly ILogger<PaymentWebhookController> _logger;

        public PaymentWebhookController(
            IPaymentService paymentService,
            ILogger<PaymentWebhookController> logger)
        {
            _paymentService = paymentService;
            _logger = logger;
        }

        [HttpPost("Paymob")]
        [Consumes("application/json")]
        public async Task<IActionResult> Paymob([FromBody] JsonElement payload)
        {
            var signature = Request.Headers["hmac"].FirstOrDefault()
                            ?? Request.Query["hmac"].FirstOrDefault()
                            ?? string.Empty;
            try
            {
                var accepted = await _paymentService.HandleGatewayWebhookAsync(payload, signature);
                return accepted ? Ok() : Unauthorized();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to process Paymob callback.");
                return StatusCode(StatusCodes.Status500InternalServerError);
            }
        }
    }
}
