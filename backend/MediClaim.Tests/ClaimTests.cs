using MediClaim.Domain;
using Xunit;
public sealed class ClaimTests
{
    [Fact] public void PendingClaimCanBeApproved()
    { var claim=new Claim();claim.Decide("Approved",null);Assert.Equal("Approved",claim.Status); }
    [Fact] public void RejectionRequiresReason()
    { var claim=new Claim();Assert.Throws<ClaimValidation>(()=>claim.Decide("Rejected","")); }
    [Fact] public void ApprovedClaimCannotBeDeleted()
    { var claim=new Claim();claim.Decide("Approved",null);Assert.Throws<ClaimConflict>(()=>claim.Delete()); }
    [Fact] public void PendingClaimIsSoftDeleted()
    { var claim=new Claim();claim.Delete();Assert.True(claim.IsDeleted); }
}
