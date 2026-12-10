using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Returspar.Application.Receiving;
using Returspar.Domain.Users;
using Returspar.Infrastructure.Auth;

namespace Returspar.Api.Receiving;

// US-2.1 Ta emot en order. Bara tekniker, enligt behörighetsmatrisen i docs/06.
[ApiController]
[Route("api/orders")]
[Authorize(Roles = Roles.Technician)]
public sealed class ReceivingController(IReceivingService receiving) : ControllerBase
{
    [HttpGet("by-number/{orderNumber}")]
    public async Task<ActionResult<ReceivingOrderResponse>> GetByNumber(
        string orderNumber, CancellationToken cancellationToken)
    {
        var order = await receiving.GetByNumberAsync(orderNumber, cancellationToken);
        return order is null
            ? Problem(statusCode: StatusCodes.Status404NotFound, detail: "Ingen order med det numret")
            : Ok(order);
    }

    [HttpPost("{id:int}/receive")]
    public async Task<ActionResult<ReceivingOrderResponse>> Receive(
        int id, ReceiveOrderRequest request, CancellationToken cancellationToken)
    {
        // Teknikern kommer från den verifierade token, aldrig från anropet.
        var technicianId = User.FindFirst(ClaimNames.UserId)?.Value;
        if (technicianId is null)
        {
            return Forbid();
        }

        var order = await receiving.ReceiveAsync(id, technicianId, request, cancellationToken);
        return order is null
            ? Problem(statusCode: StatusCodes.Status404NotFound, detail: "Ordern finns inte")
            : Ok(order);
    }
}
