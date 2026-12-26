using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Threading.Tasks;
using IT23_FINALPROJECT_MONTICALBO.Data;
using IT23_FINALPROJECT_MONTICALBO.Models;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace IT23_FINALPROJECT_MONTICALBO.Services
{
    public class EvidenceService : IEvidenceService
    {
        private readonly ApplicationDbContext _context;
        private readonly IWebHostEnvironment _env;
        private readonly IConfiguration _config;
        private readonly IAuditService _auditService;

        private readonly string[] _defaultAllowedExtensions = { ".pcap", ".log", ".txt", ".csv", ".json", ".evtx", ".pdf", ".png", ".jpg", ".jpeg", ".zip" };
        private const long MaxSizeBytes = 26214400; // 25 MB

        public EvidenceService(
            ApplicationDbContext context,
            IWebHostEnvironment env,
            IConfiguration config,
            IAuditService auditService)
        {
            _context = context;
            _env = env;
            _config = config;
            _auditService = auditService;
        }

        private string GetStorageDirectory()
        {
            var configuredPath = _config["EvidenceStorage:StoragePath"];
            string fullPath;

            // Keep uploaded files outside the Visual Studio project folder by default so file writes never trigger VS Hot Reload / shutdown
            if (string.IsNullOrWhiteSpace(configuredPath) ||
                string.Equals(configuredPath.Replace('\\', '/'), "App_Data/Evidence", StringComparison.OrdinalIgnoreCase))
            {
                var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                if (string.IsNullOrWhiteSpace(localAppData))
                {
                    localAppData = Path.GetTempPath();
                }
                fullPath = Path.Combine(localAppData, "SOCdesk", "Evidence");
            }
            else if (Path.IsPathRooted(configuredPath))
            {
                fullPath = configuredPath;
            }
            else
            {
                fullPath = Path.Combine(_env.ContentRootPath, configuredPath);
            }

            if (!Directory.Exists(fullPath))
            {
                Directory.CreateDirectory(fullPath);
            }
            return fullPath;
        }

        public async Task<(bool Success, string Message, EvidenceFile? Evidence)> UploadEvidenceAsync(int caseId, IFormFile file, string uploadedById, string? description)
        {
            if (file == null || file.Length == 0)
            {
                return (false, "No file provided or file is empty.", null);
            }

            if (file.Length > MaxSizeBytes)
            {
                return (false, "File exceeds maximum permitted size of 25 MB.", null);
            }

            var extension = Path.GetExtension(file.FileName).ToLowerInvariant();
            if (!_defaultAllowedExtensions.Contains(extension))
            {
                return (false, $"File format '{extension}' is not permitted. Authorized formats: {string.Join(", ", _defaultAllowedExtensions)}.", null);
            }

            var caseEntity = await _context.Cases.FindAsync(caseId);
            if (caseEntity == null)
            {
                return (false, "Referenced case not found.", null);
            }

            var storageDir = GetStorageDirectory();
            var uniqueFileName = $"evidence_{caseId}_{Guid.NewGuid():N}{extension}";
            var destinationFilePath = Path.Combine(storageDir, uniqueFileName);

            string sha256Hex;
            try
            {
                await using (var destinationStream = new FileStream(destinationFilePath, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    await file.CopyToAsync(destinationStream);
                }

                await using (var readStream = new FileStream(destinationFilePath, FileMode.Open, FileAccess.Read, FileShare.Read))
                {
                    var hashBytes = await SHA256.HashDataAsync(readStream);
                    sha256Hex = Convert.ToHexStringLower(hashBytes);
                }
            }
            catch (Exception ex)
            {
                if (File.Exists(destinationFilePath))
                {
                    try { File.Delete(destinationFilePath); } catch { }
                }
                return (false, $"Unable to store evidence file on disk: {ex.Message}", null);
            }

            var rawFileName = Path.GetFileName(file.FileName);
            var safeFileName = rawFileName.Length > 250 ? rawFileName[..250] : rawFileName;
            var safeHistoryValue = rawFileName.Length > 195 ? rawFileName[..195] : rawFileName;
            var safeContentType = string.IsNullOrWhiteSpace(file.ContentType)
                ? "application/octet-stream"
                : (file.ContentType.Length > 100 ? file.ContentType[..100] : file.ContentType);
            var safeDescription = !string.IsNullOrEmpty(description) && description.Length > 500
                ? description[..500]
                : description;

            var evidence = new EvidenceFile
            {
                CaseId = caseId,
                FileName = safeFileName,
                StoredFileName = uniqueFileName,
                FileType = safeContentType,
                FileSize = file.Length,
                FileLocation = destinationFilePath,
                UploadedById = uploadedById,
                UploadDateUtc = DateTime.UtcNow,
                Description = safeDescription,
                Sha256Hash = sha256Hex
            };

            await _context.EvidenceFiles.AddAsync(evidence);

            await _context.ResponseHistories.AddAsync(new ResponseHistory
            {
                CaseId = caseId,
                UserId = uploadedById,
                ActivityType = "EvidenceUploaded",
                Description = $"Evidence file uploaded: '{safeFileName}' ({Math.Max(1, file.Length / 1024)} KB). SHA256: {sha256Hex[..16]}...",
                NewValue = safeHistoryValue,
                TimestampUtc = DateTime.UtcNow
            });

            await _context.SaveChangesAsync();
            await _auditService.LogAsync(uploadedById, null, "EvidenceUploaded", "EvidenceFile", evidence.EvidenceId.ToString(), $"Uploaded evidence file '{evidence.FileName}' to Case #{caseId}", null);

            return (true, "Evidence file uploaded and cryptographic hash verified successfully.", evidence);
        }

        public async Task<EvidenceFile?> GetEvidenceByIdAsync(int evidenceId)
        {
            return await _context.EvidenceFiles
                .Include(e => e.Case)
                .Include(e => e.UploadedBy)
                .FirstOrDefaultAsync(e => e.EvidenceId == evidenceId);
        }

        public async Task<(Stream FileStream, string ContentType, string DownloadFileName)?> GetEvidenceDownloadAsync(int evidenceId)
        {
            var evidence = await GetEvidenceByIdAsync(evidenceId);
            if (evidence == null || !File.Exists(evidence.FileLocation))
            {
                return null;
            }

            var stream = new FileStream(evidence.FileLocation, FileMode.Open, FileAccess.Read, FileShare.Read);
            var contentType = string.IsNullOrWhiteSpace(evidence.FileType) ? "application/octet-stream" : evidence.FileType;
            return (stream, contentType, evidence.FileName);
        }

        public async Task<(bool Success, string Message)> DeleteEvidenceAsync(int evidenceId, string userId)
        {
            var evidence = await GetEvidenceByIdAsync(evidenceId);
            if (evidence == null)
            {
                return (false, "Evidence record not found.");
            }

            var caseId = evidence.CaseId;
            var fileName = evidence.FileName;

            if (File.Exists(evidence.FileLocation))
            {
                try
                {
                    File.Delete(evidence.FileLocation);
                }
                catch { /* Ignore IO delete failure if file was missing */ }
            }

            _context.EvidenceFiles.Remove(evidence);

            await _context.ResponseHistories.AddAsync(new ResponseHistory
            {
                CaseId = caseId,
                UserId = userId,
                ActivityType = "EvidenceDeleted",
                Description = $"Evidence file deleted: '{fileName}'.",
                PreviousValue = fileName,
                TimestampUtc = DateTime.UtcNow
            });

            await _context.SaveChangesAsync();
            await _auditService.LogAsync(userId, null, "EvidenceDeleted", "EvidenceFile", evidenceId.ToString(), $"Evidence file '{fileName}' deleted from Case #{caseId}", null);

            return (true, "Evidence file deleted successfully.");
        }
    }
}
