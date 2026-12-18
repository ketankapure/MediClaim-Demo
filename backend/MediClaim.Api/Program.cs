using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using MediClaim.Application;
using MediClaim.Domain;
using MediClaim.Infrastructure;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Scalar.AspNetCore;

var builder=WebApplication.CreateBuilder(args);
var connection=builder.Configuration.GetConnectionString("MediClaim") ??
    throw new InvalidOperationException("Set ConnectionStrings:MediClaim.");
var secret=builder.Configuration["Jwt:Key"] ??
    throw new InvalidOperationException("Set Jwt:Key using user secrets.");
if (Encoding.UTF8.GetByteCount(secret)<32) throw new InvalidOperationException("JWT key must be at least 32 bytes.");
var key=new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secret));
builder.Services.AddDbContext<AppDbContext>(o=>o.UseSqlServer(connection));
builder.Services.AddScoped<IClaimRepository,ClaimRepository>();
builder.Services.AddScoped<ClaimService>();
builder.Services.AddScoped<IPasswordHasher<DemoUser>,PasswordHasher<DemoUser>>();
builder.Services.AddControllers();
builder.Services.AddOpenApi();
builder.Services.AddProblemDetails();
builder.Services.AddCors(o=>o.AddPolicy("LocalAngular",p=>p.WithOrigins("http://localhost:4200").AllowAnyHeader().AllowAnyMethod()));
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(o=>
{
    o.TokenValidationParameters=new TokenValidationParameters
    {
        ValidateIssuerSigningKey=true, IssuerSigningKey=key, ValidateIssuer=true,ValidIssuer="MediClaimDemo",
        ValidateAudience=true,ValidAudience="MediClaimLocal",ValidateLifetime=true,ClockSkew=TimeSpan.FromSeconds(30)
    };
});
builder.Services.AddAuthorization();
var app=builder.Build();
app.UseMiddleware<ApiExceptionMiddleware>();
app.UseMiddleware<RequestTimingMiddleware>();
app.UseCors("LocalAngular");
app.UseAuthentication();
app.UseAuthorization();
if(app.Environment.IsDevelopment()) 
{
    app.MapOpenApi();
    app.MapScalarApiReference("/scalar");
}
app.MapControllers();
app.MapGet("/health",()=>Results.Ok(new { status="ok" }));
app.MapPost("/api/auth/login",async (LoginInput request,AppDbContext db,IPasswordHasher<DemoUser> hasher,CancellationToken ct)=>
{
    if(string.IsNullOrWhiteSpace(request.UserName) || string.IsNullOrEmpty(request.Password))
        return Results.Unauthorized();
    var user=await db.Users.SingleOrDefaultAsync(x=>x.UserName==request.UserName,ct);
    if(user is null || hasher.VerifyHashedPassword(user,user.PasswordHash,request.Password)==PasswordVerificationResult.Failed)
        return Results.Unauthorized();
    var token=new JwtSecurityToken("MediClaimDemo","MediClaimLocal",
        new[] { new System.Security.Claims.Claim(ClaimTypes.Name,user.UserName), new System.Security.Claims.Claim(ClaimTypes.Role,user.Role) },
        expires:DateTime.UtcNow.AddHours(1),signingCredentials:new SigningCredentials(key,SecurityAlgorithms.HmacSha256));
    return Results.Ok(new { accessToken=new JwtSecurityTokenHandler().WriteToken(token),userName=user.UserName,role=user.Role });
}).AllowAnonymous();
// Local-only bootstrap: user chooses password; a hash, never plaintext, is saved to SQL.
if(app.Environment.IsDevelopment())
{
    using var scope=app.Services.CreateScope();
    var db=scope.ServiceProvider.GetRequiredService<AppDbContext>();
    var hasher=scope.ServiceProvider.GetRequiredService<IPasswordHasher<DemoUser>>();
    foreach(var (name,role,setting) in new[]{("officer","ClaimsOfficer","Demo:OfficerPassword"),("admin","Admin","Demo:AdminPassword")})
    {
        if(await db.Users.AnyAsync(x=>x.UserName==name)) continue;
        var password=app.Configuration[setting];
        if(string.IsNullOrEmpty(password) || password.Length<12)
            throw new InvalidOperationException($"Set {setting} (at least 12 characters) to seed the local demo account.");
        var user=new DemoUser {UserName=name,Role=role};
        user.PasswordHash=hasher.HashPassword(user,password);
        db.Users.Add(user);
    }
    await db.SaveChangesAsync();
}
app.Run();
record LoginInput(string UserName,string Password);
