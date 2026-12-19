param(
    [string]$Version = "1.0.0",
    [string]$Configuration = "Release",
    [string]$PfxPath = "",
    [string]$PfxPassword = "",
    [string]$CertThumbprint = "",
    [string]$TimestampUrl = "http://timestamp.digicert.com"
)

$ErrorActionPreference = "Stop"

function Get-SignToolPath {
    $command = Get-Command signtool.exe -ErrorAction SilentlyContinue
    if ($command) {
        return $command.Source
    }

    $roots = @(
        "${env:ProgramFiles(x86)}\Windows Kits\10\bin",
        "$env:ProgramFiles\Windows Kits\10\bin"
    )

    foreach ($root in $roots) {
        if (-not (Test-Path -LiteralPath $root)) {
            continue
        }

        $tool = Get-ChildItem -LiteralPath $root -Recurse -Filter signtool.exe -ErrorAction SilentlyContinue |
            Where-Object { $_.FullName -match '\\x64\\signtool\.exe$' } |
            Sort-Object FullName -Descending |
            Select-Object -First 1

        if ($tool) {
            return $tool.FullName
        }
    }

    throw "signtool.exe was not found. Install the Windows SDK or add signtool.exe to PATH."
}

function Invoke-CodeSign {
    param(
        [Parameter(Mandatory = $true)]
        [string]$FilePath
    )

    $signtool = Get-SignToolPath
    $signArgs = @(
        "sign",
        "/fd", "SHA256",
        "/tr", $TimestampUrl,
        "/td", "SHA256",
        "/d", "Battery Limiter"
    )

    if (-not [string]::IsNullOrWhiteSpace($PfxPath)) {
        if (-not (Test-Path -LiteralPath $PfxPath)) {
            throw "PFX file not found: $PfxPath"
        }

        $signArgs += @("/f", $PfxPath)
        $effectivePassword = $PfxPassword
        if ([string]::IsNullOrEmpty($effectivePassword)) {
            $effectivePassword = $env:BATTERYLIMITER_PFX_PASSWORD
        }
        if (-not [string]::IsNullOrEmpty($effectivePassword)) {
            $signArgs += @("/p", $effectivePassword)
        }
    }
    else {
        $signArgs += @("/sha1", ($CertThumbprint -replace "\s", ""))
    }

    $signArgs += $FilePath

    & $signtool @signArgs
    if ($LASTEXITCODE -ne 0) {
        throw "signtool failed to sign $FilePath (exit code $LASTEXITCODE)."
    }

    $signature = Get-AuthenticodeSignature -FilePath $FilePath
    Write-Host "Signed $FilePath ($($signature.Status))"
}

$signingEnabled = -not [string]::IsNullOrWhiteSpace($PfxPath) -or
    -not [string]::IsNullOrWhiteSpace($CertThumbprint)
$root = Split-Path -Parent $PSScriptRoot
$publishDir = Join-Path $root "artifacts\publish"
$msiPath = Join-Path $root "artifacts\BatteryLimiter-$Version-x64.msi"

Push-Location $root
try {
    if (Test-Path $publishDir) {
        Remove-Item $publishDir -Recurse -Force
    }

    dotnet publish ".\Battery_Limiter.csproj" `
        -c $Configuration `
        -r win-x64 `
        --self-contained true `
        -o $publishDir `
        --nologo
    if ($LASTEXITCODE -ne 0) {
        throw "dotnet publish failed with exit code $LASTEXITCODE."
    }

    if ($signingEnabled) {
        Invoke-CodeSign (Join-Path $publishDir "Battery_Limiter.exe")
    }

    dotnet tool restore
    if ($LASTEXITCODE -ne 0) {
        throw "dotnet tool restore failed with exit code $LASTEXITCODE."
    }

    dotnet wix extension add WixToolset.UI.wixext/5.0.2
    if ($LASTEXITCODE -ne 0) {
        throw "wix extension restore failed with exit code $LASTEXITCODE."
    }

    if (Test-Path $msiPath) {
        Remove-Item $msiPath -Force
    }

    dotnet wix build ".\Installer\Battery_Limiter.wxs" `
        -arch x64 `
        -d "PublishDir=$publishDir" `
        -d "Version=$Version" `
        -ext WixToolset.UI.wixext `
        -dcl high `
        -pdbtype none `
        -o $msiPath
    if ($LASTEXITCODE -ne 0) {
        throw "wix build failed with exit code $LASTEXITCODE."
    }

    # Some Windows App SDK binaries carry newer language IDs in their version
    # resources that fail MSI ICE03 validation. Normalize them to neutral.
    $installer = New-Object -ComObject WindowsInstaller.Installer
    $database = $installer.OpenDatabase($msiPath, 1)
    $view = $database.OpenView("UPDATE File SET Language = '0' WHERE Language IS NOT NULL")
    $view.Execute()
    $view.Close()
    $database.Commit()
    [void][System.Runtime.InteropServices.Marshal]::FinalReleaseComObject($view)
    [void][System.Runtime.InteropServices.Marshal]::FinalReleaseComObject($database)
    [void][System.Runtime.InteropServices.Marshal]::FinalReleaseComObject($installer)
    $view = $null
    $database = $null
    $installer = $null
    [GC]::Collect()
    [GC]::WaitForPendingFinalizers()

    dotnet wix msi validate $msiPath
    if ($LASTEXITCODE -ne 0) {
        throw "MSI validation failed with exit code $LASTEXITCODE."
    }

    if ($signingEnabled) {
        Invoke-CodeSign $msiPath
    }

    Write-Host "MSI created: $msiPath"
}
finally {
    Pop-Location
}
