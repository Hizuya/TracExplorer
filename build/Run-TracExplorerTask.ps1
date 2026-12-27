param(
    [Parameter(Mandatory = $true)]
    [ValidateSet('Desktop', 'TSVNTrac', 'VSTrac', 'AutomatedTests', 'Packages')]
    [string] $Task,

    [ValidateSet('SelectTickets', 'ProviderOptions')]
    [string] $TSVNMode = 'SelectTickets'
)

$ErrorActionPreference = 'Stop'
$repo = Split-Path -Parent $PSScriptRoot
$source = Join-Path $repo 'src'
$solution = Join-Path $source 'TracExplorer2026.sln'
$transcriptStarted = $false
$exitCode = 0

function Get-ProjectFile([string] $name) {
    Join-Path $source "$name\$name.csproj"
}

function Invoke-External([string] $file, [string[]] $arguments) {
    Write-Host ""
    Write-Host "Running: $([IO.Path]::GetFileName($file)) $($arguments -join ' ')"
    # Native tools may use stderr for progress. Use their exit code to detect failure.
    $ErrorActionPreference = 'Continue'
    & $file @arguments
    if ($LASTEXITCODE -ne 0) {
        throw "$([IO.Path]::GetFileName($file)) exited with code $LASTEXITCODE."
    }
}

function Get-ProjectProperties([string] $project, [string] $configuration, [string[]] $properties) {
    # Request at least two properties so MSBuild returns structured JSON.
    $query = ($properties + 'MSBuildProjectFullPath') -join ','
    $result = & $msbuild $project "-getProperty:$query" "-p:Configuration=$configuration" '-nologo'
    if ($LASTEXITCODE -ne 0) {
        throw "MSBuild could not read properties from $project."
    }
    ($result -join [Environment]::NewLine | ConvertFrom-Json).Properties
}

function Invoke-Build([string] $project, [string] $configuration, [string[]] $options = @()) {
    Invoke-External $msbuild (@(
        $project, '-restore', '-m', '-nr:false', '-nologo', '-verbosity:minimal', "-p:Configuration=$configuration"
    ) + $options)
}

function Start-ManualCheck([string] $name, [string[]] $arguments = @()) {
    $project = Get-ProjectFile $name
    Invoke-Build $project 'Debug' @('-p:DeployExtension=false')
    $output = Get-ProjectProperties $project 'Debug' @('TargetPath')
    $launch = @{ FilePath = $output.TargetPath }
    if ($arguments.Count -gt 0) { $launch.ArgumentList = $arguments }
    Start-Process @launch
}

