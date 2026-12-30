# Makes the files of a new version. Nothing is uploaded.
#
#   .\tools\release.ps1 2.0.1
#
# Then make a release on GitHub with the tag v2.0.1 and attach every file from bin\publish\releases.
# The installed apps find it the next time they are opened. Drafts and pre-releases are not seen by them.
param([Parameter(Mandatory)][ValidatePattern('^\d+\.\d+\.\d+$')][string]$Version)

$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$appFolder = Join-Path $root 'bin\publish\app'
$releaseFolder = Join-Path $root 'bin\publish\releases'
$repository = 'https://github.com/mntbliss/leaftube-'

# The app is installed in a folder with this name. It must not be "leaftube", because that folder has the user's own data.
$packageId = 'mntbliss.leaftube'

function Assert-Success([string]$step) {
    if ($LASTEXITCODE -ne 0) { throw "$step failed" }
}

Push-Location $root
try {
    foreach ($folder in $appFolder, $releaseFolder) {
        if (Test-Path $folder) { Remove-Item $folder -Recurse -Force }
    }

    dotnet tool restore
    Assert-Success 'tool restore'

    # Self-contained, so people do not have to install .NET or the Windows App SDK.
    dotnet publish leaftube.csproj -c Release -r win-x64 -p:Platform=x64 -p:Version=$Version --self-contained true -p:WindowsAppSDKSelfContained=true -p:PublishProfile= -o $appFolder
    Assert-Success 'publish'

    # The version before this one makes a small update possible. There is none for the first release.
    dotnet vpk download github --repoUrl $repository --outputDir $releaseFolder
    if ($LASTEXITCODE -ne 0) { Write-Warning 'No earlier version found, so this update will be the full size.' }

    dotnet vpk pack --packId $packageId --packTitle leaftube --packAuthors mntbliss --packVersion $Version --runtime win-x64 --packDir $appFolder --mainExe leaftube.exe --icon Assets\AppIcon.ico --outputDir $releaseFolder
    Assert-Success 'pack'

    # The app shows this number when it is started from a build folder and not installed.
    $project = Join-Path $root 'leaftube.csproj'
    [IO.File]::WriteAllText($project, ([IO.File]::ReadAllText($project) -replace '<Version>[^<]*</Version>', "<Version>$Version</Version>"))

    # Files of the earlier version are already on GitHub.
    Get-ChildItem $releaseFolder -Filter *.nupkg | Where-Object { $_.Name -notlike "*-$Version-*" } | Remove-Item
    Get-ChildItem $releaseFolder | Select-Object Name, @{ Name = 'MB'; Expression = { [math]::Round($_.Length / 1MB, 1) } }
}
finally {
    Pop-Location
}
