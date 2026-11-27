# Create the long-lived CN=UsageHUD certificate used to sign Usage HUD packages.
# Run this once on Windows, then paste the two values it prints into GitHub Actions secrets.
# Usage: ./scripts/new-windows-signing-cert.ps1 [years]
$ErrorActionPreference = 'Stop'

if ($env:OS -ne 'Windows_NT') {
    throw 'Run this on Windows.'
}

$years = 5
if ($args.Count -gt 0) {
    $years = [int]$args[0]
    if ($years -lt 1) {
        throw 'The lifetime has to be at least one year.'
    }
}

$root = Resolve-Path (Join-Path $PSScriptRoot '..')
$dir = Join-Path $root 'artifacts\signing'
New-Item -ItemType Directory -Force -Path $dir | Out-Null

$password = -join ((48..57 + 65..90 + 97..122) | Get-Random -Count 32 | ForEach-Object { [char]$_ })
$secure = ConvertTo-SecureString -String $password -Force -AsPlainText
$cert = New-SelfSignedCertificate `
    -Type Custom `
    -Subject 'CN=UsageHUD' `
    -KeyAlgorithm RSA `
    -KeyLength 2048 `
    -HashAlgorithm SHA256 `
    -KeyUsage DigitalSignature `
    -KeyExportPolicy Exportable `
    -NotAfter (Get-Date).AddYears($years) `
    -FriendlyName 'Usage HUD' `
    -CertStoreLocation 'Cert:\CurrentUser\My' `
    -TextExtension @('2.5.29.37={text}1.3.6.1.5.5.7.3.3', '2.5.29.19={text}')

$pfxPath = Join-Path $dir 'UsageHUD.pfx'
$cerPath = Join-Path $dir 'UsageHUD.cer'
$secretPath = Join-Path $dir 'USAGEHUD_PFX_BASE64.txt'
$passwordPath = Join-Path $dir 'USAGEHUD_PFX_PASSWORD.txt'
Export-PfxCertificate -Cert $cert -FilePath $pfxPath -Password $secure | Out-Null
Export-Certificate -Cert $cert -FilePath $cerPath | Out-Null
Set-Content -Path $passwordPath -Value $password -Encoding ascii -NoNewline
$encoded = [Convert]::ToBase64String([IO.File]::ReadAllBytes($pfxPath))
Set-Content -Path $secretPath -Value $encoded -Encoding ascii -NoNewline

Write-Host @"

Created
  $cerPath
  $pfxPath
Thumbprint: $($cert.Thumbprint)
Expires: $($cert.NotAfter.ToString('yyyy-MM-dd'))

Install UsageHUD.cer once on each PC, into both:
  Local Machine > Trusted Root Certification Authorities
  Local Machine > Trusted People

GitHub → Settings → Secrets and variables → Actions → Repository secrets

  Name: USAGEHUD_PFX_PASSWORD
  Value:
$password

  Name: USAGEHUD_PFX_BASE64
  Value: the single line in
  $secretPath

Until USAGEHUD_PFX_BASE64 is set, publish-windows.ps1 signs with this UsageHUD.pfx.
After the secret is set, Actions uses the secret instead. Do not commit these files.

"@
