using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Returspar.Application.WorkQueue;
using Returspar.Domain.Users;
using Returspar.Infrastructure.Auth;

namespace Returspar.Api.Bearings;

// Teknikerns arbete med lagren under api/bearings. Nu kön och Starta (US-2.4, UC-3 steg 2), sedan beslut
// (US-2.2) och status (US-2.6). Bara tekniker, enligt behörighetsmatrisen i docs/06.
[ApiController]
[Route("api/bearings")]
[Authorize(Roles = Roles.Technician)]
public sealed class BearingsController(IWorkQueueService queue) : ControllerBase
{
    [HttpGet("queue")]
    public async Task<ActionResult<WorkQueueResponse>> GetQueue(CancellationToken cancellationToken)
    {
        var technicianId = User.FindFirst(ClaimNames.UserId)?.Value;
        return technicianId is null ? Forbid() : Ok(await queue.GetQueueAsync(technicianId, cancellationToken));
    }

    [HttpPost("{id:int}/start")]
    public async Task<ActionResult<QueueCard>> Start(int id, CancellationToken cancellationToken)
    {
        // Ägaren kommer från den verifierade token, aldrig från anropet.
        var technicianId = User.FindFirst(ClaimNames.UserId)?.Value;
        if (technicianId is null)
        {
            return Forbid();
        }

        var card = await queue.StartAsync(id, technicianId, cancellationToken);
        return card is null
            ? Problem(statusCode: StatusCodes.Status404NotFound, detail: "Lagret finns inte")
            : Ok(card);
    }
}
