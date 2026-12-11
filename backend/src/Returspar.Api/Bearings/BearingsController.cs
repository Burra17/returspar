using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Returspar.Application.Inspection;
using Returspar.Application.WorkQueue;
using Returspar.Domain.Users;
using Returspar.Infrastructure.Auth;

namespace Returspar.Api.Bearings;

// Teknikerns arbete med lagren under api/bearings: kön och Starta (US-2.4, UC-3 steg 2), lagret och beslutet
// (US-2.2), sedan status (US-2.6). Bara tekniker, enligt behörighetsmatrisen i docs/06. Kunden och
// centrumchefen får sina egna vyer av lagret med US-1.4.
[ApiController]
[Route("api/bearings")]
[Authorize(Roles = Roles.Technician)]
public sealed class BearingsController(IWorkQueueService queue, IInspectionService inspection) : ControllerBase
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
        return card is null ? NotFoundBearing() : Ok(card);

    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<InspectionResponse>> Get(int id, CancellationToken cancellationToken)
    {
        var bearing = await inspection.GetAsync(id, cancellationToken);
        return bearing is null ? NotFoundBearing() : Ok(bearing);
    }

    [HttpPost("{id:int}/decisions")]
    public async Task<ActionResult<InspectionResponse>> Decide(
        int id, RecordDecisionRequest request, CancellationToken cancellationToken)
    {
        // Den som beslutar kommer från den verifierade token, aldrig från anropet (MB-5).
        var technicianId = User.FindFirst(ClaimNames.UserId)?.Value;
        if (technicianId is null)
        {
            return Forbid();
        }

        var bearing = await inspection.DecideAsync(id, request, technicianId, cancellationToken);
        return bearing is null ? NotFoundBearing() : CreatedAtAction(nameof(Get), new { id }, bearing);
    }

    [HttpPost("{id:int}/status")]
    public async Task<ActionResult<InspectionResponse>> Move(
        int id, MoveBearingRequest request, CancellationToken cancellationToken)
    {
        var technicianId = User.FindFirst(ClaimNames.UserId)?.Value;
        if (technicianId is null)
        {
            return Forbid();
        }

        var bearing = await inspection.MoveAsync(id, request, technicianId, cancellationToken);
        return bearing is null ? NotFoundBearing() : Ok(bearing);
    }

    private ObjectResult NotFoundBearing() =>
        Problem(statusCode: StatusCodes.Status404NotFound, detail: "Lagret finns inte");
}