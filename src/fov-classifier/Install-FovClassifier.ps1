param(
    [string]$Python
)

$ErrorActionPreference = 'Stop'
$environmentPath = Join-Path $env:LOCALAPPDATA '3dviewr\fov-python'
$environmentPython = Join-Path $environmentPath 'Scripts\python.exe'
$pythonCheck = "import struct, sys; sys.exit(not (sys.version_info >= (3, 10) and struct.calcsize('P') == 8))"
$dependencyCheck = "import importlib.util, sys; sys.exit(not all(importlib.util.find_spec(name) for name in ('numpy', 'cv2')))"
$importCheck = "import cv2, numpy; assert tuple(map(int, cv2.__version__.split('.')[:2])) >= (4, 8); assert numpy.lib.NumpyVersion(numpy.__version__) >= '1.24.0'"

function Test-Python([string]$Executable, [string[]]$Options) {
    if (-not $Executable) { return $false }
    & $Executable @Options -c $pythonCheck
    return $LASTEXITCODE -eq 0
}

if (-not (Test-Path -LiteralPath $environmentPython -PathType Leaf)) {
    $executable = $null
    $options = @()
    if ($Python) {
        $executable = (Get-Command $Python -CommandType Application).Source
        if (-not (Test-Python $executable $options)) {
            throw 'Use a 64-bit Python 3.10 or newer executable for -Python.'
        }
    } else {
        $launcher = Get-Command py.exe -CommandType Application -ErrorAction SilentlyContinue | Select-Object -First 1
        if ($launcher -and (Test-Python $launcher.Source @('-3'))) {
            $executable = $launcher.Source
            $options = @('-3')
        } else {
            $onPath = Get-Command python.exe -CommandType Application -ErrorAction SilentlyContinue | Select-Object -First 1
            if ($onPath -and (Test-Python $onPath.Source @())) {
                $executable = $onPath.Source
            }
        }
    }
    if (-not $executable) {
        throw 'Install 64-bit Python 3.10 or newer, then rerun this script or pass -Python with the path to python.exe.'
    }
    & $executable @options -m venv $environmentPath
    if ($LASTEXITCODE -ne 0) { throw 'Could not create the dedicated FOV Python environment.' }
}

if (-not (Test-Python $environmentPython @())) {
    throw "The dedicated FOV Python environment at $environmentPath could not start with 64-bit Python 3.10 or newer."
}

& $environmentPython -c $dependencyCheck
$needsInstall = $LASTEXITCODE -ne 0
if (-not $needsInstall) {
    & $environmentPython -c $importCheck
    $needsInstall = $LASTEXITCODE -ne 0
}

if ($needsInstall) {
    & $environmentPython -m pip install '--only-binary=:all:' 'numpy>=1.24' 'opencv-python-headless>=4.8'
    if ($LASTEXITCODE -ne 0) { throw 'Could not install the FOV classifier dependencies.' }
    & $environmentPython -c $importCheck
    if ($LASTEXITCODE -ne 0) { throw 'The CPU OpenCV and NumPy imports could not be verified.' }
}

Write-Host "FOV classifier is ready. Python: $environmentPython"
