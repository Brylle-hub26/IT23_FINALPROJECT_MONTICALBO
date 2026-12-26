using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using IT23_FINALPROJECT_MONTICALBO.Models.Enums;

namespace IT23_FINALPROJECT_MONTICALBO.Models
{
    public class IncidentPhase
    {
        [Key]
        public int PhaseId { get; set; }

        [Required]
        public int CaseId { get; set; }

        [ForeignKey("CaseId")]
        public virtual Case? Case { get; set; }

        [Required]
        public IncidentPhaseType PhaseName { get; set; }

        public int PhaseOrder { get; set; } // 1: Triage, 2: Containment, 3: Eradication, 4: Recovery, 5: Closure

        [Required]
        public PhaseStatus Status { get; set; } = PhaseStatus.Pending;

        public string? AssignedUserId { get; set; }

        [ForeignKey("AssignedUserId")]
        public virtual ApplicationUser? AssignedUser { get; set; }

        public DateTime? StartDateUtc { get; set; }

        public DateTime? CompletionDateUtc { get; set; }

        public string? Notes { get; set; }

        public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
    }
}
