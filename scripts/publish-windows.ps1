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

$signingDir = Join-Path $artifacts 'signing'
$localPfx = Join-Path $signingDir 'UsageHUD.pfx'
$localPasswordPath = Join-Path $signingDir 'USAGEHUD_PFX_PASSWORD.txt'
$pfx = Join-Path ([IO.Path]::GetTempPath()) ("usagehud-{0}.pfx" -f [guid]::NewGuid())
$ephemeralThumbprint = $null
$usingLongLived = $false

if (-not [string]::IsNullOrWhiteSpace($env:USAGEHUD_PFX_BASE64)) {
    if ([string]::IsNullOrWhiteSpace($env:USAGEHUD_PFX_PASSWORD)) {
        throw 'USAGEHUD_PFX_BASE64 is set, so USAGEHUD_PFX_PASSWORD is required.'
    }
    [IO.File]::WriteAllBytes($pfx, [Convert]::FromBase64String($env:USAGEHUD_PFX_BASE64.Trim()))
    $password = $env:USAGEHUD_PFX_PASSWORD
    $usingLongLived = $true
    Write-Host 'Signing with the USAGEHUD_PFX_BASE64 certificate.'
}
elseif (Test-Path $localPfx) {
    if (-not (Test-Path $localPasswordPath)) {
        throw "Found $localPfx but not USAGEHUD_PFX_PASSWORD.txt. Run scripts/new-windows-signing-cert.ps1 again."
    }
    Copy-Item $localPfx $pfx
    $password = (Get-Content $localPasswordPath -Raw).Trim()
    $usingLongLived = $true
    Write-Host 'USAGEHUD_PFX_BASE64 is not set. Signing with artifacts/signing/UsageHUD.pfx.'
}
else {
    $password = -join ((48..57 + 65..90 + 97..122) | Get-Random -Count 32 | ForEach-Object { [char]$_ })
    $secure = ConvertTo-SecureString -String $password -Force -AsPlainText
    $created = New-SelfSignedCertificate `
        -Type Custom `
        -Subject 'CN=UsageHUD' `
        -KeyAlgorithm RSA `
        -KeyLength 2048 `
        -HashAlgorithm SHA256 `
        -KeyUsage DigitalSignature `
        -KeyExportPolicy Exportable `
        -NotAfter (Get-Date).AddYears(5) `
        -FriendlyName 'Usage HUD' `
        -CertStoreLocation 'Cert:\CurrentUser\My' `
        -TextExtension @('2.5.29.37={text}1.3.6.1.5.5.7.3.3', '2.5.29.19={text}')
    $ephemeralThumbprint = $created.Thumbprint
    Export-PfxCertificate -Cert $created -FilePath $pfx -Password $secure | Out-Null
    Write-Host 'USAGEHUD_PFX_BASE64 is not set. Signed with a new self-signed certificate for this build.'
}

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
            -p:GenerateAppxPackageOnBuild=true `
            -p:AppxPackageSigningEnabled=true `
            -p:PackageCertificateKeyFile=$pfx `
            -p:PackageCertificatePassword=$password
        if ($LASTEXITCODE -ne 0) {
            throw "dotnet publish failed for $rid with exit code $LASTEXITCODE"
        }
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
        Add-Type -AssemblyName System.IO.Compression.FileSystem
        $zip = [IO.Compression.ZipFile]::OpenRead($package)
        try {
            $entry = $zip.GetEntry('AppxManifest.xml')
            if (-not $entry) {
                throw "AppxManifest.xml is missing from $package"
            }
            $reader = New-Object IO.StreamReader($entry.Open())
            try {
                $manifestText = $reader.ReadToEnd()
            }
            finally {
                $reader.Dispose()
            }
            $hasDll = $false
            $hasIcon = $false
            foreach ($item in $zip.Entries) {
                if ($item.FullName -like '*Microsoft.Windows.Widgets.dll') { $hasDll = $true }
                if ($item.FullName -eq 'ProviderAssets/Icon.png' -or $item.FullName -eq 'ProviderAssets\Icon.png') { $hasIcon = $true }
            }
        }
        finally {
            $zip.Dispose()
        }
        if ($manifestText -notmatch 'Definition Id="UsageHud"' -or $manifestText -notmatch 'IWidgetProvider') {
            throw "The package manifest does not register the Usage HUD widget."
        }
        if (-not $hasDll -or -not $hasIcon) {
            throw "The package is missing Microsoft.Windows.Widgets.dll or ProviderAssets/Icon.png."
        }
        $loaded = [System.Security.Cryptography.X509Certificates.X509Certificate2]::new(
            $pfx,
            $password,
            [System.Security.Cryptography.X509Certificates.X509KeyStorageFlags]::EphemeralKeySet)
        [IO.File]::WriteAllBytes($publicCert, $loaded.Export([System.Security.Cryptography.X509Certificates.X509ContentType]::Cert))
        Write-Host "Wrote artifacts/UsageHUD-$rid.msix"
    }
}
finally {
    Remove-Item $pfx -Force -ErrorAction SilentlyContinue
    if ($ephemeralThumbprint) {
        Remove-Item -Path "Cert:\CurrentUser\My\$ephemeralThumbprint" -Force -ErrorAction SilentlyContinue
    }
}

$installNote = if ($usingLongLived) {
@'
Install the .cer once into Local Machine\Trusted Root Certification Authorities and Local Machine\Trusted People, then install the matching .msix.
Later builds signed by this same CN=UsageHUD certificate install as updates.
'@
}
else {
@'
This package was signed by a one-build certificate. Install its .cer into Local Machine\Trusted Root Certification Authorities and Local Machine\Trusted People, then install the matching .msix.
Run scripts/new-windows-signing-cert.ps1 and save the GitHub Actions secrets to reuse one certificate.
'@
}
Set-Content -Path (Join-Path $artifacts 'Install-Windows.txt') -Value $installNote.Trim() -Encoding utf8
