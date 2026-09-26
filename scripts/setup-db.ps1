param(
	[string]$MasterConnectionString,
	[string]$TenantUserId,
	[string]$TenantPassword,
	[switch]$Force
)

function Write-err {
	Write-Host "ERROR: $args" -ForegroundColor Red
}

function Write-ok {
	Write-Host "$args" -ForegroundColor Green
}

# Ensure script runs from repository root (Pumunta sa root folder sa halip na scripts folder lang)
$scriptDir = Split-Path -Parent $MyInvocation.MyCommand.Path
Set-Location (Join-Path $scriptDir "..")

Write-Host "Starting DB setup script..."

# Check dotnet CLI
try {
	$dotnetVersion = & dotnet --version 2>$null
} catch {
	Write-err "dotnet CLI not found. Install .NET SDK before running this script."
	exit 1
}
Write-Host "dotnet SDK: $dotnetVersion"

# Ensure dotnet-ef global tool installed
$efInstalled = $false
try {
	& dotnet ef --version > $null 2>&1
	$efInstalled = $true
} catch {}

if (-not $efInstalled) {
	Write-Host "dotnet-ef not found, installing as global tool..."
	& dotnet tool install --global dotnet-ef
	if ($LASTEXITCODE -ne 0) {
		Write-err "Failed to install dotnet-ef. You can install it manually: dotnet tool install --global dotnet-ef"
		exit 1
	}
}

# Configure user-secrets for CRMFlorafern.api if credentials provided
$apiProj = "CRMFlorafern.api"
if ($TenantUserId -or $TenantPassword) {
	Write-Host "Configuring user-secrets for $apiProj"
	Push-Location $apiProj
	& dotnet user-secrets init
	if ($TenantUserId) { & dotnet user-secrets set "TenantCredentials:TenantA:UserId" "$TenantUserId" }
	if ($TenantPassword) { & dotnet user-secrets set "TenantCredentials:TenantA:Password" "$TenantPassword" }
	Pop-Location
}

# Optionally update appsettings with master connection string if provided
if ($MasterConnectionString) {
	$appsettingsPath = Join-Path $apiProj "appsettings.json"
	if (Test-Path $appsettingsPath) {
		$json = Get-Content $appsettingsPath -Raw | ConvertFrom-Json
		if (-not $json.ConnectionStrings) { $json | Add-Member -MemberType NoteProperty -Name ConnectionStrings -Value (@{}) }
		$json.ConnectionStrings.MasterCrm = $MasterConnectionString
		$json | ConvertTo-Json -Depth 10 | Set-Content $appsettingsPath
		Write-Host "Updated $appsettingsPath with MasterCrm connection string (please ensure credentials are secure)."
	} else {
		Write-err "$appsettingsPath not found. Skipping appsettings update."
	}
}

# Helper: run dotnet ef command and stop on error
function Run-EF {
	param([string]$Args)
	Write-Host "Running: dotnet ef $Args"
	& dotnet ef $Args
	if ($LASTEXITCODE -ne 0) {
		Write-err "Command failed: dotnet ef $Args"
		exit 1
	}
}

# Create migrations for MasterCrmDbContext
$migrationsDirMaster = "CRMFlorafern.infrastructure/Migrations/Master"
if ((Test-Path $migrationsDirMaster) -and (-not $Force)) {
	Write-Host "Migrations directory $migrationsDirMaster already exists. Use -Force to overwrite or remove it manually and re-run."
	exit 1
}

Run-EF "migrations add InitialMasterCrm -p CRMFlorafern.infrastructure -s CRMFlorafern.api -c MasterCrmDbContext --output-dir Migrations/Master"
Run-EF "database update -p CRMFlorafern.infrastructure -s CRMFlorafern.api -c MasterCrmDbContext"

# Create migrations for TenantErpDbContext
$migrationsDirTenant = "CRMFlorafern.infrastructure/Migrations/Tenant"
if ((Test-Path $migrationsDirTenant) -and (-not $Force)) {
	Write-Host "Migrations directory $migrationsDirTenant already exists. Use -Force to overwrite or remove it manually and re-run."
	exit 1
}

Run-EF "migrations add InitialTenantErp -p CRMFlorafern.infrastructure -s CRMFlorafern.api -c TenantErpDbContext --output-dir Migrations/Tenant"
Run-EF "database update -p CRMFlorafern.infrastructure -s CRMFlorafern.api -c TenantErpDbContext"

Write-ok "Migrations created and databases updated successfully."
Write-Host "Open SSMS to inspect databases or run the application to test endpoints."