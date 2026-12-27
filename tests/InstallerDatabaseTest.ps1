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
Assert-True (-not $properties.ContainsKey('ARPNOMODIFY')) 'The installed product must allow feature changes.'
Assert-True (-not $properties.ContainsKey('ARPNOREPAIR')) 'The installed product must allow repair.'
$uiActions = @{}
foreach ($row in Get-Rows 'SELECT `Action`,`Condition`,`Sequence` FROM `InstallUISequence`' 3) {
    $uiActions[$row[0]] = @{ Condition = $row[1]; Sequence = [int]$row[2] }
}
$maintenance = $uiActions['MaintenanceOptionsDlg']
Assert-True ($maintenance.Condition -eq 'Installed AND NOT RESUME AND NOT Preselected AND NOT PATCH' -and
    $maintenance.Sequence -gt $uiActions['CostFinalize'].Sequence -and
    $maintenance.Sequence -lt $uiActions['ProgressDlg'].Sequence -and
    $uiActions['MaintenanceWelcomeDlg'].Condition -eq '0') 'Maintenance must open the options page directly after costing.'
Assert-True ($uiActions['UserExit'].Sequence -eq -2 -and
    $uiActions['UserExit'].Condition -eq 'NOT TracExplorerCancelMaintenance' -and
    $uiActions['ExitDialog'].Sequence -eq -1 -and -not $uiActions['ExitDialog'].Condition) 'Only cancellation from the maintenance options should skip the exit page.'

$controlEvents = @(Get-Rows 'SELECT `Dialog_`,`Control_`,`Event`,`Argument`,`Ordering` FROM `ControlEvent`' 5)
$changeRoutes = @($controlEvents | Where-Object {
    $_[0] -eq 'MaintenanceOptionsDlg' -and $_[1] -eq 'ChangeButton' -and $_[2] -eq 'NewDialog' -and $_[3] -eq 'CustomizeDlg'
})
Assert-True ($changeRoutes.Count -eq 1) 'The maintenance Change button must open feature selection.'
$repairModes = @($controlEvents | Where-Object {
    $_[0] -eq 'MaintenanceOptionsDlg' -and $_[1] -eq 'RepairButton' -and $_[2] -eq '[WixUI_InstallMode]' -and $_[3] -eq 'Repair'
})
$repairRoute = @($controlEvents | Where-Object {
    $_[0] -eq 'MaintenanceOptionsDlg' -and $_[1] -eq 'RepairButton' -and $_[2] -eq 'NewDialog' -and $_[3] -eq 'VerifyRepairDlg'
})
$repairModesOnConfirm = @($controlEvents | Where-Object {
    $_[0] -eq 'VerifyRepairDlg' -and $_[1] -eq 'Confirm' -and $_[2] -eq 'ReinstallMode' -and $_[3] -eq 'ecmus'
})
$repairFeatures = @($controlEvents | Where-Object {
    $_[0] -eq 'VerifyRepairDlg' -and $_[1] -eq 'Confirm' -and $_[2] -eq 'Reinstall' -and $_[3] -eq 'All'
})
Assert-True ($repairModes.Count -eq 1 -and $repairRoute.Count -eq 1 -and
    $repairModesOnConfirm.Count -eq 1 -and $repairFeatures.Count -eq 1) 'Maintenance Repair must reinstall the installed features.'
$verifyChange = @($controlEvents | Where-Object {
    $_[0] -eq 'CustomizeDlg' -and $_[1] -eq 'Next' -and $_[2] -eq 'NewDialog' -and $_[3] -eq 'VerifyChangeDlg'
})
$verifyRemove = @($controlEvents | Where-Object {
    $_[0] -eq 'MaintenanceOptionsDlg' -and $_[1] -eq 'RemoveButton' -and $_[2] -eq 'NewDialog' -and $_[3] -eq 'VerifyRemoveDlg'
})
$removeProduct = @($controlEvents | Where-Object {
    $_[0] -eq 'VerifyRemoveDlg' -and $_[1] -eq 'Confirm' -and $_[2] -eq 'Remove' -and $_[3] -eq 'All'
})
Assert-True ($verifyChange.Count -eq 1 -and $verifyRemove.Count -eq 1 -and $removeProduct.Count -eq 1) 'Change and removal must use the confirmation pages.'

$confirmationBackTargets = @{
    VerifyUpgradeDlg = 'LicenseAgreementDlg'
    VerifyRepairDlg = 'MaintenanceOptionsDlg'
    VerifyChangeDlg = 'CustomizeDlg'
    VerifyRemoveDlg = 'MaintenanceOptionsDlg'
}
$buttonLayout = @{}
$forwardButtons = @('Next', 'Finish', 'Confirm', 'Install', 'InstallNoShield', 'Update', 'UpdateNoShield',
    'Change', 'ChangeNoShield', 'Repair', 'Remove', 'RemoveNoShield')
foreach ($row in Get-Rows 'SELECT `Dialog_`,`Control`,`X`,`Y`,`Width`,`Height` FROM `Control` WHERE `Type` = ''PushButton'' AND `Y` = 243' 6) {
    $name = "$($row[0])/$($row[1])"
    $geometry = $row[2..5] -join ','
    $buttonLayout[$name] = $geometry
    if ($row[1] -eq 'Back') {
        Assert-True ($geometry -eq '164,243,64,17') "$name must use the common Back button position and size."
    }
    if ($row[1] -in $forwardButtons) {
        Assert-True ($geometry -eq '228,243,64,17') "$name must use the common forward button position and size."
    }
}
Assert-True ($buttonLayout['CustomizeDlg/Reset'] -eq '10,243,52,17' -and
    $buttonLayout['CustomizeDlg/DiskCost'] -eq '70,243,80,17') 'Feature selection must fit the secondary buttons beside the common navigation buttons.'
