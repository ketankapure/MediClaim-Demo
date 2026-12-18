using MediClaim.Application;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
[ApiController,Route("api/claims"),Authorize(Roles="Admin,ClaimsOfficer")]
public sealed class ClaimsController(ClaimService service) : ControllerBase
{
    private string Actor=>User.Identity?.Name??"unknown";
    [HttpGet] public Task<List<ClaimView>> List(CancellationToken ct)=>service.ListAsync(ct);
    [HttpGet("{id:int}")] public Task<ClaimView> Get(int id,CancellationToken ct)=>service.GetAsync(id,ct);
    [HttpGet("lookups")] public Task<Lookups> Lookups(CancellationToken ct)=>service.LookupsAsync(ct);
    [HttpGet("{id:int}/audit")] public Task<List<AuditView>> Audit(int id,CancellationToken ct)=>service.AuditAsync(id,ct);
    [HttpPost] public async Task<IActionResult> Create(ClaimInput input,CancellationToken ct)
    {
        var result=await service.CreateAsync(input,Actor,ct);
        return CreatedAtAction(nameof(Get),new{id=result.Id},result);
    }
    [HttpPut("{id:int}")] public Task<ClaimView> Update(int id,ClaimInput input,CancellationToken ct)=>
        service.UpdateAsync(id,input,Actor,ct);
    [HttpPost("{id:int}/decision")] public Task<ClaimView> Decide(int id,DecisionInput input,CancellationToken ct)=>
        service.DecideAsync(id,input,Actor,ct);
    [HttpDelete("{id:int}"),Authorize(Roles="Admin")]
    public async Task<IActionResult> Delete(int id,[FromQuery]string rowVersion,CancellationToken ct)
    {
        await service.DeleteAsync(id,rowVersion,Actor,ct);
        return NoContent();
    }
}
