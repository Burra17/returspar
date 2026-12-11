using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Returspar.Application.SavedSteel;
using Returspar.Domain.Users;

namespace Returspar.Api.SavedSteel;

// US-3.3. Kunden ser sitt eget företag och centrumchefen alla, genom orderns filter. Teknikern får 403.
[ApiController]
[Route("api/saved-steel")]
[Authorize(Roles = Roles.Customer + "," + Roles.CenterManager)]
public sealed class SavedSteelController(ISavedSteelService savedSteel) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<SavedSteelResponse>>> Get(CancellationToken cancellationToken) =>
        Ok(await savedSteel.GetAsync(cancellationToken));
}