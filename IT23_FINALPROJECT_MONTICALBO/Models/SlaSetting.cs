using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using IT23_FINALPROJECT_MONTICALBO.Models.Enums;

namespace IT23_FINALPROJECT_MONTICALBO.Models
{
    public class SlaSetting
    {
        [Key]
        public int SlaSettingId { get; set; }

        [Required]
        public SeverityLevel Severity { get; set; }

        [Required]
        [Range(0.1, 720)]
        public double ResponseTimeHours { get; set; }

        [MaxLength(250)]
        public string? Description { get; set; }

        public bool IsActive { get; set; } = true;

        public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;

        public string? UpdatedById { get; set; }

        [ForeignKey("UpdatedById")]
        public virtual ApplicationUser? UpdatedBy { get; set; }
    }
}
