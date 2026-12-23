param(
    [Parameter(Mandatory = $true)]
    [string] $MsiPath
)

$ErrorActionPreference = 'Stop'
$installer = New-Object -ComObject WindowsInstaller.Installer
$database = $installer.OpenDatabase((Resolve-Path -LiteralPath $MsiPath).Path, 0)

function Get-Rows([string] $query, [int] $count) {
    $view = $database.OpenView($query)
    [void] $view.Execute()
    try {
        while ($record = $view.Fetch()) {
            $values = @()
            for ($index = 1; $index -le $count; $index++) {
                $values += $record.StringData($index)
            }
            ,$values
        }
    }
    finally { [void] $view.Close() }
}

function Assert-True([bool] $condition, [string] $message) {
    if (-not $condition) { throw $message }
}

$properties = @{}
foreach ($row in Get-Rows 'SELECT `Property`,`Value` FROM `Property`' 2) {
    $properties[$row[0]] = $row[1]
}
$legacyCode = '{BE3717B5-4EAC-4D7D-BA75-C5B0E3D83782}'
$forkCode = $properties['UpgradeCode'].ToUpperInvariant()
Assert-True ($forkCode -ne $legacyCode) 'The fork must use its own UpgradeCode.'
Assert-True (('{' + $properties['TracExplorerLegacyUpgradeCode'].Trim('{}') + '}').ToUpperInvariant() -eq $legacyCode) 'The original UpgradeCode must be used for legacy detection.'

$upgrades = @{}
foreach ($row in Get-Rows 'SELECT `UpgradeCode`,`VersionMin`,`VersionMax`,`Attributes`,`ActionProperty` FROM `Upgrade`' 5) {
    $upgrades[$row[4]] = @{ Code = $row[0].ToUpperInvariant(); Min = $row[1]; Max = $row[2]; Flags = [int]$row[3] }
}
foreach ($name in @('PREVIOUSVERSIONSINSTALLED', 'LEGACYFORKINSTALLED', 'NEWPRODUCTFOUND', 'LEGACYFORKNEWER')) {
    Assert-True ($upgrades.ContainsKey($name)) "Missing Upgrade row: $name"
}
Assert-True ($upgrades['PREVIOUSVERSIONSINSTALLED'].Code -eq $forkCode) 'The fork update row must use the fork UpgradeCode.'
Assert-True ($upgrades['LEGACYFORKINSTALLED'].Code -eq $legacyCode -and $upgrades['LEGACYFORKINSTALLED'].Min -eq '0.3.0') 'The old-series fork update row is incorrect.'
foreach ($name in @('PREVIOUSVERSIONSINSTALLED', 'LEGACYFORKINSTALLED')) {
    $row = $upgrades[$name]
    Assert-True ($row.Max -eq $properties['ProductVersion'] -and ($row.Flags -band 512) -ne 0 -and ($row.Flags -band 1) -ne 0 -and ($row.Flags -band 2) -eq 0) "$name must update the same version and migrate feature states."
}
Assert-True ($upgrades['NEWPRODUCTFOUND'].Code -eq $forkCode -and $upgrades['LEGACYFORKNEWER'].Code -eq $legacyCode) 'Newer-version detection must cover both series.'

$shortcuts = @(Get-Rows 'SELECT `Shortcut`,`Directory_`,`Target` FROM `Shortcut`' 3)
Assert-True ($shortcuts.Count -eq 1 -and $shortcuts[0][0] -eq 'TracExplorerDesktopShortcut' -and $shortcuts[0][1] -eq 'ProgramMenuFolder' -and $shortcuts[0][2] -eq '[#TracExplorerDesktopExe]') 'The desktop shortcut must be the only shortcut, directly in the Start menu.'
$tables = @(Get-Rows 'SELECT `Name` FROM `_Tables`' 1)
Assert-True (-not ($tables | Where-Object { $_[0] -eq 'WixInternetShortcut' })) 'The old online documentation shortcut must not be present.'
$directories = @(Get-Rows 'SELECT `Directory` FROM `Directory`' 1)
Assert-True (-not ($directories | Where-Object { $_[0] -eq 'ApplicationProgramsFolder' })) 'The old Start menu group must not be present.'

foreach ($table in @('InstallUISequence', 'InstallExecuteSequence')) {
    $actions = @{}
    foreach ($row in Get-Rows ("SELECT ``Action``,``Condition`` FROM ``$table``") 2) { $actions[$row[0]] = $row[1] }
    Assert-True ($actions.ContainsKey('FindLegacyTracExplorer') -and $actions.ContainsKey('RequireLegacyTracExplorerUninstalled') -and $actions.ContainsKey('MigrateFeatureStates')) "$table is missing detection or feature migration."
    Assert-True ($actions['PreventDowngrading'] -match 'NEWPRODUCTFOUND' -and $actions['PreventDowngrading'] -match 'LEGACYFORKNEWER') "$table must block newer versions from either series."
    if ($table -eq 'InstallExecuteSequence') {
        Assert-True ($actions['RemoveExistingProducts'] -match 'PREVIOUSVERSIONSINSTALLED' -and $actions['RemoveExistingProducts'] -match 'LEGACYFORKINSTALLED') 'Both fork series must be removed during upgrade.'
    }
}
Write-Output 'Installer database checks passed.'
