using MediClaim.Application;
using MediClaim.Domain;
using Microsoft.EntityFrameworkCore;
namespace MediClaim.Infrastructure;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<Claim> Claims => Set<Claim>();
    public DbSet<Member> Members => Set<Member>();
    public DbSet<Hospital> Hospitals => Set<Hospital>();
    public DbSet<Policy> Policies => Set<Policy>();
    public DbSet<DemoUser> Users => Set<DemoUser>();
    public DbSet<ClaimAuditLog> ClaimAuditLogs => Set<ClaimAuditLog>();
    protected override void OnModelCreating(ModelBuilder model)
    {
        model.Entity<Claim>().ToTable("Claims").Property(x=>x.RowVersion).IsRowVersion();
        model.Entity<Claim>().Property(x=>x.Amount).HasPrecision(18,2);
        model.Entity<Claim>().HasQueryFilter(x=>!x.IsDeleted);
        model.Entity<Claim>().HasMany(x=>x.AuditLogs).WithOne().HasForeignKey(x=>x.ClaimId);
        model.Entity<Policy>().Property(x=>x.MaxClaimAmount).HasPrecision(18,2);
        model.Entity<Claim>().HasIndex(x=>x.Reference).IsUnique();
    }
}
public sealed class ClaimRepository(AppDbContext db) : IClaimRepository
{
    private IQueryable<Claim> Read() => db.Claims.AsNoTracking().Include(x=>x.Member)
        .Include(x=>x.Hospital).Include(x=>x.Policy);
    private static ClaimView Map(Claim c) => new(c.Id,c.Reference,c.MemberId,c.Member.FullName,c.HospitalId,
        c.Hospital.Name,c.PolicyId,c.Policy.PolicyNumber,c.ServiceDate,c.Amount,c.Description,c.Status,
        c.RejectionReason,Convert.ToBase64String(c.RowVersion),c.CreatedAt);
    public async Task<List<ClaimView>> ListAsync(CancellationToken ct) =>
        (await Read().OrderByDescending(x=>x.CreatedAt).ThenByDescending(x=>x.Id).ToListAsync(ct)).Select(Map).ToList();
    public async Task<ClaimView?> ViewAsync(int id,CancellationToken ct) =>
        await Read().SingleOrDefaultAsync(x=>x.Id==id,ct) is { } c ? Map(c) : null;
    public Task<Claim?> FindAsync(int id,CancellationToken ct) => db.Claims.SingleOrDefaultAsync(x=>x.Id==id,ct);
    public Task<Policy?> FindPolicyAsync(int id,CancellationToken ct) =>
        db.Policies.AsNoTracking().SingleOrDefaultAsync(x=>x.Id==id,ct);
    public Task<bool> HospitalExistsAsync(int id,CancellationToken ct) => db.Hospitals.AnyAsync(x=>x.Id==id,ct);
    public async Task<Lookups> LookupsAsync(CancellationToken ct) => new(
        await db.Members.AsNoTracking().OrderBy(x=>x.FullName).Select(x=>new Lookup(x.Id,x.FullName)).ToListAsync(ct),
        await db.Hospitals.AsNoTracking().OrderBy(x=>x.Name).Select(x=>new Lookup(x.Id,x.Name)).ToListAsync(ct),
        await db.Policies.AsNoTracking().Select(x=>new PolicyLookup(x.Id,x.MemberId,x.PolicyNumber,x.ValidFrom,x.ValidTo,x.MaxClaimAmount)).ToListAsync(ct));
    public Task<List<AuditView>> AuditAsync(int id,CancellationToken ct) => db.ClaimAuditLogs.AsNoTracking()
        .Where(x=>x.ClaimId==id).OrderByDescending(x=>x.CreatedAt)
        .Select(x=>new AuditView(x.Action,x.Actor,x.CreatedAt)).ToListAsync(ct);
    public void Add(Claim claim)=>db.Claims.Add(claim);
    public void ExpectVersion(Claim claim,byte[] version)
    {
        db.Entry(claim).Property(x=>x.RowVersion).OriginalValue=version;
        // Force an UPDATE even if edits have identical values, so SQL checks rowversion.
        db.Entry(claim).Property(x=>x.Description).IsModified=true;
    }
    public async Task SaveAsync(CancellationToken ct)
    {
        try { await db.SaveChangesAsync(ct); }
        catch(DbUpdateConcurrencyException) { throw new ClaimConflict("Claim changed. Refresh and retry."); }
    }
}
