# Run with Windows PowerShell 5.1 or PowerShell 7 from any directory.
[CmdletBinding()]
param()

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

function Invoke-FixKeyDotNet {
    & dotnet @args
    if ($LASTEXITCODE -ne 0) { throw "dotnet $($args[0]) failed with exit code $LASTEXITCODE." }
}

Push-Location -LiteralPath (Split-Path -Parent $PSScriptRoot)
try {
    $app = 'src/FixKey/FixKey.csproj'
    $output = Join-Path (Get-Location) 'dist'
    $exe = Join-Path $output 'FixKey.exe'
    $staging = Join-Path (Get-Location) ('artifacts/publish-' + [Guid]::NewGuid().ToString('N'))
    $properties = @(
        '-r', 'win-x64', '-p:Configuration=Release',
        '-p:NuGetLockFilePath=packages.publish.lock.json',
        '-p:PublishSingleFile=true', '-p:SelfContained=true',
        '-p:EnableCompressionInSingleFile=true',
        '-p:IncludeNativeLibrariesForSelfExtract=true', '-p:PublishTrimmed=false',
        '-p:DebugType=none', '-p:DebugSymbols=false'
    )

    Invoke-FixKeyDotNet restore FixKey.sln --locked-mode -p:Configuration=Release
    Invoke-FixKeyDotNet build FixKey.sln -c Release --no-restore
    Invoke-FixKeyDotNet test FixKey.sln -c Release --no-build --no-restore

    # The SDK adds ILLink tasks and runtime assets only to the publish graph.
    Invoke-FixKeyDotNet restore $app --locked-mode @properties
    Invoke-FixKeyDotNet publish $app --no-restore -o $staging @properties
    $files = @(Get-ChildItem -LiteralPath $staging -Force)
    if ($files.Count -ne 1 -or $files[0].Name -ne 'FixKey.exe' -or $files[0].PSIsContainer) {
        throw "Unexpected publish output. Inspect $staging."
    }
    if (-not (Test-Path -LiteralPath $output)) {
        New-Item -Path $output -ItemType Directory | Out-Null
    }
    if (Get-ChildItem -LiteralPath $output -Force | Where-Object { $_.Name -ne 'FixKey.exe' -or $_.PSIsContainer }) {
        throw "Unexpected files in dist. Move them before publishing. Build retained in $staging."
    }
    Move-Item -LiteralPath $files[0].FullName -Destination $exe -Force
    Remove-Item -LiteralPath $staging
    $size = (Get-Item -LiteralPath $exe).Length
    Write-Host "Published $exe"
    Write-Host ('Size    {0} bytes ({1:N2} MiB)' -f $size, ($size / 1MB))
    Write-Host "SHA256  $((Get-FileHash -LiteralPath $exe -Algorithm SHA256).Hash)"
}
finally {
    Pop-Location
}
