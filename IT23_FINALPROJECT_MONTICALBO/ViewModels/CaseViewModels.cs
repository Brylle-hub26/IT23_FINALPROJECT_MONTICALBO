using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using IT23_FINALPROJECT_MONTICALBO.Models;
using IT23_FINALPROJECT_MONTICALBO.Models.Enums;

namespace IT23_FINALPROJECT_MONTICALBO.ViewModels
{
    public class CaseListViewModel
    {
        public List<Case> Cases { get; set; } = new();
        public string? Search { get; set; }
        public SeverityLevel? Severity { get; set; }
        public AlertCategory? Category { get; set; }
        public CaseStatus? Status { get; set; }
        public string? AnalystId { get; set; }
        public bool MyCasesOnly { get; set; }
        public DateTime? FromDate { get; set; }
        public DateTime? ToDate { get; set; }

        public int CurrentPage { get; set; } = 1;
        public int TotalPages { get; set; } = 1;
        public int TotalCount { get; set; }

        public List<ApplicationUser> Analysts { get; set; } = new();
    }

    public class CreateCaseViewModel
    {
        [Required]
        [MaxLength(200)]
        public string Title { get; set; } = string.Empty;

        [Required]
        public string Description { get; set; } = string.Empty;

        [Required]
        public AlertCategory Category { get; set; }

        [Required]
        public SeverityLevel Severity { get; set; }

        [Display(Name = "Assign To SOC Analyst")]
        public string? AssignedAnalystId { get; set; }

        public int? RelatedAlertId { get; set; }

        public List<ApplicationUser> Analysts { get; set; } = new();
    }

    public class CaseDetailsViewModel
    {
        public Case Case { get; set; } = null!;
        public bool CanManageCase { get; set; }
        public bool CanAssign { get; set; }
        public bool CanAdvancePhases { get; set; }
        public bool CanUploadEvidence { get; set; }
        public bool CanAddNotes { get; set; }
        public bool CanRequestClosure { get; set; }
        public bool CanApproveClosure { get; set; }
        public bool CanArchive { get; set; }
        public bool CanUnarchive { get; set; }

        public List<ApplicationUser> AvailableAnalysts { get; set; } = new();
        public SlaTracking? ActiveSlaTracking { get; set; }
    }

    public class AssignCaseModalViewModel
    {
        public int CaseId { get; set; }
        public string CaseNumber { get; set; } = string.Empty;

        [Required]
        [Display(Name = "Select SOC Analyst")]
        public string AnalystId { get; set; } = string.Empty;

        [MaxLength(250)]
        [Display(Name = "Assignment Notes / Instructions")]
        public string? Notes { get; set; }

        public List<ApplicationUser> Analysts { get; set; } = new();
    }

    public class RequestClosureModalViewModel
    {
        public int CaseId { get; set; }
        public string CaseNumber { get; set; } = string.Empty;

        [Required(ErrorMessage = "Please provide justification and investigation summary for requesting closure.")]
        [Display(Name = "Closure Justification & Summary")]
        public string JustificationNotes { get; set; } = string.Empty;
    }

    public class ApproveClosureModalViewModel
    {
        public int CaseId { get; set; }
        public string CaseNumber { get; set; } = string.Empty;
        public bool Approved { get; set; } = true;

        [Display(Name = "Remarks / Feedback")]
        public string? Remarks { get; set; }
    }

    public class AdvancePhaseViewModel
    {
        public int CaseId { get; set; }
        public IncidentPhaseType PhaseType { get; set; }
        public PhaseStatus Status { get; set; }
        public string? Notes { get; set; }
    }

    public class AddNoteViewModel
    {
        public int CaseId { get; set; }

        [Required]
        public string Content { get; set; } = string.Empty;

        public IncidentPhaseType Phase { get; set; }

        public bool IsInternalOnly { get; set; }
    }

    public class ArchivesViewModel
    {
        public List<Case> ArchivedCases { get; set; } = new();
        public List<Alert> ArchivedAlerts { get; set; } = new();
        public string? Search { get; set; }
        public SeverityLevel? Severity { get; set; }
        public AlertCategory? Category { get; set; }
        public DateTime? FromDate { get; set; }
        public DateTime? ToDate { get; set; }
        public string ActiveTab { get; set; } = "cases";
        public int TotalCasesCount { get; set; }
        public int TotalAlertsCount { get; set; }
    }
}
