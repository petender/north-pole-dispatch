$ErrorActionPreference = 'Stop'
$values = azd env get-values --output json | ConvertFrom-Json
if ($LASTEXITCODE -ne 0) { throw 'Cannot read azd environment.' }
if (-not $values.WORKSHOP_PRESENTER_PASSWORD) {
    $password = [Convert]::ToHexString([Security.Cryptography.RandomNumberGenerator]::GetBytes(24))
    azd env set WORKSHOP_PRESENTER_PASSWORD $password
    if ($LASTEXITCODE -ne 0) { throw 'Cannot save presenter password to azd environment.' }
}
Write-Host 'Presenter password stored in the ignored .azure environment; retrieve privately with azd env get-value WORKSHOP_PRESENTER_PASSWORD.'
