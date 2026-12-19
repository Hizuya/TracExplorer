param(
    [Parameter(Mandatory = $true)][string]$Template,
    [Parameter(Mandatory = $true)][string]$OutputFile
)

$ErrorActionPreference = 'Stop'

$buildRevision = '91'
$content = [IO.File]::ReadAllText($Template).Replace('$BUILD_REVISION$', $buildRevision)
[IO.File]::WriteAllText($OutputFile, $content, [Text.UTF8Encoding]::new($true))
