param([switch]$Foundry, [switch]$Completed)
$ErrorActionPreference = 'Stop'
$env:ASPNETCORE_ENVIRONMENT = 'Development'
$env:Workshop__UseCompletedLessons = $Completed.IsPresent.ToString()
$env:Workshop__Mode = if ($Foundry) { 'Foundry' } else { 'Simulation' }
if ($Foundry) {
    $env:Workshop__ProjectEndpoint = azd env get-value FOUNDRY_PROJECT_ENDPOINT
    if ($LASTEXITCODE -ne 0) { throw 'Provision the Foundry backend with azd first.' }
    $env:Workshop__ModelDeployment = azd env get-value AZURE_MODEL_DEPLOYMENT
    if ($LASTEXITCODE -ne 0) { throw 'Model deployment output is missing.' }
}
dotnet run --project "$PSScriptRoot\..\src\SantaWorkshop" -- --urls http://localhost:5241
if ($LASTEXITCODE -ne 0) { throw 'Workshop exited with an error.' }
