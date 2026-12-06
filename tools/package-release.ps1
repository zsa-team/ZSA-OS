[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$OutputDirectory,
    [switch]$IncludeUpdateAssets,
    [switch]$DemoEdition
)
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '..')).Path
$output = [IO.Path]::GetFullPath($OutputDirectory)
[void][IO.Directory]::CreateDirectory($output)
$stagingRoot = Join-Path $root 'release-staging'
$stage = Join-Path $stagingRoot ([guid]::NewGuid().ToString('N'))
$offline = Join-Path $stage 'offline'
$payload = Join-Path $offline 'payload'
$ready = Join-Path $stage 'artifacts'
[void][IO.Directory]::CreateDirectory($ready)
Add-Type -AssemblyName System.IO.Compression.FileSystem

function Publish-Project([string]$ProjectName, [string]$Destination, [bool]$SingleFile) {
    $project = Join-Path $root "src/$ProjectName/$ProjectName.csproj"
    $options = @('-c','Release','-r','win-x64','--self-contained','true',
        '-p:DebugType=none','-p:DebugSymbols=false',"-p:PublishSingleFile=$SingleFile",
        '-o', $Destination)
    if ($SingleFile) { $options += @('-p:IncludeNativeLibrariesForSelfExtract=true','-p:EnableCompressionInSingleFile=true') }
    if ($DemoEdition) { $options += '-p:ZsaEdition=demo' }
    & dotnet publish $project @options --nologo
    if ($LASTEXITCODE -ne 0) { throw "Publish failed for $ProjectName" }
}

function Write-Archive([string]$Directory, [string]$Name) {
    [IO.Compression.ZipFile]::CreateFromDirectory($Directory, (Join-Path $ready $Name), [IO.Compression.CompressionLevel]::Optimal, $false)
}

try {
    Publish-Project 'ZsaOs.Shell' $payload $false
    Publish-Project 'ZsaOs.Uninstaller' $payload $false
    if ($DemoEdition) {
        [IO.File]::WriteAllText((Join-Path $payload 'demo_mode.flag'), "demo=true`nversion=9.4.0-demo`n")
    }
    $storeProducts = if ($DemoEdition) { @('Zet','Zas','Zcord') } else { @('Zet','Ztv','Zas','Zcord') }
    foreach ($product in $storeProducts) {
        $appDir = Join-Path $stage ('store-apps/' + $product.ToLowerInvariant())
        Publish-Project "ZsaOs.$product" $appDir $true
        if (-not $DemoEdition) {
            Write-Archive $appDir ($product.ToUpperInvariant() + '_Release.zip')
        }
    }
    Publish-Project 'ZsaOs.Installer' (Join-Path $stage 'setup') $true
    $setup = Join-Path $offline 'ZSA_OS_Setup.exe'
    Copy-Item -LiteralPath (Join-Path $stage 'setup/ZSA_OS_Setup.exe') -Destination $setup
    $version = [Diagnostics.FileVersionInfo]::GetVersionInfo($setup).FileVersion -replace '\.0$',''
    if ($DemoEdition) {
        $demoSetupName = "ZSA_OS_${version}-demo_Setup.exe"
        $demoZipName = "ZSA_OS_${version}-demo_win-x64.zip"
        Copy-Item -LiteralPath $setup -Destination (Join-Path $ready $demoSetupName)
        Write-Archive $offline $demoZipName
    }
    else {
        Write-Archive $offline "ZSA_OS_${version}_win-x64.zip"
        if ($IncludeUpdateAssets) {
            Write-Archive $payload 'ZSA_OS_Release.zip'
            Copy-Item -LiteralPath $setup -Destination $ready
        }
    }
    $artifacts = @(Get-ChildItem -LiteralPath $ready -File)
    foreach ($file in $artifacts) {
        Copy-Item -LiteralPath $file.FullName -Destination (Join-Path $output $file.Name) -Force
    }
    $outputArtifacts = @(Get-ChildItem -LiteralPath $output -File | Where-Object { $_.Name -ne 'SHA256SUMS.txt' } | Sort-Object Name)
    $hashes = foreach ($file in $outputArtifacts) {
        $digest = (Get-FileHash -LiteralPath $file.FullName -Algorithm SHA256).Hash.ToLowerInvariant()
        "$digest  $($file.Name)"
    }
    [IO.File]::WriteAllLines((Join-Path $output 'SHA256SUMS.txt'), [string[]]$hashes)
    Get-ChildItem -LiteralPath $output -File | Select-Object Name, Length
}
finally {
    $verified = [IO.Path]::GetFullPath($stage)
    if ([IO.Path]::GetDirectoryName($verified) -eq [IO.Path]::GetFullPath($stagingRoot) -and
        [IO.Path]::GetFileName($verified) -match '^[a-f0-9]{32}$' -and (Test-Path -LiteralPath $verified)) {
        Remove-Item -LiteralPath $verified -Recurse -Force
    }
}
