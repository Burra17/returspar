using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Returspar.Application.Orders;
using Returspar.Domain.Users;
using Returspar.Infrastructure.Auth;

namespace Returspar.Api.Orders;

[ApiController]
[Route("api/orders")]
public sealed class OrdersController(IOrderService orders) : ControllerBase
{
    // US-1.2. Bara kunder. Filtret i DbContext ger bara det egna företagets ordrar.
    [HttpGet]
    [Authorize(Roles = Roles.Customer)]
    public async Task<ActionResult<IReadOnlyList<OrderSummaryResponse>>> GetAll(CancellationToken cancellationToken) =>
        Ok(await orders.GetOrdersAsync(cancellationToken));

    // US-1.1. Bara kunder. Företaget och användaren kommer från den verifierade token, aldrig från anropet (MB-5).
    [HttpPost]
    [Authorize(Roles = Roles.Customer)]
    public async Task<ActionResult<CreateOrderResponse>> Create(
        CreateOrderRequest request, CancellationToken cancellationToken)
    {
        var userId = User.FindFirst(ClaimNames.UserId)?.Value;
        if (userId is null || !int.TryParse(User.FindFirst(ClaimNames.CustomerId)?.Value, out var customerId))
        {
            // Ett kundkonto utan företag ska inte finnas. Hellre nej än en order utan ägare.
            return Forbid();
        }

        var created = await orders.CreateAsync(customerId, userId, request, cancellationToken);

        // Adressen till ordern. GET /api/orders/{id} kommer med US-1.3.
        return Created($"/api/orders/{created.Id}", created);
    }
}
