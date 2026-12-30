<#
.SYNOPSIS
    Builds the SKSE plugin of the mod, runs the tests of its core and checks what the DLL needs and exports.

.DESCRIPTION
    Needs Visual Studio 2022 or later with the C++ tools, CMake and Ninja on the PATH, and VCPKG_ROOT. The DLL is left in
    work/skse/build, where the build command of the patcher takes it from.

.PARAMETER CMakeArguments
    Added to the configuration, for instance -DFETCHCONTENT_SOURCE_DIR_COMMONLIB=<folder> to reuse a download.
#>
[CmdletBinding()]
param([string[]] $CMakeArguments = @())

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

function Invoke-Tool([string] $Name, [string[]] $Arguments) {
    & $Name @Arguments
    if ($LASTEXITCODE -ne 0) { throw "$Name a échoué (code $LASTEXITCODE)." }
}

$vswhere = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio/Installer/vswhere.exe'
$visualStudio = & $vswhere -latest -products * -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath
if (-not $visualStudio) { throw 'Visual Studio avec les outils C++ introuvable.' }
if (-not $env:VCPKG_ROOT) { throw 'VCPKG_ROOT n''est pas défini.' }

# vcvars64.bat looks its commands up in the whole PATH, for minutes when it is long: it gets the one of Windows, and the
# other folders come back after it. It also resets VCPKG_ROOT to the vcpkg of Visual Studio.
$path, $vcpkg = $env:PATH, $env:VCPKG_ROOT
$system = [Environment]::SystemDirectory
$env:PATH = "$system;$env:SystemRoot;$system\Wbem;$system\WindowsPowerShell\v1.0"
$env:VSCMD_SKIP_SENDTELEMETRY = '1'
$env:VCPKG_KEEP_ENV_VARS = 'VSCMD_SKIP_SENDTELEMETRY'
cmd /d /c "`"$visualStudio\VC\Auxiliary\Build\vcvars64.bat`" >nul && set" | ForEach-Object {
    $name, $value = $_ -split '=', 2
    Set-Item -LiteralPath "env:$name" -Value $value
}
if (-not $env:VCToolsVersion) { throw 'Environnement Visual C++ indisponible (vcvars64.bat).' }
$env:PATH = "$env:PATH;$path"
$env:VCPKG_ROOT = $vcpkg

Push-Location $PSScriptRoot
try {
    Invoke-Tool cmake (@('--preset', 'release') + $CMakeArguments)
    # Always whole: the digest of the sources in the DLL vouches for all of it.
    Invoke-Tool cmake @('--build', '--preset', 'release', '--clean-first')
    Invoke-Tool ctest @('--preset', 'release')

    # Only what Windows and the Visual C++ runtime provide: any other DLL would be missing from the mod.
    $dll = Join-Path $PSScriptRoot '../../work/skse/build/SkyshardsQuestMarkers.dll'
    $dump = Invoke-Tool dumpbin @('/nologo', '/dependents', '/exports', $dll)
    $foreign = $dump | Select-String -Pattern '^\s+(\S+\.dll)$' | ForEach-Object { $_.Matches[0].Groups[1].Value } |
        Where-Object { $_ -notmatch '^(api-ms-win-.*|MSVCP140.*|VCRUNTIME140.*|(ADVAPI32|bcrypt|d3d11|D3DCOMPILER_47|dbghelp|dxgi|KERNEL32|ole32|SHELL32|USER32|VERSION|WS2_32))\.dll$' }
    if ($foreign) { throw "DLL non fournie par Windows : $($foreign -join ', ')." }
    foreach ($export in 'SKSEPlugin_Load', 'SKSEPlugin_Query', 'SKSEPlugin_Version') {
        if (-not ($dump | Select-String -SimpleMatch $export)) { throw "$export n'est pas exporté." }
    }
    Get-Item $dll | Select-Object FullName, Length
}
finally {
    Pop-Location
}
