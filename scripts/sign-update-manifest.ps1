#requires -Version 7
<#
Writes and signs update-manifest.json for a Windows release (design: docs/specs/2026-12-09-in-app-update-design.md).

Runs in its own CI job with no restore, build or third-party package: only .NET's ECDsa. The private key (PKCS#8, base64)
comes from the environment variable UPDATE_SIGNING_KEY and is never written to disk or printed.

  pwsh scripts/sign-update-manifest.ps1 -Tag v3.6.1 -DistDir dist

Produces dist/update-manifest.json and dist/update-manifest.sig, and refuses to continue unless the signature verifies with a
public key listed in src/Aldune.Core/UpdateManifest.cs (the keys the app trusts).
#>
param(
    [Parameter(Mandatory)][string]$Tag,
    [Parameter(Mandatory)][string]$DistDir,
    [string]$CoreSource = (Join-Path $PSScriptRoot '..\src\Aldune.Core\UpdateManifest.cs')
)
$ErrorActionPreference = 'Stop'

if ($Tag -notmatch '^v(\d+)\.(\d+)(?:\.(\d+))?(?:\.(\d+))?$') { throw "Not a plain version tag: $Tag" }
$parts = 1..4 | ForEach-Object { if ($Matches[$_]) { [int]$Matches[$_] } else { 0 } }
$fileName = 'Aldune-Setup-{0}.{1}.{2}.{3}.exe' -f $parts
$installer = Join-Path $DistDir $fileName
if (-not (Test-Path -LiteralPath $installer)) { throw "Missing $fileName in $DistDir" }

$info = Get-Item -LiteralPath $installer
$sha = (Get-FileHash -LiteralPath $installer -Algorithm SHA256).Hash.ToLowerInvariant()
$manifest = [ordered]@{
    v       = 1
    tag     = $Tag
    version = $Tag.Substring(1)
    file    = $fileName
    sha256  = $sha
    size    = [long]$info.Length
} | ConvertTo-Json -Compress
$bytes = [System.Text.UTF8Encoding]::new($false).GetBytes($manifest)

$secret = $env:UPDATE_SIGNING_KEY
if ([string]::IsNullOrWhiteSpace($secret)) { throw 'UPDATE_SIGNING_KEY is not set.' }
$key = [System.Security.Cryptography.ECDsa]::Create()
try {
    $key.ImportPkcs8PrivateKey([Convert]::FromBase64String($secret.Trim()), [ref]$null)
    if ($key.KeySize -ne 256) { throw 'The signing key is not P-256.' }
    $signature = $key.SignData($bytes, [System.Security.Cryptography.HashAlgorithmName]::SHA256)

    # The secret must be the private half of a key the app trusts; otherwise every update would be refused.
    $public = [Convert]::ToBase64String($key.ExportSubjectPublicKeyInfo())
} finally {
    $key.Dispose()
}
$trusted = [regex]::Matches((Get-Content -LiteralPath $CoreSource -Raw), '"(MFkw[A-Za-z0-9+/=]+)"') | ForEach-Object { $_.Groups[1].Value }
if ($trusted -notcontains $public) { throw 'The signing key is not among UpdateManifest.TrustedKeys.' }

$verifier = [System.Security.Cryptography.ECDsa]::Create()
try {
    $verifier.ImportSubjectPublicKeyInfo([Convert]::FromBase64String($public), [ref]$null)
    if (-not $verifier.VerifyData($bytes, $signature, [System.Security.Cryptography.HashAlgorithmName]::SHA256)) {
        throw 'The new signature does not verify.'
    }
} finally {
    $verifier.Dispose()
}

[System.IO.File]::WriteAllBytes((Join-Path $DistDir 'update-manifest.json'), $bytes)
[System.IO.File]::WriteAllText((Join-Path $DistDir 'update-manifest.sig'), [Convert]::ToBase64String($signature), [System.Text.Encoding]::ASCII)
Write-Host "Signed update-manifest.json for $Tag ($fileName, $($info.Length) bytes)."
