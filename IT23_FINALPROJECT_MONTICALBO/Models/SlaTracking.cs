using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using IT23_FINALPROJECT_MONTICALBO.Models.Enums;

namespace IT23_FINALPROJECT_MONTICALBO.Models
{
    public class SlaTracking
    {
        [Key]
        public int TrackingId { get; set; }

        [Required]
        public int CaseId { get; set; }

        [ForeignKey("CaseId")]
        public virtual Case? Case { get; set; }

        public int? SlaSettingId { get; set; }

        [ForeignKey("SlaSettingId")]
        public virtual SlaSetting? SlaSetting { get; set; }

        public DateTime TargetDeadlineUtc { get; set; }

        public int ElapsedMinutes { get; set; } = 0;

        public int RemainingMinutes { get; set; } = 0;

        public bool IsBreached { get; set; } = false;

        public DateTime? BreachedAtUtc { get; set; }

        [Required]
        public ComplianceStatus ComplianceStatus { get; set; } = ComplianceStatus.WithinSLA;

        public DateTime LastCalculatedAtUtc { get; set; } = DateTime.UtcNow;
    }
}
