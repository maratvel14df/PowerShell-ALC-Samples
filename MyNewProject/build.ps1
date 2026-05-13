param(
    [ValidateSet('Debug', 'Release')]
    [string] $Configuration = 'Debug'
)

$target = Join-Path $PSScriptRoot 'bin'
if (Test-Path $target) {
    Remove-Item $target -Recurse -Force
}
$null = New-Item -ItemType Directory $target

$module = Join-Path $PSScriptRoot 'src' 'MyNewProject'
& "$module/build.ps1" -Configuration $Configuration
if ($?) {
    $source = Join-Path $module 'bin' 'MyNewProject'
    Copy-Item $source -Recurse $target
    Write-Host "`nMyNewProject published to '$target'" -ForegroundColor Green
}
