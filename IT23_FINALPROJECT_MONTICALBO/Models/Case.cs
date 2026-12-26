using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using IT23_FINALPROJECT_MONTICALBO.Models.Enums;

namespace IT23_FINALPROJECT_MONTICALBO.Models
{
    public class Case
    {
        [Key]
        public int CaseId { get; set; }

        [Required]
        [MaxLength(50)]
        public string CaseNumber { get; set; } = string.Empty; // e.g. SOC-2026-0001

        public int? RelatedAlertId { get; set; }

        [ForeignKey("RelatedAlertId")]
        public virtual Alert? RelatedAlert { get; set; }

        [Required]
        [MaxLength(200)]
        public string Title { get; set; } = string.Empty;

        [Required]
        public string Description { get; set; } = string.Empty;

        [Required]
        public AlertCategory Category { get; set; }

        [Required]
        public SeverityLevel Severity { get; set; }

        public string? AssignedAnalystId { get; set; }

        [ForeignKey("AssignedAnalystId")]
        public virtual ApplicationUser? AssignedAnalyst { get; set; }

        [Required]
        public string CreatedById { get; set; } = string.Empty;

        [ForeignKey("CreatedById")]
        public virtual ApplicationUser? CreatedBy { get; set; }

        public DateTime DateCreated { get; set; } = DateTime.UtcNow;

        public DateTime? DateAssigned { get; set; }

        public DateTime? SlaDeadlineUtc { get; set; }

        [Required]
        public IncidentPhaseType CurrentPhase { get; set; } = IncidentPhaseType.Triage;

        [Required]
        public CaseStatus Status { get; set; } = CaseStatus.Open;

        public bool ClosureRequested { get; set; } = false;

        public string? ClosureRequestedNotes { get; set; }

        public DateTime? ClosureRequestedAtUtc { get; set; }

        public string? ClosureApprovedById { get; set; }

        [ForeignKey("ClosureApprovedById")]
        public virtual ApplicationUser? ClosureApprovedBy { get; set; }

        public DateTime? DateClosed { get; set; }

        public bool IsArchived { get; set; } = false;

        public DateTime? DateArchived { get; set; }

        public string? ArchivedById { get; set; }

        [ForeignKey("ArchivedById")]
        public virtual ApplicationUser? ArchivedBy { get; set; }

        // Navigation collections
        public virtual ICollection<IncidentPhase> Phases { get; set; } = new List<IncidentPhase>();
        public virtual ICollection<CaseAssignment> Assignments { get; set; } = new List<CaseAssignment>();
        public virtual ICollection<EvidenceFile> EvidenceFiles { get; set; } = new List<EvidenceFile>();
        public virtual ICollection<InvestigationNote> Notes { get; set; } = new List<InvestigationNote>();
        public virtual ICollection<ResponseHistory> Histories { get; set; } = new List<ResponseHistory>();
        public virtual ICollection<SlaTracking> SlaTrackings { get; set; } = new List<SlaTracking>();
    }
}
