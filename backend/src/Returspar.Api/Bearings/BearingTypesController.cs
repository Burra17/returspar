using Microsoft.AspNetCore.Mvc;
using Returspar.Application.Bearings;

namespace Returspar.Api.Bearings;

[ApiController]
[Route("api/bearing-types")]
public sealed class BearingTypesController(IBearingTypeService bearingTypes) : ControllerBase
{
    // Alla inloggade, eftersom teknikern också behöver typerna (US-2.1).
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<BearingTypeResponse>>> GetAll(CancellationToken cancellationToken) =>
        Ok(await bearingTypes.GetAllAsync(cancellationToken));
}
