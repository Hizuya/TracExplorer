param(
    [Parameter(Mandatory = $true)][string]$Template,
    [Parameter(Mandatory = $true)][string]$OutputFile,
    [Parameter(Mandatory = $true)][string]$Version,
    [Parameter(Mandatory = $true)][string]$Description,
    [Parameter(Mandatory = $true)][string]$Copyright,
    [Parameter(Mandatory = $true)][string]$Configuration
)

$ErrorActionPreference = 'Stop'

$content = [IO.File]::ReadAllText($Template).Replace('$BINARY_VERSION$', $Version).Replace('$DESCRIPTION$', $Description).Replace('$COPYRIGHT$', $Copyright).Replace('$CONFIGURATION$', $Configuration)
[IO.File]::WriteAllText($OutputFile, $content, [Text.UTF8Encoding]::new($true))
