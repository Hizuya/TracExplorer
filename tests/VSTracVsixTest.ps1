param(
    [Parameter(Mandatory = $true)]
    [string] $VsixPath
)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.IO.Compression.FileSystem
$archive = [IO.Compression.ZipFile]::OpenRead((Resolve-Path -LiteralPath $VsixPath).Path)
try {
    function Read-Entry([string] $name) {
        $entry = $archive.GetEntry($name)
        if ($null -eq $entry) { throw "Missing VSIX entry: $name" }
        $reader = New-Object IO.StreamReader($entry.Open())
        try { return $reader.ReadToEnd() }
        finally { $reader.Dispose() }
    }

    $pkgdef = Read-Entry 'TracExplorer.VSTrac.pkgdef'
    if ($pkgdef -notmatch '(?m)^"CodeBase"="\$PackageFolder\$\\TracExplorer\.VSTrac\.dll"\s*$') {
        throw 'VSTracPackage must be registered with the DLL codebase.'
    }
    $settings = (Read-Entry '.vsextension/settingsRegistration.json') | ConvertFrom-Json
    $browser = $settings.properties.'tracExplorer.browser'
    if ($browser.default -ne 'internal' -or @($browser.enum).Count -ne 2 -or
        'internal' -notin $browser.enum -or 'external' -notin $browser.enum) {
        throw 'The browser setting must register internal and external values with internal as the default.'
    }
    Write-Host 'VSTrac VSIX checks passed.'
}
finally { $archive.Dispose() }