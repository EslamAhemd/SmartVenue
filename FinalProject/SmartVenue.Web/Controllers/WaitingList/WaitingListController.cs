using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SmartVenue.Business.DTOs.WaitingList;
using SmartVenue.Business.Interfaces.WaitingList;

namespace SmartVenue.Web.Controllers.CustomerServices
{
    [Authorize]
    public class WaitingListController : Controller
    {
        private readonly IWaitingListService _waitingList;

        public WaitingListController(IWaitingListService waitingList)
        {
            _waitingList = waitingList;
        }

        // GET: WaitingList
        [HttpGet]
        public async Task<IActionResult> Index()
        {
            var entries = await _waitingList.GetWaitingListAsync();
            return View(entries);
        }

        // GET: WaitingList/Join?sessionOccurrenceId=5
        [HttpGet]
        public IActionResult Join(int sessionOccurrenceId)
        {
            return View(new JoinWaitingListDto
            {
                SessionOccurrenceId = sessionOccurrenceId,
                PartySize = 1
            });
        }

        // POST: WaitingList/Join
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Join(JoinWaitingListDto dto)
        {
            try
            {
                await _waitingList.JoinWaitingListAsync(dto);
                TempData["Success"] = "You joined the waiting list.";
                return RedirectToAction(nameof(Index));
            }
            catch (UnauthorizedAccessException)
            {
                return Forbid();
            }
            catch (Exception ex)
            {
                ModelState.AddModelError(string.Empty, ex.Message);
                return View(dto);
            }
        }

        // POST: WaitingList/Leave/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Leave(int id)
        {
            try
            {
                var ok = await _waitingList.LeaveWaitingListAsync(id);

                if (!ok)
                    return NotFound();

                TempData["Success"] = "You left the waiting list.";
            }
            catch (UnauthorizedAccessException)
            {
                return Forbid();
            }
            catch (Exception ex)
            {
                TempData["Error"] = ex.Message;
            }

            return RedirectToAction(nameof(Index));
        }

        // POST: WaitingList/Accept/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Accept(int id)
        {
            try
            {
                await _waitingList.AcceptWaitingListOfferAsync(id);
                TempData["Success"] = "Offer accepted.";
            }
            catch (UnauthorizedAccessException)
            {
                return Forbid();
            }
            catch (Exception ex)
            {
                TempData["Error"] = ex.Message;
            }

            return RedirectToAction(nameof(Index));
        }
    }
}