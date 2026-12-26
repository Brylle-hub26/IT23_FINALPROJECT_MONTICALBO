using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using IT23_FINALPROJECT_MONTICALBO.Models;
using IT23_FINALPROJECT_MONTICALBO.Models.Enums;
using IT23_FINALPROJECT_MONTICALBO.Services;

namespace IT23_FINALPROJECT_MONTICALBO.ViewModels
{
    public class AlertListViewModel
    {
        public List<Alert> Alerts { get; set; } = new();
        public string? Search { get; set; }
        public AlertCategory? Category { get; set; }
        public SeverityLevel? Severity { get; set; }
        public AlertStatus? Status { get; set; }
        public DateTime? FromDate { get; set; }
        public DateTime? ToDate { get; set; }

        public int CurrentPage { get; set; } = 1;
        public int TotalPages { get; set; } = 1;
        public int TotalCount { get; set; }

        public NetworkScanSnapshot? NetworkMonitor { get; set; }
    }

    public class CreateAlertViewModel
    {
        [Required]
        [MaxLength(200)]
        public string Title { get; set; } = string.Empty;

        [Required]
        public string Description { get; set; } = string.Empty;

        [Required]
        public AlertCategory Category { get; set; } = AlertCategory.SuspiciousNetworkBehavior;

        [Required]
        public SeverityLevel Severity { get; set; } = SeverityLevel.Medium;

        [MaxLength(50)]
        [Display(Name = "Source IP Address")]
        public string? SourceIp { get; set; }

        [MaxLength(50)]
        [Display(Name = "Destination IP Address")]
        public string? DestinationIp { get; set; }

        [MaxLength(150)]
        [Display(Name = "Affected Hostname / Device")]
        public string? AffectedHost { get; set; }
    }

    public class ConvertAlertViewModel
    {
        public int AlertId { get; set; }
        public string AlertTitle { get; set; } = string.Empty;
        public SeverityLevel Severity { get; set; }
        public AlertCategory Category { get; set; }
        public string? AssignedAnalystId { get; set; }
        public List<ApplicationUser> Analysts { get; set; } = new();
    }
}
