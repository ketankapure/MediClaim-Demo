# Run at project root. Local development only.
$ErrorActionPreference = "Stop"
$project = Join-Path $PSScriptRoot "backend/MediClaim.Api/MediClaim.Api.csproj"
$server = Read-Host "Paste SQL Server server name from SSMS (e.g. localhost or .\SQLEXPRESS)"
if ([string]::IsNullOrWhiteSpace($server)) { throw "Server name is required." }
function Set-LocalSecret($name, $value) {
  & dotnet user-secrets set $name $value --project $project
  if ($LASTEXITCODE -ne 0) { throw "Could not set $name." }
}
function Read-DemoPassword($label) {
  $secure = Read-Host "Create $label password (at least 12 chars)" -AsSecureString
  $plain = [System.Net.NetworkCredential]::new("",$secure).Password
  if ($plain.Length -lt 12) { throw "Use at least 12 characters." }
  return $plain
}
$officer = Read-DemoPassword "officer"
$admin = Read-DemoPassword "admin"
if ($officer -eq $admin) { throw "Use distinct demo passwords." }
$bytes = New-Object byte[] 48
$rng = [System.Security.Cryptography.RandomNumberGenerator]::Create()
$rng.GetBytes($bytes); $rng.Dispose()
Set-LocalSecret "ConnectionStrings:MediClaim" "Server=$server;Database=MediClaimDB;Integrated Security=True;TrustServerCertificate=True;"
Set-LocalSecret "Jwt:Key" ([Convert]::ToBase64String($bytes))
Set-LocalSecret "Demo:OfficerPassword" $officer
Set-LocalSecret "Demo:AdminPassword" $admin
Write-Host "Local settings ready. Run dotnet run --project backend/MediClaim.Api."
