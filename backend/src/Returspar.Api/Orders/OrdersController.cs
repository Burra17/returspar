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

    // US-1.3. Bara kunder än så länge (teknikern har mottagningen, chefen får sina vyer med Epic 3).
    // Ett annat företags order ger 404, som om den inte fanns (UC-4 3a, MB-1).
    [HttpGet("{id:int}")]
    [Authorize(Roles = Roles.Customer)]
    public async Task<ActionResult<OrderDetailResponse>> Get(int id, CancellationToken cancellationToken)
    {
        if (User.FindFirst(ClaimNames.UserId)?.Value is not { } viewerId)
        {
            return Forbid();
        }

        var order = await orders.GetOrderAsync(id, viewerId, cancellationToken);
        return order is null
            ? Problem(statusCode: StatusCodes.Status404NotFound, detail: "Ordern finns inte")
            : Ok(order);
    }

    // US-1.4. Kundens vy av ett lager, genom ordern så att filtret på företag gäller (MB-1). Teknikern har
    // sin egen vy på api/bearings/{id}, med de interna fälten.
    [HttpGet("{orderId:int}/bearings/{id:int}")]
    [Authorize(Roles = Roles.Customer)]
    public async Task<ActionResult<CustomerBearingResponse>> GetBearing(
        int orderId, int id, CancellationToken cancellationToken)
    {
        if (User.FindFirst(ClaimNames.UserId)?.Value is not { } viewerId)
        {
            return Forbid();
        }

        var bearing = await orders.GetBearingAsync(orderId, id, viewerId, cancellationToken);
        return bearing is null
            ? Problem(statusCode: StatusCodes.Status404NotFound, detail: "Lagret finns inte")
            : Ok(bearing);
    }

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

        return CreatedAtAction(nameof(Get), new { id = created.Id }, created);
    }
}