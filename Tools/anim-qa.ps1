# QA de animación del campista (Docs/animacion-ik/manual-calidad.md, pruebas 1-13 de la sección 2.4).
# Lanza Unity en batchmode sobre este proyecto: primero la prueba 1 (EditMode, importación) y después las pruebas 2-13 en
# Play mode (escena creada en runtime, nada se guarda). No corre si el editor tiene el proyecto abierto (Temp/UnityLockfile).
# Salidas: Logs/anim-qa/<fecha_hora>/ (CSV por prueba, .md por prueba, resumen.md, tiras/*.png, resultados XML y logs).
# Uso: pwsh Tools/anim-qa.ps1 [-Filter T04] [-NoGraphics] [-SkipEditMode] [-NoIK] [-UnityPath "..."]
# -NoIK: CamperIK queda desactivado en el rig (separa los pops de mezcla del Animator de los del IK); salida con sufijo _noik.
param(
    [string]$UnityPath = "C:\Program Files\Unity\Hub\Editor\6000.3.15f1\Editor\Unity.exe",
    [string]$Filter = "",
    [switch]$NoGraphics,
    [switch]$SkipEditMode,
    [switch]$NoIK
)

$project = (Resolve-Path (Join-Path $PSScriptRoot "..")).Path
$lock = Join-Path $project "Temp\UnityLockfile"
if (Test-Path $lock) {
    Write-Host "El editor tiene el proyecto abierto (Temp/UnityLockfile). Ciérralo o corre las pruebas desde el Test Runner del editor." -ForegroundColor Yellow
    exit 2
}
if (-not (Test-Path $UnityPath)) {
    Write-Host "No se encontró Unity en $UnityPath" -ForegroundColor Red
    exit 2
}

$out = Join-Path $project ("Logs\anim-qa\" + (Get-Date -Format "yyyy-MM-dd_HHmm") + $(if ($NoIK) { "_noik" } else { "" }))
New-Item -ItemType Directory -Force $out | Out-Null
$env:ANIM_QA_OUT = $out
$env:ANIM_QA_NOIK = $(if ($NoIK) { "1" } else { "0" })
$graphics = @()
if ($NoGraphics) { $graphics = @("-nographics") }   # sin -nographics se generan las tiras PNG

$exitCodes = @{}
if (-not $SkipEditMode) {
    Write-Host "Prueba 1 (EditMode, importación)..." -ForegroundColor Cyan
    & $UnityPath -batchmode @graphics -projectPath "$project" -runTests -testPlatform EditMode `
        -testFilter "BetterTogether.Tests.CamperAnimImportTests" `
        -testResults (Join-Path $out "editmode-results.xml") -logFile (Join-Path $out "editmode.log") | Out-Null
    $exitCodes["EditMode"] = $LASTEXITCODE
}

$playFilter = "BetterTogether.Tests.CamperAnimQaTests"
if ($Filter) { $playFilter = "$playFilter.$Filter" }
Write-Host "Pruebas 2-13 (Play mode)... puede tardar varios minutos." -ForegroundColor Cyan
& $UnityPath -batchmode @graphics -projectPath "$project" -runTests -testPlatform PlayMode `
    -testFilter $playFilter `
    -testResults (Join-Path $out "playmode-results.xml") -logFile (Join-Path $out "playmode.log") | Out-Null
$exitCodes["PlayMode"] = $LASTEXITCODE

foreach ($k in $exitCodes.Keys) {
    $code = $exitCodes[$k]
    $text = switch ($code) { 0 { "todo aprueba" } 2 { "hay pruebas en rojo (métricas fuera de umbral)" } 3 { "error de ejecución (ver log)" } default { "código $code" } }
    Write-Host ("{0}: {1}" -f $k, $text)
}
$summary = Join-Path $out "resumen.md"
if (Test-Path $summary) { Write-Host "Resumen: $summary" -ForegroundColor Green } else { Write-Host "No se generó resumen.md; revisa $out\playmode.log" -ForegroundColor Yellow }
if ($exitCodes.Values | Where-Object { $_ -ne 0 }) { exit 1 }
exit 0
