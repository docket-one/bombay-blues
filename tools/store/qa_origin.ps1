# Run from the checkout after exporting bundles. Stop with Ctrl+C.
$ErrorActionPreference = 'Stop'
Push-Location (Resolve-Path "$PSScriptRoot/../..")
try {
    python -B tools/store/store.py publish
    if ($LASTEXITCODE) {throw 'Store publication failed'}
    adb reverse tcp:18765 tcp:18765
    if ($LASTEXITCODE) {throw 'Connect one authorised phone'}
    try { python -B tools/store/store.py serve }
    finally { adb reverse --remove tcp:18765 }
} finally { Pop-Location }
