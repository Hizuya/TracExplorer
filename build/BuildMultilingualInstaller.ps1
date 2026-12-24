param(
    [Parameter(Mandatory = $true)][string]$Torch,
    [Parameter(Mandatory = $true)][string]$EnglishMsi,
    [Parameter(Mandatory = $true)][string]$JapaneseMsi,
    [Parameter(Mandatory = $true)][string]$OutputMsi,
    [Parameter(Mandatory = $true)][string]$WorkDirectory
)

$ErrorActionPreference = 'Stop'
New-Item -ItemType Directory -Force -Path $WorkDirectory, (Split-Path -Parent $OutputMsi) | Out-Null
$english = (Resolve-Path -LiteralPath $EnglishMsi).Path
$japanese = (Resolve-Path -LiteralPath $JapaneseMsi).Path
$target = [System.IO.Path]::GetFullPath($OutputMsi)
$work = (Resolve-Path -LiteralPath $WorkDirectory).Path
$normalizedJapanese = Join-Path $work 'ja-JP.msi'
$transform = Join-Path $work '1041.mst'
$package = Join-Path $work 'TracExplorer.multilingual.msi'
Copy-Item -LiteralPath $japanese -Destination $normalizedJapanese -Force

$installer = New-Object -ComObject WindowsInstaller.Installer
$englishDb = $installer.OpenDatabase($english, 0)
$view = $englishDb.OpenView('SELECT `Value` FROM `Property` WHERE `Property` = ''ProductCode''')
$view.Execute()
$englishRecord = $view.Fetch()
$productCode = $englishRecord.StringData(1)
$view.Close()
[void][Runtime.InteropServices.Marshal]::FinalReleaseComObject($englishRecord)
[void][Runtime.InteropServices.Marshal]::FinalReleaseComObject($view)
[void][Runtime.InteropServices.Marshal]::FinalReleaseComObject($englishDb)

# The two localized builds can receive different generated ProductCodes. A language
# transform must retain the English package's product identity.
$db = $installer.OpenDatabase($normalizedJapanese, 1)
$view = $db.OpenView('UPDATE `Property` SET `Value` = ? WHERE `Property` = ''ProductCode''')
$record = $installer.CreateRecord(1)
$record.StringData(1) = $productCode
$view.Execute($record)
$view.Close()
$db.Commit()
[void][Runtime.InteropServices.Marshal]::FinalReleaseComObject($record)
[void][Runtime.InteropServices.Marshal]::FinalReleaseComObject($view)
[void][Runtime.InteropServices.Marshal]::FinalReleaseComObject($db)

& $Torch -nologo -t language $english $normalizedJapanese -out $transform
if ($LASTEXITCODE -ne 0) { throw "torch failed with exit code $LASTEXITCODE" }
Copy-Item -LiteralPath $english -Destination $package -Force
$db = $installer.OpenDatabase($package, 1)
$view = $db.OpenView('SELECT `Name`, `Data` FROM `_Storages`')
$record = $installer.CreateRecord(2)
$record.StringData(1) = '1041'
$record.SetStream(2, $transform)
$view.Execute()
$view.Modify(1, $record)
$view.Close()
$db.Commit()
[void][Runtime.InteropServices.Marshal]::FinalReleaseComObject($record)
[void][Runtime.InteropServices.Marshal]::FinalReleaseComObject($view)
[void][Runtime.InteropServices.Marshal]::FinalReleaseComObject($db)
$summary = $installer.SummaryInformation($package, 1)
$summary.Property(7) = 'x64;1033,1041'
$summary.Persist()
[void][Runtime.InteropServices.Marshal]::FinalReleaseComObject($summary)
Move-Item -LiteralPath $package -Destination $target -Force
Write-Host "Multilingual installer: $target"
