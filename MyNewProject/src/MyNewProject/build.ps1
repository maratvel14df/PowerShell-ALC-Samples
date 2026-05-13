param(
    [ValidateSet("Debug", "Release")]
    [string] $Configuration = "Debug"
)

dotnet publish -c $Configuration "$PSScriptRoot\MyNewProject.sln"

if ($LASTEXITCODE -eq 0) {
    $target = Join-Path $PSScriptRoot 'bin' 'MyNewProject' 'Dependencies'
    if (Test-Path $target) {
        Remove-Item $target -Recurse -Force
    }

    $null = New-Item -ItemType Directory $target
    Move-Item "$PSScriptRoot\bin\MyNewProject\SharedDependency.dll" $target
}
