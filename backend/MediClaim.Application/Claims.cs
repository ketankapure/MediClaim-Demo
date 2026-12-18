using System.ComponentModel.DataAnnotations;
using MediClaim.Domain;
namespace MediClaim.Application;

public sealed record ClaimInput(
    [Range(1,int.MaxValue)] int MemberId,
    [Range(1,int.MaxValue)] int HospitalId,
    [Range(1,int.MaxValue)] int PolicyId,
    DateOnly ServiceDate,
    [Range(typeof(decimal),"0.01","9999999999999999.99")] decimal Amount,
    [Required,StringLength(300)] string Description,
    string? RowVersion = null);
public sealed record DecisionInput([Required] string Status, [StringLength(250)] string? Reason, [Required] string RowVersion);
public sealed record ClaimView(int Id,string Reference,int MemberId,string MemberName,int HospitalId,
    string HospitalName,int PolicyId,string PolicyNumber,DateOnly ServiceDate,decimal Amount,
    string Description,string Status,string? RejectionReason,string RowVersion,DateTime CreatedAt);
public sealed record AuditView(string Action,string Actor,DateTime CreatedAt);
public sealed record Lookup(int Id,string Name);
public sealed record PolicyLookup(int Id,int MemberId,string Name,DateOnly ValidFrom,DateOnly ValidTo,decimal MaxClaimAmount);
public sealed record Lookups(IReadOnlyList<Lookup> Members,IReadOnlyList<Lookup> Hospitals,IReadOnlyList<PolicyLookup> Policies);
public interface IClaimRepository
{
    Task<List<ClaimView>> ListAsync(CancellationToken ct);
    Task<ClaimView?> ViewAsync(int id,CancellationToken ct);
    Task<Claim?> FindAsync(int id,CancellationToken ct);
    Task<Policy?> FindPolicyAsync(int id,CancellationToken ct);
    Task<bool> HospitalExistsAsync(int id,CancellationToken ct);
    Task<Lookups> LookupsAsync(CancellationToken ct);
    Task<List<AuditView>> AuditAsync(int id,CancellationToken ct);
    void Add(Claim claim);
    void ExpectVersion(Claim claim,byte[] version);
    Task SaveAsync(CancellationToken ct);
}
public sealed class ClaimService(IClaimRepository repository)
{
    public Task<List<ClaimView>> ListAsync(CancellationToken ct) => repository.ListAsync(ct);
    public async Task<ClaimView> GetAsync(int id,CancellationToken ct) =>
        await repository.ViewAsync(id,ct) ?? throw new ClaimNotFound("Claim not found.");
    public Task<Lookups> LookupsAsync(CancellationToken ct) => repository.LookupsAsync(ct);
    public async Task<List<AuditView>> AuditAsync(int id,CancellationToken ct)
    { await GetAsync(id,ct); return await repository.AuditAsync(id,ct); }
    private async Task ValidateAsync(ClaimInput input,CancellationToken ct)
    {
        var policy = await repository.FindPolicyAsync(input.PolicyId,ct);
        if (policy is null || policy.MemberId != input.MemberId)
            throw new ClaimValidation("Policy must belong to the selected member.");
        if (input.ServiceDate < policy.ValidFrom || input.ServiceDate > policy.ValidTo ||
            input.ServiceDate > DateOnly.FromDateTime(DateTime.UtcNow))
            throw new ClaimValidation("Service date must be within policy validity and not in the future.");
        if (input.Amount <= 0 || input.Amount > policy.MaxClaimAmount || decimal.Round(input.Amount,2) != input.Amount)
            throw new ClaimValidation("Amount must be positive, within policy limit and have at most two decimals.");
        if (string.IsNullOrWhiteSpace(input.Description) || input.Description.Length > 300)
            throw new ClaimValidation("Enter a description of up to 300 characters.");
        if (!await repository.HospitalExistsAsync(input.HospitalId,ct))
            throw new ClaimValidation("Hospital not found.");
    }
    private static void Apply(Claim claim,ClaimInput input) =>
        (claim.MemberId,claim.HospitalId,claim.PolicyId,claim.ServiceDate,claim.Amount,claim.Description) =
        (input.MemberId,input.HospitalId,input.PolicyId,input.ServiceDate,input.Amount,input.Description.Trim());
    private static void Log(Claim claim,string action,string actor) =>
        claim.AuditLogs.Add(new ClaimAuditLog { Action=action,Actor=actor });
    private async Task<Claim> ExistingAsync(int id,string? token,CancellationToken ct)
    {
        var claim=await repository.FindAsync(id,ct) ?? throw new ClaimNotFound("Claim not found.");
        byte[] version;
        try { version=Convert.FromBase64String(token ?? ""); }
        catch (FormatException) { throw new ClaimValidation("Invalid row version."); }
        if (version.Length!=8) throw new ClaimValidation("A valid row version is required.");
        if (!claim.RowVersion.SequenceEqual(version)) throw new ClaimConflict("Claim changed. Refresh and try again.");
        repository.ExpectVersion(claim,version);
        return claim;
    }
    public async Task<ClaimView> CreateAsync(ClaimInput input,string actor,CancellationToken ct)
    {
        await ValidateAsync(input,ct);
        var claim=new Claim { Reference="MC-"+Guid.NewGuid().ToString("N").ToUpperInvariant() };
        Apply(claim,input); Log(claim,"Created",actor); repository.Add(claim);
        await repository.SaveAsync(ct); return await GetAsync(claim.Id,ct);
    }
    public async Task<ClaimView> UpdateAsync(int id,ClaimInput input,string actor,CancellationToken ct)
    {
        var claim=await ExistingAsync(id,input.RowVersion,ct); claim.EnsurePending();
        await ValidateAsync(input,ct); Apply(claim,input); Log(claim,"Updated",actor);
        await repository.SaveAsync(ct); return await GetAsync(id,ct);
    }
    public async Task<ClaimView> DecideAsync(int id,DecisionInput input,string actor,CancellationToken ct)
    {
        var claim=await ExistingAsync(id,input.RowVersion,ct); claim.Decide(input.Status,input.Reason);
        Log(claim,input.Status,actor); await repository.SaveAsync(ct); return await GetAsync(id,ct);
    }
    public async Task DeleteAsync(int id,string? rowVersion,string actor,CancellationToken ct)
    {
        var claim=await ExistingAsync(id,rowVersion,ct); claim.Delete(); Log(claim,"Deleted",actor);
        await repository.SaveAsync(ct);
    }
}
