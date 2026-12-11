using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Returspar.Application.Dashboard;
using Returspar.Domain.Users;

namespace Returspar.Api.Dashboard;

// Vy 6 Översikt (UC-5). Bara centrumchefen: kund och tekniker får 403 (UC-5 1a).
[ApiController]
[Route("api/dashboard")]
[Authorize(Roles = Roles.CenterManager)]
public sealed class DashboardController(IDashboardService dashboard) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<DashboardResponse>> Get(CancellationToken cancellationToken) =>
        Ok(await dashboard.GetAsync(cancellationToken));
}