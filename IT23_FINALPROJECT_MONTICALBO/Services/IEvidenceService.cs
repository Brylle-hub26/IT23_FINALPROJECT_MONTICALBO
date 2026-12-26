using System.IO;
using System.Threading.Tasks;
using IT23_FINALPROJECT_MONTICALBO.Models;
using Microsoft.AspNetCore.Http;

namespace IT23_FINALPROJECT_MONTICALBO.Services
{
    public interface IEvidenceService
    {
        Task<(bool Success, string Message, EvidenceFile? Evidence)> UploadEvidenceAsync(int caseId, IFormFile file, string uploadedById, string? description);
        Task<EvidenceFile?> GetEvidenceByIdAsync(int evidenceId);
        Task<(Stream FileStream, string ContentType, string DownloadFileName)?> GetEvidenceDownloadAsync(int evidenceId);
        Task<(bool Success, string Message)> DeleteEvidenceAsync(int evidenceId, string userId);
    }
}
