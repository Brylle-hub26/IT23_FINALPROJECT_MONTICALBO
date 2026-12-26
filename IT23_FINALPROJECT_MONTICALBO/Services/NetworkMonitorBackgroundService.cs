using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace IT23_FINALPROJECT_MONTICALBO.Services
{
    public class NetworkMonitorBackgroundService : BackgroundService
    {
        private readonly INetworkDetectionService _networkDetectionService;
        private readonly ILogger<NetworkMonitorBackgroundService> _logger;
        private static readonly TimeSpan ScanInterval = TimeSpan.FromSeconds(30);

        public NetworkMonitorBackgroundService(
            INetworkDetectionService networkDetectionService,
            ILogger<NetworkMonitorBackgroundService> logger)
        {
            _networkDetectionService = networkDetectionService;
            _logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            // Allow startup seeding to finish before first automatic scan
            await Task.Delay(TimeSpan.FromSeconds(3), stoppingToken);

            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    await _networkDetectionService.ScanNetworkAndDetectThreatsAsync(
                        initiatedByUserId: null,
                        isAutomatic: true,
                        cancellationToken: stoppingToken);
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    break;
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Background network monitor scan failed: {Message}", ex.Message);
                }

                try
                {
                    await Task.Delay(ScanInterval, stoppingToken);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
            }
        }
    }
}
