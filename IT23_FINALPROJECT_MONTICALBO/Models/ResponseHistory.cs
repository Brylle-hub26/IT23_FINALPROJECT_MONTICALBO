using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace IT23_FINALPROJECT_MONTICALBO.Models
{
    public class ResponseHistory
    {
        [Key]
        public int HistoryId { get; set; }

        [Required]
        public int CaseId { get; set; }

        [ForeignKey("CaseId")]
        public virtual Case? Case { get; set; }

        public string? UserId { get; set; }

        [ForeignKey("UserId")]
        public virtual ApplicationUser? User { get; set; }

        [Required]
        [MaxLength(100)]
        public string ActivityType { get; set; } = string.Empty; // e.g. CaseCreated, PhaseAdvanced, NoteAdded, EvidenceUploaded, SlaBreached

        [Required]
        public string Description { get; set; } = string.Empty;

        [MaxLength(200)]
        public string? PreviousValue { get; set; }

        [MaxLength(200)]
        public string? NewValue { get; set; }

        public DateTime TimestampUtc { get; set; } = DateTime.UtcNow;
    }
}
