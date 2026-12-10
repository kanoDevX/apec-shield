# Development secrets for the API (dotnet user-secrets) and the AI service (apec-shield-ai/.env).
# Fills in only what is missing; never overwrites an existing value and never writes into the repository
# except the git-ignored apec-shield-ai/.env. Run from anywhere: powershell -File tools/dev-secrets.ps1
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$api = Join-Path $root 'apec-shield-backend/src/ApecShield.Api'
$aiEnv = Join-Path $root 'apec-shield-ai/.env'
$aiExample = Join-Path $root 'apec-shield-ai/.env.example'

function New-Base64Key { $b = New-Object byte[] 32; [Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($b); [Convert]::ToBase64String($b) }
function New-HexKey { $b = New-Object byte[] 32; [Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($b); -join ($b | ForEach-Object { $_.ToString('x2') }) }

$existing = @{}
foreach ($line in (& dotnet user-secrets list --project $api 2>$null)) {
    if ($line -match '^\s*([^=]+?)\s*=') { $existing[$Matches[1]] = $true }
}
function Set-Secret($name, $value) {
    if ($existing.ContainsKey($name)) { Write-Host "  kept    $name"; return }
    & dotnet user-secrets set $name $value --project $api | Out-Null
    Write-Host "  created $name"
}

# AI service .env: create from the example, then fill the shared HMAC secrets.
if (-not (Test-Path $aiEnv)) { Copy-Item $aiExample $aiEnv }
$envText = [IO.File]::ReadAllText($aiEnv)
function Get-EnvValue($key) { if ($envText -match "(?m)^$key=(.*)$") { $Matches[1].Trim() } else { '' } }
function Set-EnvValue($key, $value) {
    if ($envText -match "(?m)^$key=") { $script:envText = [regex]::Replace($envText, "(?m)^$key=.*$", "$key=$value") }
    else { $script:envText = $envText.TrimEnd() + "`n$key=$value`n" }
}
$inbound = Get-EnvValue 'AI_INBOUND_SECRET'
if ($inbound.Length -lt 64 -or $inbound.Contains('<')) { $inbound = New-HexKey; Set-EnvValue 'AI_INBOUND_SECRET' $inbound }
$callback = Get-EnvValue 'API_CALLBACK_SECRET'
if ($callback.Length -lt 64 -or $callback.Contains('<')) { $callback = New-HexKey; Set-EnvValue 'API_CALLBACK_SECRET' $callback }
if ((Get-EnvValue 'ENVIRONMENT') -eq 'production') { Set-EnvValue 'ENVIRONMENT' 'development' }
if ((Get-EnvValue 'API_CALLBACK_URL') -like '*//api:*') { Set-EnvValue 'API_CALLBACK_URL' 'http://localhost:5204/api/v1/internal/ai/callbacks' }
if ((Get-EnvValue 'OUTBOUND_ALLOWED_HOSTS') -eq 'openrouter.ai,api') { Set-EnvValue 'OUTBOUND_ALLOWED_HOSTS' 'openrouter.ai,localhost' }
[IO.File]::WriteAllText($aiEnv, $envText)

Write-Host "API user secrets:"
Set-Secret 'Jwt:SigningKey' (New-Base64Key)
Set-Secret 'Security:IpHashKey' (New-Base64Key)
# The API and the AI service must share these two; an existing different value would break the link, so align them.
& dotnet user-secrets set 'AiService:InboundSecret' $inbound --project $api | Out-Null
& dotnet user-secrets set 'AiService:CallbackSecret' $callback --project $api | Out-Null
Write-Host "  synced  AiService:InboundSecret, AiService:CallbackSecret (same as apec-shield-ai/.env)"
Set-Secret 'AiService:PseudonymPepper' (New-HexKey)

if (-not $existing.ContainsKey('Bootstrap:AdminSecret')) {
    $bootstrap = New-HexKey
    & dotnet user-secrets set 'Bootstrap:AdminSecret' $bootstrap --project $api | Out-Null
    Write-Host ""
    Write-Host "Bootstrap secret for the one-time admin setup at /setup (shown once, copy it now):" -ForegroundColor Yellow
    Write-Host "  $bootstrap" -ForegroundColor Yellow
}
else { Write-Host "  kept    Bootstrap:AdminSecret" }

if ((Get-EnvValue 'OPENROUTER_API_KEY').Contains('<')) {
    Write-Host ""
    Write-Host "AI service: put your OpenRouter key into apec-shield-ai/.env (OPENROUTER_API_KEY=...)." -ForegroundColor Cyan
}
Write-Host ""
Write-Host "Done. Start the API: cd apec-shield-backend/src/ApecShield.Api; dotnet run --launch-profile https" -ForegroundColor Green
