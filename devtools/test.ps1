# Use the project test environment without changing the active Python installation.
$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
$python = Join-Path $root "work\test-venv\Scripts\python.exe"
if (-not (Test-Path -LiteralPath $python -PathType Leaf)) {
    $python = (Get-Command python -CommandType Application | Select-Object -First 1).Source
}
$previousUtf8 = $env:PYTHONUTF8
$previousPlugins = $env:PYTEST_DISABLE_PLUGIN_AUTOLOAD
$previousPath = $env:PYTHONPATH
$previousUnityRoot = $env:D2P_UNITY_HUB_ROOT
$previousBlenderZip = $env:D2P_TEST_BLENDER_ZIP
Push-Location -LiteralPath $root
try {
    $env:PYTHONUTF8 = "1"
    $env:PYTEST_DISABLE_PLUGIN_AUTOLOAD = "1"
    $env:PYTHONPATH = $null
    # Fallback for detection and explicitly requested fork test exports. Never shadow a normal 2022.3 install or
    # override an explicit path, even if a stale test directory remains.
    $fork = ($args -notcontains "original") -and ($args -notcontains "--specimen-set=original")
    $forkUnity = $fork -and ($args -contains "--allow-unity")
    if ($fork -and ($args -contains "--require-specimens") -and -not $previousBlenderZip) {
        $zip = Join-Path $root "work\fork-qa\downloads\blender-4.3.2-windows-x64.zip"
        if (Test-Path -LiteralPath $zip -PathType Leaf) { $env:D2P_TEST_BLENDER_ZIP = $zip }
    }
    $inspect = ($args -contains "--require-specimens") -and ($args -notcontains "--allow-unity")
    if (($inspect -or $forkUnity) -and -not $previousUnityRoot) {
        $testEditors = Join-Path $root "work\test-unity"
        $hubEditors = Join-Path $env:ProgramFiles "Unity\Hub\Editor"
        $editor = "2022.3.*\Editor\Unity.exe"
        if ((Test-Path -Path (Join-Path $testEditors $editor) -PathType Leaf) -and
            -not (Test-Path -Path (Join-Path $hubEditors $editor) -PathType Leaf)) {
            $env:D2P_UNITY_HUB_ROOT = $testEditors
        }
    }
    & $python -c "import pytest, numpy, PIL, lupa.lua54"
    if ($LASTEXITCODE) { throw "Install requirements-test.txt in work\test-venv first. See BUILD.md." }
    if ($args.Count -eq 0) { & $python -m pytest tests -q -rs }
    else { & $python -m pytest @args }
    $code = $LASTEXITCODE
}
finally {
    Pop-Location
    $env:PYTHONUTF8 = $previousUtf8
    $env:PYTEST_DISABLE_PLUGIN_AUTOLOAD = $previousPlugins
    $env:PYTHONPATH = $previousPath
    $env:D2P_UNITY_HUB_ROOT = $previousUnityRoot
    $env:D2P_TEST_BLENDER_ZIP = $previousBlenderZip
}
exit $code
