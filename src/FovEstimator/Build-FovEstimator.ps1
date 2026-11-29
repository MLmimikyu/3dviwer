param(
    [Parameter(Mandatory = $true)]
    [string]$OutputPath,
    [string]$CompilerPath,
    [switch]$RequireCompiler
)

$ErrorActionPreference = 'Stop'
if (!$CompilerPath) { $CompilerPath = $env:FOV_ESTIMATOR_CXX }
$requestedCompiler = [bool]$CompilerPath
$compiler = $null
$environmentScript = $null
if ($requestedCompiler) {
    $compiler = Get-Command $CompilerPath -CommandType Application -ErrorAction SilentlyContinue | Select-Object -First 1
} else {
    if ($env:VSCMD_ARG_TGT_ARCH -eq 'x64') {
        $compiler = Get-Command 'cl.exe' -CommandType Application -ErrorAction SilentlyContinue | Select-Object -First 1
    }
    if (!$compiler) {
        $compiler = Get-Command 'g++.exe' -CommandType Application -ErrorAction SilentlyContinue | Select-Object -First 1
    }
    if (!$compiler) {
        $vswhere = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer\vswhere.exe'
        if (Test-Path -LiteralPath $vswhere) {
            $installation = & $vswhere -latest -products '*' -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath
            if ($installation) {
                $candidate = Join-Path $installation 'VC\Auxiliary\Build\vcvars64.bat'
                if (Test-Path -LiteralPath $candidate) { $environmentScript = $candidate }
            }
        }
    }
}
if (!$compiler -and !$environmentScript) {
    $message = 'The local FOV estimator requires Visual Studio C++ Build Tools for x64 or an x64 MinGW-w64 g++. Set FovEstimatorCompiler or FOV_ESTIMATOR_CXX to an explicit compiler path.'
    if ($RequireCompiler -or $requestedCompiler) { throw $message }
    Write-Output "warning FOV001: $message Video analysis remains available without FOV estimation."
    exit 0
}

$source = Join-Path $PSScriptRoot 'Main.cpp'
$output = [IO.Path]::GetFullPath($OutputPath)
[IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($output)) | Out-Null
if ($environmentScript) {
    $compile = 'call "' + $environmentScript + '" >nul && cl.exe /nologo /std:c++17 /W4 /WX /O2 /MT /EHsc /D_CRT_SECURE_NO_WARNINGS ' +
        '"/Fo' + $output + '.obj" "/Fe' + $output + '" "' + $source + '" /link /MACHINE:X64'
    & cmd.exe /d /c $compile
} elseif ($compiler.Name -in @('cl.exe', 'clang-cl.exe')) {
    & $compiler.Source /nologo /std:c++17 /W4 /WX /O2 /MT /EHsc /D_CRT_SECURE_NO_WARNINGS "/Fo$output.obj" "/Fe$output" $source /link /MACHINE:X64
} else {
    & $compiler.Source -m64 -std=c++17 -Os -Wall -Wextra -Werror -fno-exceptions -fno-rtti -static -s $source -o $output
}
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
