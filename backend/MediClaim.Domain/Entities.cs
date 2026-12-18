namespace MediClaim.Domain;

public sealed class Member
{
    public int Id { get; set; }
    public string MemberNumber { get; set; } = "";
    public string FullName { get; set; } = "";
}
public sealed class Hospital
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
}
public sealed class Policy
{
    public int Id { get; set; }
    public int MemberId { get; set; }
    public string PolicyNumber { get; set; } = "";
    public DateOnly ValidFrom { get; set; }
    public DateOnly ValidTo { get; set; }
    public decimal MaxClaimAmount { get; set; }
}
public sealed class DemoUser
{
    public int Id { get; set; }
    public string UserName { get; set; } = "";
    public string PasswordHash { get; set; } = "";
    public string Role { get; set; } = "";
}
public sealed class Claim
{
    public int Id { get; set; }
    public string Reference { get; set; } = "";
    public int MemberId { get; set; }
    public int HospitalId { get; set; }
    public int PolicyId { get; set; }
    public DateOnly ServiceDate { get; set; }
    public decimal Amount { get; set; }
    public string Description { get; set; } = "";
    public string Status { get; private set; } = "Pending";
    public string? RejectionReason { get; private set; }
    public bool IsDeleted { get; private set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public byte[] RowVersion { get; set; } = [];
    public Member Member { get; set; } = null!;
    public Hospital Hospital { get; set; } = null!;
    public Policy Policy { get; set; } = null!;
    public List<ClaimAuditLog> AuditLogs { get; set; } = [];
    public void EnsurePending()
    {
        if (Status != "Pending" || IsDeleted) throw new ClaimConflict("Only pending claims can be changed.");
    }
    public void Decide(string status, string? reason)
    {
        EnsurePending();
        if (status is not ("Approved" or "Rejected")) throw new ClaimValidation("Choose Approved or Rejected.");
        if (status == "Rejected" && string.IsNullOrWhiteSpace(reason)) throw new ClaimValidation("A rejection reason is required.");
        if (reason?.Length > 250) throw new ClaimValidation("Reason must be 250 characters or less.");
        Status = status; RejectionReason = status == "Rejected" ? reason!.Trim() : null;
    }
    public void Delete() { EnsurePending(); IsDeleted = true; }
}
public sealed class ClaimAuditLog
{
    public int Id { get; set; }
    public int ClaimId { get; set; }
    public string Action { get; set; } = "";
    public string Actor { get; set; } = "";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
public sealed class ClaimConflict(string message) : Exception(message) { }
public sealed class ClaimValidation(string message) : Exception(message) { }
public sealed class ClaimNotFound(string message) : Exception(message) { }
