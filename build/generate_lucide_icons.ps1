param(
    [Parameter(Mandatory = $true)][string]$ResvgPath,
    [switch]$Check
)

$ErrorActionPreference = 'Stop'
$toolVersion = & $ResvgPath --version
if ($LASTEXITCODE -ne 0 -or $toolVersion -notmatch '^(?:resvg )?0\.51\.0(?:\s|$)') {
    throw "Expected resvg 0.51.0, got: $toolVersion"
}
$root = Split-Path -Parent $PSScriptRoot
$sourceDir = Join-Path $root 'ext\lucide\icons'
$outputDir = Join-Path $root 'src\TracExplorer.Common\Resources\Lucide'
foreach ($size in @(16, 20, 24, 32, 40, 48, 64)) {
    $directory = Join-Path $outputDir $size
    New-Item -ItemType Directory -Force -Path $directory | Out-Null
    foreach ($svg in Get-ChildItem -LiteralPath $sourceDir -Filter '*.svg' | Sort-Object Name) {
        $output = Join-Path $directory ($svg.BaseName + '.png')
        if ($Check) {
            $temporary = [IO.Path]::GetTempFileName()
            try {
                & $ResvgPath --width $size --height $size $svg.FullName $temporary
                if ($LASTEXITCODE -ne 0) { throw "Failed to generate $output" }
                if (-not (Test-Path -LiteralPath $output) -or
                    (Get-FileHash -LiteralPath $temporary -Algorithm SHA256).Hash -ne (Get-FileHash -LiteralPath $output -Algorithm SHA256).Hash) {
                    throw "Generated icon differs: $output"
                }
            } finally { Remove-Item -LiteralPath $temporary -Force }
        } else {
            & $ResvgPath --width $size --height $size $svg.FullName $output
            if ($LASTEXITCODE -ne 0) { throw "Failed to generate $output" }
        }
    }
}
