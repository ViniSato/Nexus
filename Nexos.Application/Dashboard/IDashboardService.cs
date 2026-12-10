namespace Nexos.Application.Dashboard;

public interface IDashboardService
{
    Task<DashboardResponse?> GetForGroupAsync(
        Guid userId,
        Guid groupId,
        int months,
        CancellationToken cancellationToken);
}
