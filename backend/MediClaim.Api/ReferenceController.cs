using MediClaim.Domain;
using MediClaim.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

[ApiController]
[Route("api/reference")]
[Authorize(Roles = "Admin")]
public sealed class ReferenceController(AppDbContext db) : ControllerBase
{
    [HttpGet("members")]
    public async Task<List<MemberView>> GetMembers(CancellationToken ct) =>
        await db.Members.AsNoTracking().OrderBy(x => x.FullName)
            .Select(x => new MemberView(x.Id, x.MemberNumber, x.FullName)).ToListAsync(ct);

    [HttpPost("members")]
    public async Task<IActionResult> CreateMember(MemberInput input, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(input.MemberNumber) || string.IsNullOrWhiteSpace(input.FullName))
            return ValidationProblem("Member number and name are required.");
        var member = new Member { MemberNumber = input.MemberNumber.Trim(), FullName = input.FullName.Trim() };
        db.Members.Add(member);
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException) { return Conflict(new { detail = "Member number already exists." }); }
        return Ok(new MemberView(member.Id, member.MemberNumber, member.FullName));
    }

    [HttpPut("members/{id:int}")]
    public async Task<IActionResult> UpdateMember(int id, MemberInput input, CancellationToken ct)
    {
        var member = await db.Members.FindAsync([id], ct);
        if (member is null) return NotFound();
        if (string.IsNullOrWhiteSpace(input.MemberNumber) || string.IsNullOrWhiteSpace(input.FullName))
            return ValidationProblem("Member number and name are required.");
        member.MemberNumber = input.MemberNumber.Trim();
        member.FullName = input.FullName.Trim();
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException) { return Conflict(new { detail = "Member number already exists." }); }
        return Ok(new MemberView(member.Id, member.MemberNumber, member.FullName));
    }

    [HttpDelete("members/{id:int}")]
    public async Task<IActionResult> DeleteMember(int id, CancellationToken ct)
    {
        var member = await db.Members.FindAsync([id], ct);
        if (member is null) return NotFound();
        db.Members.Remove(member);
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException) { return Conflict(new { detail = "Member cannot be deleted because policies or claims still reference it." }); }
        return NoContent();
    }

    [HttpGet("hospitals")]
    public async Task<List<HospitalView>> GetHospitals(CancellationToken ct) =>
        await db.Hospitals.AsNoTracking().OrderBy(x => x.Name)
            .Select(x => new HospitalView(x.Id, x.Name)).ToListAsync(ct);

    [HttpPost("hospitals")]
    public async Task<IActionResult> CreateHospital(HospitalInput input, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(input.Name)) return ValidationProblem("Hospital name is required.");
        var hospital = new Hospital { Name = input.Name.Trim() };
        db.Hospitals.Add(hospital);
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException) { return Conflict(new { detail = "Hospital name already exists." }); }
        return Ok(new HospitalView(hospital.Id, hospital.Name));
    }

    [HttpPut("hospitals/{id:int}")]
    public async Task<IActionResult> UpdateHospital(int id, HospitalInput input, CancellationToken ct)
    {
        var hospital = await db.Hospitals.FindAsync([id], ct);
        if (hospital is null) return NotFound();
        if (string.IsNullOrWhiteSpace(input.Name)) return ValidationProblem("Hospital name is required.");
        hospital.Name = input.Name.Trim();
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException) { return Conflict(new { detail = "Hospital name already exists." }); }
        return Ok(new HospitalView(hospital.Id, hospital.Name));
    }

    [HttpDelete("hospitals/{id:int}")]
    public async Task<IActionResult> DeleteHospital(int id, CancellationToken ct)
    {
        var hospital = await db.Hospitals.FindAsync([id], ct);
        if (hospital is null) return NotFound();
        db.Hospitals.Remove(hospital);
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException) { return Conflict(new { detail = "Hospital cannot be deleted because claims still reference it." }); }
        return NoContent();
    }

    [HttpGet("policies")]
    public async Task<List<PolicyView>> GetPolicies(CancellationToken ct) =>
        await db.Policies.AsNoTracking().OrderBy(x => x.PolicyNumber)
            .Select(x => new PolicyView(x.Id, x.MemberId, x.PolicyNumber, x.ValidFrom, x.ValidTo, x.MaxClaimAmount)).ToListAsync(ct);

    [HttpPost("policies")]
    public async Task<IActionResult> CreatePolicy(PolicyInput input, CancellationToken ct)
    {
        var error = await ValidatePolicy(input, ct);
        if (error is not null) return error;
        var policy = new Policy { MemberId = input.MemberId, PolicyNumber = input.PolicyNumber.Trim(), ValidFrom = input.ValidFrom, ValidTo = input.ValidTo, MaxClaimAmount = input.MaxClaimAmount };
        db.Policies.Add(policy);
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException) { return Conflict(new { detail = "Policy number already exists or the member is invalid." }); }
        return Ok(new PolicyView(policy.Id, policy.MemberId, policy.PolicyNumber, policy.ValidFrom, policy.ValidTo, policy.MaxClaimAmount));
    }

    [HttpPut("policies/{id:int}")]
    public async Task<IActionResult> UpdatePolicy(int id, PolicyInput input, CancellationToken ct)
    {
        var policy = await db.Policies.FindAsync([id], ct);
        if (policy is null) return NotFound();
        var error = await ValidatePolicy(input, ct);
        if (error is not null) return error;
        policy.MemberId = input.MemberId;
        policy.PolicyNumber = input.PolicyNumber.Trim();
        policy.ValidFrom = input.ValidFrom;
        policy.ValidTo = input.ValidTo;
        policy.MaxClaimAmount = input.MaxClaimAmount;
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException) { return Conflict(new { detail = "Policy number already exists or the member is invalid." }); }
        return Ok(new PolicyView(policy.Id, policy.MemberId, policy.PolicyNumber, policy.ValidFrom, policy.ValidTo, policy.MaxClaimAmount));
    }

    [HttpDelete("policies/{id:int}")]
    public async Task<IActionResult> DeletePolicy(int id, CancellationToken ct)
    {
        var policy = await db.Policies.FindAsync([id], ct);
        if (policy is null) return NotFound();
        db.Policies.Remove(policy);
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException) { return Conflict(new { detail = "Policy cannot be deleted because claims still reference it." }); }
        return NoContent();
    }

    private async Task<IActionResult?> ValidatePolicy(PolicyInput input, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(input.PolicyNumber)) return ValidationProblem("Policy number is required.");
        if (input.MemberId <= 0 || !await db.Members.AnyAsync(x => x.Id == input.MemberId, ct)) return ValidationProblem("A valid member is required.");
        if (input.ValidTo < input.ValidFrom) return ValidationProblem("Valid-to date must be on or after valid-from date.");
        if (input.MaxClaimAmount <= 0) return ValidationProblem("Maximum claim amount must be positive.");
        return null;
    }
}

public sealed record MemberInput(string MemberNumber, string FullName);
public sealed record MemberView(int Id, string MemberNumber, string Name);
public sealed record HospitalInput(string Name);
public sealed record HospitalView(int Id, string Name);
public sealed record PolicyInput(int MemberId, string PolicyNumber, DateOnly ValidFrom, DateOnly ValidTo, decimal MaxClaimAmount);
public sealed record PolicyView(int Id, int MemberId, string PolicyNumber, DateOnly ValidFrom, DateOnly ValidTo, decimal MaxClaimAmount);
