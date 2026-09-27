<#
.SYNOPSIS
    Creates or updates the local Florafern CRM database (FlorafernCRM on LocalDB).

.DESCRIPTION
    Applies all EF Core migrations of CrmDbContext. Demo data (the Super Admin and the three demo
    shops with their customers and sales) is added by the API itself the next time it starts.

    You do not strictly need this script: the API also applies migrations on start-up. Use it to
    prepare the database without starting the API, or with -Reset to start over with fresh demo data.

.PARAMETER Reset
    Deletes the database first (all data is lost), then recreates it. Asks for confirmation.

.PARAMETER Force
    With -Reset: do not ask for confirmation.

.EXAMPLE
    .\scripts\setup-db.ps1
    .\scripts\setup-db.ps1 -Reset
#>
param(
    [switch]$Reset,
    [switch]$Force
)

$ErrorActionPreference = 'Stop'

function Write-Err($message) { Write-Host "ERROR: $message" -ForegroundColor Red }
function Write-Ok($message) { Write-Host $message -ForegroundColor Green }

# Run from the repository root, whatever the current folder is.
Set-Location (Join-Path (Split-Path -Parent $MyInvocation.MyCommand.Path) '..')

$efArgs = @('--project', 'CRMFlorafern.infrastructure', '--startup-project', 'CRMFlorafern.api', '--context', 'CrmDbContext')

# ---- tools ----

if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) {
    Write-Err 'The .NET SDK (dotnet) was not found. Install the .NET 10 SDK and try again.'
    exit 1
}

& dotnet ef --version *> $null
if ($LASTEXITCODE -ne 0) {
    Write-Host 'Installing the dotnet-ef tool...'
    & dotnet tool install --global dotnet-ef
    if ($LASTEXITCODE -ne 0) {
        Write-Err 'Could not install dotnet-ef. Install it manually: dotnet tool install --global dotnet-ef'
        exit 1
    }
}

# ---- optional reset ----

if ($Reset) {
    if (-not $Force) {
        $answer = Read-Host 'This deletes the FlorafernCRM database and ALL its data. Type YES to continue'
        if ($answer -ne 'YES') {
            Write-Host 'Cancelled. Nothing was changed.'
            exit 0
        }
    }

    Write-Host 'Dropping the database...'
    & dotnet ef database drop --force @efArgs
    if ($LASTEXITCODE -ne 0) { Write-Err 'Could not drop the database. Is the API still running?'; exit 1 }
}

# ---- migrations ----

Write-Host 'Applying migrations...'
& dotnet ef database update @efArgs
if ($LASTEXITCODE -ne 0) {
    Write-Err 'Applying migrations failed. If the API is running from Visual Studio, stop it and try again.'
    exit 1
}

Write-Ok 'The database is up to date.'
if ($Reset) {
    Write-Host 'Start the API to add the demo data (Super Admin and three demo shops).'
}
