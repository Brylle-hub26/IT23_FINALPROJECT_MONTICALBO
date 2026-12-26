using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http;

namespace IT23_FINALPROJECT_MONTICALBO.ViewModels
{
    public class UploadEvidenceViewModel
    {
        [Required]
        public int CaseId { get; set; }

        public string CaseNumber { get; set; } = string.Empty;

        [Required(ErrorMessage = "Please select an evidence file to upload.")]
        public IFormFile File { get; set; } = null!;

        [MaxLength(500)]
        [Display(Name = "Evidence Description / Custody Notes")]
        public string? Description { get; set; }
    }
}
