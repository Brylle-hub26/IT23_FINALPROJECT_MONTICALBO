using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using IT23_FINALPROJECT_MONTICALBO.Models.Enums;

namespace IT23_FINALPROJECT_MONTICALBO.Models
{
    public class Alert
    {
        [Key]
        public int AlertId { get; set; }

        [Required]
        [MaxLength(200)]
        public string Title { get; set; } = string.Empty;

        [Required]
        public string Description { get; set; } = string.Empty;

        [Required]
        public AlertCategory Category { get; set; }

        [Required]
        public SeverityLevel Severity { get; set; }

        [MaxLength(50)]
        public string? SourceIp { get; set; }

        [MaxLength(50)]
        public string? DestinationIp { get; set; }

        [MaxLength(150)]
        public string? AffectedHost { get; set; }

        public DateTime DetectionTimestamp { get; set; } = DateTime.UtcNow;

        [MaxLength(50)]
        public string? WazuhRuleId { get; set; }

        [MaxLength(100)]
        public string? WazuhAlertId { get; set; }

        [Required]
        [MaxLength(50)]
        public string AlertSource { get; set; } = "Manual"; // Wazuh or Manual

        [Required]
        public AlertStatus Status { get; set; } = AlertStatus.New;

        public DateTime DateImported { get; set; } = DateTime.UtcNow;

        public bool IsConvertedToCase { get; set; } = false;

        public bool IsArchived { get; set; } = false;

        public DateTime? DateArchived { get; set; }

        public int? CaseId { get; set; }

        [ForeignKey("CaseId")]
        public virtual Case? Case { get; set; }

        public string? CreatedById { get; set; }

        [ForeignKey("CreatedById")]
        public virtual ApplicationUser? CreatedBy { get; set; }
    }
}
