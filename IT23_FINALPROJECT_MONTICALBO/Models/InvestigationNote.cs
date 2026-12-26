using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using IT23_FINALPROJECT_MONTICALBO.Models.Enums;

namespace IT23_FINALPROJECT_MONTICALBO.Models
{
    public class InvestigationNote
    {
        [Key]
        public int NoteId { get; set; }

        [Required]
        public int CaseId { get; set; }

        [ForeignKey("CaseId")]
        public virtual Case? Case { get; set; }

        [Required]
        public string AuthorId { get; set; } = string.Empty;

        [ForeignKey("AuthorId")]
        public virtual ApplicationUser? Author { get; set; }

        [Required]
        public string Content { get; set; } = string.Empty;

        public IncidentPhaseType Phase { get; set; } = IncidentPhaseType.Triage;

        public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

        public bool IsInternalOnly { get; set; } = false;
    }
}