Assert-True ($buttonLayout['LicenseAgreementDlg/Print'] -eq '94,243,56,17') 'Print must leave the same gap before Back as Disk Usage.'
foreach ($dialog in $confirmationBackTargets.Keys) {
    $backRoute = @($controlEvents | Where-Object {
        $_[0] -eq $dialog -and $_[1] -eq 'Back' -and $_[2] -eq 'NewDialog' -and $_[3] -eq $confirmationBackTargets[$dialog]
    })
    Assert-True ($backRoute.Count -eq 1) "$dialog must return to its preceding page."
    Assert-True ($buttonLayout["$dialog/Back"] -and $buttonLayout["$dialog/Confirm"] -and $buttonLayout["$dialog/Cancel"] -and
        $buttonLayout["$dialog/Back"] -eq $buttonLayout['LicenseAgreementDlg/Back'] -and
        $buttonLayout["$dialog/Confirm"] -eq $buttonLayout['LicenseAgreementDlg/Next'] -and
        $buttonLayout["$dialog/Cancel"] -eq $buttonLayout['LicenseAgreementDlg/Cancel']) "$dialog must match the license page button positions and sizes."
}
$cancelRoutes = @{}
foreach ($row in $controlEvents | Where-Object { $_[0] -eq 'CancelMaintenanceDlg' }) {
    $cancelRoutes["$($row[1]):$($row[2])"] = $row
}
$markCancel = $cancelRoutes['Yes:[TracExplorerCancelMaintenance]']
$exitCancel = $cancelRoutes['Yes:EndDialog']
Assert-True ($markCancel[3] -eq '1' -and $exitCancel[3] -eq 'Exit' -and [int]$markCancel[4] -lt [int]$exitCancel[4] -and
    $cancelRoutes['No:EndDialog'][3] -eq 'Return') 'Confirming maintenance cancellation must exit, and declining must return to the options.'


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

$vsixInstallActions = @(Get-Rows 'SELECT `Action`,`Source`,`Target` FROM `CustomAction`' 3 | Where-Object {
    $_[1] -eq 'TracExplorerVsixInstaller' -and $_[2] -match '^/q\s+"\[#VSTracVsixFile\]"$'
})
Assert-True ($vsixInstallActions.Count -eq 1) 'VSTrac must use VSIXInstaller with built-in repair enabled.'

foreach ($table in @('InstallUISequence', 'InstallExecuteSequence')) {
    $actions = @{}
    foreach ($row in Get-Rows ("SELECT ``Action``,``Condition`` FROM ``$table``") 2) { $actions[$row[0]] = $row[1] }
    Assert-True ($actions.ContainsKey('FindLegacyTracExplorer') -and $actions.ContainsKey('RequireLegacyTracExplorerUninstalled') -and $actions.ContainsKey('MigrateFeatureStates')) "$table is missing detection or feature migration."
    Assert-True ($actions['PreventDowngrading'] -match 'NEWPRODUCTFOUND' -and $actions['PreventDowngrading'] -match 'LEGACYFORKNEWER') "$table must block newer versions from either series."
    if ($table -eq 'InstallExecuteSequence') {
        Assert-True ($actions['RemoveExistingProducts'] -match 'PREVIOUSVERSIONSINSTALLED' -and $actions['RemoveExistingProducts'] -match 'LEGACYFORKINSTALLED') 'Both fork series must be removed during upgrade.'
        Assert-True ($actions[$vsixInstallActions[0][0]] -match '^NOT ALLUSERS AND \$VSTracVsix\s*=\s*3$') 'The VSIX installation action must also run when VSTrac is reinstalled during repair.'
    }
}
$licenseRoutes = @(Get-Rows 'SELECT `Dialog_`,`Control_`,`Event`,`Argument`,`Condition`,`Ordering` FROM `ControlEvent`' 6 |
    Where-Object { $_[0] -eq 'LicenseAgreementDlg' -and $_[1] -eq 'Next' -and $_[2] -eq 'NewDialog' })
$upgradeRoute = $licenseRoutes | Where-Object { $_[3] -eq 'VerifyUpgradeDlg' }
$installRoute = $licenseRoutes | Where-Object { $_[3] -eq 'SetupTypeDlg' }
Assert-True ($installRoute -and $upgradeRoute -and [int]$upgradeRoute[5] -gt [int]$installRoute[5]) 'The upgrade confirmation must take precedence over the setup type dialog.'
Assert-True ($upgradeRoute[4] -eq 'LicenseAccepted = "1" AND NOT Installed AND NOT PATCH AND (PREVIOUSVERSIONSINSTALLED OR LEGACYFORKINSTALLED)') 'Only eligible upgrades should skip the setup type dialog.'
$upgradeControls = @(Get-Rows 'SELECT `Dialog_`,`Control`,`Type`,`Text` FROM `Control`' 4 |
    Where-Object { $_[0] -eq 'VerifyUpgradeDlg' })
Assert-True (-not ($upgradeControls | Where-Object { $_[2] -notin @('Bitmap', 'Line', 'Text', 'PushButton') })) 'The upgrade confirmation must not offer feature inputs.'

$desktopUpgradeCondition = @(Get-Rows 'SELECT `Feature_`,`Level`,`Condition` FROM `Condition`' 3 |
    Where-Object { $_[0] -eq 'Desktop' -and $_[1] -eq '1001' })
Assert-True ($desktopUpgradeCondition.Count -eq 1 -and $desktopUpgradeCondition[0][2] -eq 'LEGACYFORKINSTALLED AND NOT PREVIOUSVERSIONSINSTALLED') 'Desktop must remain opt-in when upgrading old-series installations.'

Write-Output 'Installer database checks passed.'
