using Microsoft.AspNetCore.Mvc;
using SmartVenue.Business.DTOs.Common;

namespace SmartVenue.Web.Controllers.Administration
{
    /// <summary>Shared helpers for the Administration API controllers.</summary>
    public abstract class AdminControllerBase : ControllerBase
    {
        protected IActionResult ToResult<T>(OperationResultDto<T> result)
        {
            if (result.Succeeded) return Ok(result.Value);
            return Failed(result);
        }

        protected IActionResult ToResult(OperationResultDto result)
        {
            if (result.Succeeded) return NoContent();
            return Failed(result);
        }

        private IActionResult Failed(OperationResultDto result)
            => result.NotFound
                ? NotFound(new { errors = result.Errors })
                : BadRequest(new { errors = result.Errors });

        /// <summary>A method that waits for another member's interface answers 501 instead of crashing.</summary>
        protected async Task<IActionResult> NotReadyAsync(Func<Task<IActionResult>> action)
        {
            try { return await action(); }
            catch (NotImplementedException ex)
            {
                return StatusCode(StatusCodes.Status501NotImplemented, new { errors = new[] { ex.Message } });
            }
        }
    }
}