try {
    $taskLogs = Join-Path $repo 'obj\TaskLogs'
    $runDirectory = Join-Path $taskLogs "$((Get-Date).ToString('yyyyMMdd-HHmmss-fff'))-$Task-$PID"
    [void] [IO.Directory]::CreateDirectory($runDirectory)
    $log = Join-Path $runDirectory 'run.log'
    Start-Transcript -LiteralPath $log | Out-Null
    $transcriptStarted = $true
    Write-Host "Task: $Task"
    Write-Host "Log:  $log"

    $vswhere = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer\vswhere.exe'
    if (-not (Test-Path -LiteralPath $vswhere -PathType Leaf)) {
        throw 'Visual Studio Installer was not found.'
    }
    $components = @('Microsoft.Component.MSBuild')
    if ($Task -in @('VSTrac', 'Packages')) {
        $components += 'Microsoft.VisualStudio.Component.VSSDK'
    }
    $vstestRelativePath = 'Common7\IDE\CommonExtensions\Microsoft\TestWindow\vstest.console.exe'
    $msbuildRelativePath = 'MSBuild\Current\Bin\amd64\MSBuild.exe'
    $ErrorActionPreference = 'Continue'
    $instances = & $vswhere -prerelease -products '*' -version '[17.14,19.0)' -requires @components -format json
    $discoveryExitCode = $LASTEXITCODE
    $ErrorActionPreference = 'Stop'
    if ($discoveryExitCode -ne 0) {
        throw "vswhere exited with code $discoveryExitCode."
    }
    $candidates = $instances -join [Environment]::NewLine | ConvertFrom-Json
    $instance = $candidates | Where-Object {
        (Test-Path -LiteralPath (Join-Path $_.installationPath $msbuildRelativePath) -PathType Leaf) -and
        ($Task -ne 'AutomatedTests' -or
            (Test-Path -LiteralPath (Join-Path $_.installationPath $vstestRelativePath) -PathType Leaf))
    } | Sort-Object { [version] $_.installationVersion } -Descending | Select-Object -First 1
    if (-not $instance) {
        $required = $components -join ', '
        if ($Task -eq 'AutomatedTests') { $required += ', vstest.console.exe' }
        throw "No compatible Visual Studio installation was found. Required tools: $required."
    }

    $msbuild = Join-Path $instance.installationPath $msbuildRelativePath

    switch ($Task) {
        'Desktop' {
            Start-ManualCheck 'TracExplorer.DesktopTest'
        }
        'TSVNTrac' {
            $argument = if ($TSVNMode -eq 'ProviderOptions') { '--provider-options' } else { '--select-tickets' }
            Start-ManualCheck 'TracExplorer.TSVNTracTest' @($argument)
        }
        'VSTrac' {
            $project = Get-ProjectFile 'TracExplorer.VSTracTest'
            $test = Get-ProjectProperties $project 'Debug' @('VSSDKTargetPlatformRegRootSuffix')
            $normal = Get-ProjectProperties (Get-ProjectFile 'TracExplorer.VSTrac') 'Debug' @('VSSDKTargetPlatformRegRootSuffix')
            $suffix = $test.VSSDKTargetPlatformRegRootSuffix
            if ($suffix -notmatch '^[A-Za-z0-9][A-Za-z0-9_-]*$' -or
                $suffix -eq 'Exp' -or $suffix -eq $normal.VSSDKTargetPlatformRegRootSuffix) {
                throw 'Set VSSDKTargetPlatformRegRootSuffix in TracExplorer.VSTracTest.csproj.user to a test instance distinct from Exp and regular VSTrac.'
            }

            $devenv = Join-Path $instance.installationPath 'Common7\IDE\devenv.exe'
            if (-not (Test-Path -LiteralPath $devenv -PathType Leaf)) {
                throw "Visual Studio was not found at $devenv."
            }
            Invoke-Build $project 'Debug' @(
                '-p:DeployExtension=true',
                "-p:DeployTargetInstanceId=$($instance.instanceId)",
                "-p:VSSDKTargetPlatformRegRootSuffix=$suffix"
            )
            Start-Process -FilePath $devenv -ArgumentList @('/RootSuffix', $suffix)
        }
        'AutomatedTests' {
            $vstest = Join-Path $instance.installationPath $vstestRelativePath

            $project = Get-ProjectFile 'TracExplorer.CommonTest'
            Invoke-Build $project 'Debug' @('-p:DeployExtension=false')
            $output = Get-ProjectProperties $project 'Debug' @('TargetPath')
            Invoke-External $vstest @(
                $output.TargetPath,
                '/Platform:x64',
                '/TestCaseFilter:FullyQualifiedName!~TracExplorer.CommonTest.XmlRpcTests.',
                "/ResultsDirectory:$runDirectory",
                '/Logger:trx;LogFileName=results.trx'
            )
        }
        'Packages' {
            $buildStarted = [DateTime]::UtcNow
            Invoke-Build $solution 'Release' @('-t:Rebuild', '-p:DeployExtension=false')
            $output = Get-ProjectProperties (Get-ProjectFile 'TracExplorer.VSTrac') 'Release' @(
                'TracExplorerVersion', 'TracExplorerDistVsix'
            )
            $msi = Join-Path $repo "dist\TracExplorer-$($output.TracExplorerVersion).msi"
            $vsix = $output.TracExplorerDistVsix
            foreach ($artifact in @($msi, $vsix)) {
                if (-not $artifact -or -not (Test-Path -LiteralPath $artifact -PathType Leaf)) {
                    throw "Expected package was not created: $artifact"
                }
                if ((Get-Item -LiteralPath $artifact).LastWriteTimeUtc -lt $buildStarted) {
                    throw "Package is older than this build: $artifact"
                }
            }
            & (Join-Path $repo 'tests\InstallerDatabaseTest.ps1') -MsiPath $msi
            & (Join-Path $repo 'tests\VSTracVsixTest.ps1') -VsixPath $vsix
            Write-Host "MSI:  $msi"
            Write-Host "VSIX: $vsix"
        }
    }
    Write-Host "Task completed: $Task"
}
catch {
    $exitCode = 1
    Write-Host "Error: $($_.Exception.Message)" -ForegroundColor Red
    if ($transcriptStarted) { Write-Host "See $log for details." }
}
finally {
    if ($transcriptStarted) { Stop-Transcript | Out-Null }
}
exit $exitCode
