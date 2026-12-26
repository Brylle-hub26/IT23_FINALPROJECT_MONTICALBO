using System.Threading.Tasks;

namespace IT23_FINALPROJECT_MONTICALBO.Services
{
    public interface IAuditService
    {
        Task LogAsync(string? userId, string? userEmail, string action, string entityName, string? entityId, string? details, string? ipAddress);
    }
}
