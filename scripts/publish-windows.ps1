# Build signed sideload packages for the Windows widget and copy them to artifacts/.
# Usage: ./scripts/publish-windows.ps1 [win-x64] [win-arm64]
$ErrorActionPreference = 'Stop'

if ($env:OS -ne 'Windows_NT') {
    throw 'The Windows package has to be published on Windows.'
}

$root = Resolve-Path (Join-Path $PSScriptRoot '..')
$artifacts = Join-Path $root 'artifacts'
New-Item -ItemType Directory -Force -Path $artifacts | Out-Null

$rids = if ($args.Count -gt 0) { $args } else { @('win-x64') }
$project = Join-Path $root 'src\Hud.Windows\Hud.Windows.csproj'

$password = -join ((48..57 + 65..90 + 97..122) | Get-Random -Count 32 | ForEach-Object { [char]$_ })
$secure = ConvertTo-SecureString -String $password -Force -AsPlainText
$cert = New-SelfSignedCertificate `
    -Type Custom `
    -Subject 'CN=UsageHUD' `
    -KeyUsage DigitalSignature `
    -FriendlyName 'Usage HUD' `
    -CertStoreLocation 'Cert:\CurrentUser\My' `
    -TextExtension @('2.5.29.37={text}1.3.6.1.5.5.7.3.3', '2.5.29.19={text}')
$pfx = Join-Path $artifacts 'usagehud.pfx'
Export-PfxCertificate -Cert $cert -FilePath $pfx -Password $secure | Out-Null

try {
    foreach ($rid in $rids) {
        $platform = switch ($rid) {
            'win-x64' { 'x64' }
            'win-arm64' { 'ARM64' }
            default { throw "Unsupported runtime: $rid" }
        }
        Write-Host "Publishing $rid"
        dotnet publish $project `
            -c Release `
            -f net10.0-windows10.0.19041.0 `
            -p:Platform=$platform `
            -p:RuntimeIdentifier=$rid `
            -p:WindowsAppSDKSelfContained=true `
            -p:AppxPackageSigningEnabled=true `
            -p:PackageCertificateKeyFile=$pfx `
            -p:PackageCertificatePassword=$password
        $msix = Get-ChildItem -Path (Join-Path $root 'src\Hud.Windows') -Recurse -Filter *.msix |
            Where-Object { $_.FullName -match [regex]::Escape($platform) -or $_.Name -match $rid } |
            Sort-Object LastWriteTime -Descending |
            Select-Object -First 1
        if (-not $msix) {
            $msix = Get-ChildItem -Path (Join-Path $root 'src\Hud.Windows') -Recurse -Filter *.msix |
                Sort-Object LastWriteTime -Descending |
                Select-Object -First 1
        }
        if (-not $msix) {
            throw "MSIX was not produced for $rid"
        }
        $package = Join-Path $artifacts "UsageHUD-$rid.msix"
        $publicCert = Join-Path $artifacts "UsageHUD-$rid.cer"
        Copy-Item $msix.FullName $package -Force
        Export-Certificate -Cert $cert -FilePath $publicCert | Out-Null
        Write-Host "Wrote artifacts/UsageHUD-$rid.msix"
    }
}
finally {
    Remove-Item $pfx -Force -ErrorAction SilentlyContinue
    Remove-Item -Path "Cert:\CurrentUser\My\$($cert.Thumbprint)" -Force -ErrorAction SilentlyContinue
}

@'
Install UsageHUD-win-x64.cer (or the arm64 certificate) into Local Machine\Trusted People, then install the matching .msix.
The package is signed by CN=UsageHUD, the same publisher as the manifest. The signing key is created for this build and is not kept.
'@ | Set-Content -Path (Join-Path $artifacts 'Install-Windows.txt') -Encoding utf8
