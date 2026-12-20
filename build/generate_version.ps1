param(
    [Parameter(Mandatory = $true)][string]$Template,
    [Parameter(Mandatory = $true)][string]$OutputFile,
    [Parameter(Mandatory = $true)][string]$Version
)

$ErrorActionPreference = 'Stop'

$content = [IO.File]::ReadAllText($Template).Replace('$BINARY_VERSION$', $Version)
[IO.File]::WriteAllText($OutputFile, $content, [Text.UTF8Encoding]::new($true))
