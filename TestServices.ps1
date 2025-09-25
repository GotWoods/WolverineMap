# WolverineMap Test Runner
param([string]$ApiUrl = "http://localhost:5073")

$services = @(
    @{ Name = "Rating"; Path = "C:\Source\grc\Rating\src\service\Rating.Service" },
    @{ Name = "Search"; Path = "C:\Source\grc\Search\src\service\Search.Service" },
    @{ Name = "Tendering"; Path = "C:\Source\grc\Tendering\src\service\Tendering.Service" },
    @{ Name = "TransportationPlanning"; Path = "C:\Source\grc\TransportationPlanning\src\service\TransportationPlanning.Service" },
    @{ Name = "Order"; Path = "C:\Source\grc\Order\src\service\Order.Service" },
    @{ Name = "FtpServer"; Path = "C:\Source\grc\FtpServer\src\service\FtpServer.Service" },
    @{ Name = "EDI"; Path = "C:\Source\grc\EDI\src\service\EDI.Service" },
    @{ Name = "DocumentManagement"; Path = "C:\Source\grc\DocumentManagement\src\service\DocumentManagement.Service" },
    @{ Name = "ExceptionManagement"; Path = "C:\Source\grc\ExceptionManagement\src\service\ExceptionManagement.Service" },
    @{ Name = "Invoicing"; Path = "C:\Source\grc\Invoicing\src\service\Invoicing.Service" },
    @{ Name = "LogisticPlan"; Path = "C:\Source\grc\LogisticPlan\src\service\LogisticPlan.Service" },
    @{ Name = "ProductsAndPackaging"; Path = "C:\Source\grc\Products\src\service\ProductsAndPackaging.Service" },
    @{ Name = "Tracking"; Path = "C:\Source\grc\Tracking\src\service\Tracking.Service" },
    @{ Name = "Shipment"; Path = "C:\Source\grc\Shipment\Shipment\src\service\Shipment.Service" }
)

Write-Host "WolverineMap Test Runner" -ForegroundColor Green
Write-Host "=========================" -ForegroundColor Green
Write-Host "API URL: $ApiUrl" -ForegroundColor Yellow
Write-Host ""

# Check if service is running
Write-Host "Checking if WolverineMap.Service is running..." -ForegroundColor Yellow
try {
    Invoke-WebRequest -Uri "$ApiUrl/api/services" -Method GET -TimeoutSec 5 -ErrorAction Stop | Out-Null
    Write-Host "OK - WolverineMap.Service is running" -ForegroundColor Green
} catch {
    Write-Host "ERROR - WolverineMap.Service is not running at $ApiUrl" -ForegroundColor Red
    Write-Host "Please start: cd WolverineMap.Service; dotnet run" -ForegroundColor Yellow
    exit 1
}

# Reset all data before starting
Write-Host "Resetting all service data..." -ForegroundColor Yellow
try {
    Invoke-WebRequest -Uri "$ApiUrl/api/services/reset" -Method DELETE -TimeoutSec 5 -ErrorAction Stop | Out-Null
    Write-Host "OK - All service data has been reset" -ForegroundColor Green
} catch {
    Write-Host "WARNING - Failed to reset service data" -ForegroundColor Yellow
}

Write-Host ""

# Test each service
foreach ($service in $services) {
    Write-Host "Testing service: $($service.Name)" -ForegroundColor Cyan
    Write-Host "Path: $($service.Path)" -ForegroundColor Gray

    if (-not (Test-Path $service.Path)) {
        Write-Host "SKIP - Service path does not exist: $($service.Path)" -ForegroundColor Red
        Write-Host ""
        continue
    }

    # Check git status and update if clean
    Push-Location $service.Path
    try {
        # Check if this is a git repository
        $gitDir = git rev-parse --git-dir 2>$null
        if ($LASTEXITCODE -eq 0) {
            Write-Host "Checking git status..." -ForegroundColor Yellow

            # Check for uncommitted changes
            $gitStatus = git status --porcelain
            if ([string]::IsNullOrEmpty($gitStatus)) {
                Write-Host "No pending changes - updating from main branch..." -ForegroundColor Green

                # Get current branch
                $currentBranch = git branch --show-current

                # Switch to main if not already there
                if ($currentBranch -ne "main") {
                    git checkout main 2>$null
                    if ($LASTEXITCODE -ne 0) {
                        Write-Host "WARNING - Failed to switch to main branch" -ForegroundColor Yellow
                    }
                }

                # Pull latest changes
                git pull origin main 2>$null
                if ($LASTEXITCODE -eq 0) {
                    Write-Host "Successfully updated from main branch" -ForegroundColor Green
                } else {
                    Write-Host "WARNING - Failed to pull latest changes" -ForegroundColor Yellow
                }
            } else {
                Write-Host "Pending git changes detected - skipping update" -ForegroundColor Yellow
                Write-Host "Changes:" -ForegroundColor Gray
                $gitStatus | ForEach-Object { Write-Host "  $_" -ForegroundColor Gray }
            }
        } else {
            Write-Host "Not a git repository - skipping git update" -ForegroundColor Gray
        }
    } catch {
        Write-Host "WARNING - Git operation failed: $($_.Exception.Message)" -ForegroundColor Yellow
    }
    Pop-Location

    Push-Location "C:\Source\WolverineMap\WolverineMap.Cli"

    Write-Host "Running WolverineMap.Cli..." -ForegroundColor Yellow
    $output = & dotnet run -- "$($service.Path)" "$($service.Name)" 2>&1

    if ($LASTEXITCODE -eq 0) {
        Write-Host "SUCCESS - Successfully collected data for $($service.Name)" -ForegroundColor Green

        $outputString = $output -join "`n"
        if ($outputString -match "Collected (\d+) message routes") {
            Write-Host "  - Message Routes: $($matches[1])" -ForegroundColor White
        }
        if ($outputString -match "Collected (\d+) sending endpoints") {
            Write-Host "  - Sending Endpoints: $($matches[1])" -ForegroundColor White
        }
    } else {
        Write-Host "FAILED - Failed to collect data for $($service.Name)" -ForegroundColor Red
        Write-Host "Error output:" -ForegroundColor Red
        $output | ForEach-Object { Write-Host "  $_" -ForegroundColor Gray }
    }

    Pop-Location
    Write-Host ""
}

Write-Host "Test run completed!" -ForegroundColor Green
Write-Host "View results at: $ApiUrl" -ForegroundColor Yellow