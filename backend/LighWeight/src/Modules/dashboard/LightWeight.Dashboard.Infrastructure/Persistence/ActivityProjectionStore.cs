using LightWeight.Dashboard.Application.Projections.Neat;
using Microsoft.EntityFrameworkCore;

namespace LightWeight.Dashboard.Infrastructure.Persistence;

public sealed class ActivityProjectionStore : IActivityProjectionStore
{
    private readonly DashboardDbContext _context;

    public ActivityProjectionStore(DashboardDbContext context)
        => _context = context;

    // Find by id: overwrite every value if it exists, add it otherwise
    public async Task UpsertAsync(ActivityProjection projection, CancellationToken ct = default)
    {
        ActivityProjection? existing = await _context.Activities.FindAsync([projection.ActivityLogId], ct);
        if (existing is null)
            _context.Activities.Add(projection);
        else
            _context.Entry(existing).CurrentValues.SetValues(projection);

        await _context.SaveChangesAsync(ct);
    }

    public Task DeleteAsync(Guid activityLogId, Guid userId, CancellationToken ct = default)
        => _context.Activities.Where(a => a.ActivityLogId == activityLogId && a.UserId == userId).ExecuteDeleteAsync(ct);

    public Task ClearUserAsync(Guid userId, CancellationToken ct = default)
        => _context.Activities.Where(a => a.UserId == userId).ExecuteDeleteAsync(ct);

    public Task<List<ActivityProjection>> GetOfAUserAsync(Guid userId, CancellationToken ct = default)
        => _context.Activities.AsNoTracking()
            .Where(a => a.UserId == userId)
            .OrderBy(a => a.Date)
            .ToListAsync(ct);
}
