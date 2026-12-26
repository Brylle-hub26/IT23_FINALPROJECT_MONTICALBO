using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace IT23_FINALPROJECT_MONTICALBO.Services
{
    public class ConnectedDeviceInfo
    {
        public string IpAddress { get; set; } = string.Empty;
        public string MacAddress { get; set; } = string.Empty;
        public string Hostname { get; set; } = "Unknown Device";
        public string InterfaceName { get; set; } = string.Empty;
        public string DeviceType { get; set; } = "Connected Endpoint";
        public List<int> ExposedPorts { get; set; } = new();
        public bool IsSuspicious { get; set; }
        public string FindingSummary { get; set; } = "No suspicious activity detected";
        public DateTime FirstSeenUtc { get; set; } = DateTime.UtcNow;
        public DateTime LastSeenUtc { get; set; } = DateTime.UtcNow;
    }

    public class NetworkScanSnapshot
    {
        public bool IsAutoMonitorRunning { get; set; }
        public string SensorHostName { get; set; } = Environment.MachineName;
        public string SensorIpAddress { get; set; } = "127.0.0.1";
        public string SubnetCidr { get; set; } = "Local Subnet";
        public string GatewayIpAddress { get; set; } = "N/A";
        public DateTime? LastScanUtc { get; set; }
        public DateTime? NextScanUtc { get; set; }
        public int ScanIntervalSeconds { get; set; } = 30;
        public int TotalDevicesDetected { get; set; }
        public int SuspiciousDeviceCount { get; set; }
        public int NewAlertsInLastScan { get; set; }
        public string LastScanSummary { get; set; } = "Initializing automatic network monitor...";
        public List<ConnectedDeviceInfo> ConnectedDevices { get; set; } = new();
    }

    public class NetworkScanResult
    {
        public bool Success { get; set; }
        public int DevicesScanned { get; set; }
        public int NewAlertsDetected { get; set; }
        public string Message { get; set; } = string.Empty;
        public NetworkScanSnapshot Snapshot { get; set; } = new();
    }

    public interface INetworkDetectionService
    {
        NetworkScanSnapshot GetCurrentSnapshot();
        Task<NetworkScanResult> ScanNetworkAndDetectThreatsAsync(string? initiatedByUserId = null, bool isAutomatic = true, CancellationToken cancellationToken = default);
    }
}
