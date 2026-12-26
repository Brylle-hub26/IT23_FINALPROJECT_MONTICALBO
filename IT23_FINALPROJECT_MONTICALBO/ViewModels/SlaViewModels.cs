using System.Collections.Generic;
using IT23_FINALPROJECT_MONTICALBO.Models;
using IT23_FINALPROJECT_MONTICALBO.Services;

namespace IT23_FINALPROJECT_MONTICALBO.ViewModels
{
    public class SlaDashboardViewModel
    {
        public List<SlaSetting> Settings { get; set; } = new();
        public SlaComplianceSummary Summary { get; set; } = new();
        public List<SlaTracking> BreachedTrackings { get; set; } = new();
        public List<SlaTracking> ActiveTrackings { get; set; } = new();
    }
}
