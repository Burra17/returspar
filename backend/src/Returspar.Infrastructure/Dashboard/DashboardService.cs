using Returspar.Application.Dashboard;
using Returspar.Infrastructure.Persistence;

namespace Returspar.Infrastructure.Dashboard;

public sealed class DashboardService(RetursparDbContext db, TimeProvider time) : IDashboardService
{
    // Kundens fråga gäller de senaste 30 dagarna (docs/06, mätvärde 1). En annan period kommer när en story
    // behöver den (UC-5 2a).
    public const int PeriodDays = 30;

    public Task<DashboardResponse> GetAsync(CancellationToken cancellationToken) =>
        throw new NotImplementedException();
}