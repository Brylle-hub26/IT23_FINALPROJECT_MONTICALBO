using System.Threading.Tasks;
using IT23_FINALPROJECT_MONTICALBO.Data;
using IT23_FINALPROJECT_MONTICALBO.Models;
using IT23_FINALPROJECT_MONTICALBO.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace IT23_FINALPROJECT_MONTICALBO.Controllers
{
    [Authorize]
    public class EvidenceController : Controller
    {
        private readonly IEvidenceService _evidenceService;
        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;

        public EvidenceController(
            IEvidenceService evidenceService,
            ApplicationDbContext context,
            UserManager<ApplicationUser> userManager)
        {
            _evidenceService = evidenceService;
            _context = context;
            _userManager = userManager;
        }

        [HttpGet]
        public IActionResult Upload(int? caseId)
        {
            if (caseId.HasValue)
            {
                return RedirectToAction("Details", "Cases", new { id = caseId.Value });
            }
            return RedirectToAction("Index", "Cases");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [RequestSizeLimit(30 * 1024 * 1024)]
        [RequestFormLimits(MultipartBodyLengthLimit = 30 * 1024 * 1024)]
        public async Task<IActionResult> Upload(int caseId, IFormFile? file, string? description)
        {
            try
            {
                var caseEntity = await _context.Cases.FindAsync(caseId);
                if (caseEntity == null)
                {
                    TempData["ErrorMessage"] = "Case not found.";
                    return RedirectToAction("Index", "Cases");
                }

                var currentUserId = _userManager.GetUserId(User) ?? "";
                var isAssigned = caseEntity.AssignedAnalystId == currentUserId;
                var isLead = User.IsInRole("Administrator") || User.IsInRole("System Administrator");

                if (!isAssigned && !isLead)
                {
                    TempData["ErrorMessage"] = "Unauthorized: Only the assigned analyst or SOC Lead may upload evidence.";
                    return RedirectToAction("Details", "Cases", new { id = caseId });
                }

                var result = await _evidenceService.UploadEvidenceAsync(caseId, file!, currentUserId, description);
                if (result.Success)
                {
                    TempData["SuccessMessage"] = result.Message;
                }
                else
                {
                    TempData["ErrorMessage"] = result.Message;
                }
            }
            catch (System.Exception ex)
            {
                TempData["ErrorMessage"] = $"Failed to upload evidence file: {ex.Message}";
            }

            return RedirectToAction("Details", "Cases", new { id = caseId });
        }

        [HttpGet]
        public async Task<IActionResult> Download(int id)
        {
            var evidence = await _evidenceService.GetEvidenceByIdAsync(id);
            if (evidence == null)
            {
                TempData["ErrorMessage"] = "Evidence file record not found.";
                return RedirectToAction("Index", "Cases");
            }

            var currentUserId = _userManager.GetUserId(User);
            var isAssigned = evidence.Case?.AssignedAnalystId == currentUserId;
            var isLeadOrOfficer = User.IsInRole("Administrator") || User.IsInRole("System Administrator") || User.IsInRole("IT Security Officer");

            if (!isAssigned && !isLeadOrOfficer)
            {
                TempData["ErrorMessage"] = "Access Denied: You are not authorized to download this digital evidence.";
                return RedirectToAction("Details", "Cases", new { id = evidence.CaseId });
            }

            var fileData = await _evidenceService.GetEvidenceDownloadAsync(id);
            if (!fileData.HasValue)
            {
                TempData["ErrorMessage"] = "Evidence physical file not found on storage server.";
                return RedirectToAction("Details", "Cases", new { id = evidence.CaseId });
            }

            return File(fileData.Value.FileStream, fileData.Value.ContentType, fileData.Value.DownloadFileName);
        }

        [HttpPost]
        [Authorize(Roles = "Administrator,System Administrator")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id)
        {
            var evidence = await _evidenceService.GetEvidenceByIdAsync(id);
            if (evidence == null)
            {
                TempData["ErrorMessage"] = "Evidence record not found.";
                return RedirectToAction("Index", "Cases");
            }

            var caseId = evidence.CaseId;
            var currentUserId = _userManager.GetUserId(User) ?? "";
            var result = await _evidenceService.DeleteEvidenceAsync(id, currentUserId);

            if (result.Success)
            {
                TempData["SuccessMessage"] = result.Message;
            }
            else
            {
                TempData["ErrorMessage"] = result.Message;
            }

            return RedirectToAction("Details", "Cases", new { id = caseId });
        }
    }
}
