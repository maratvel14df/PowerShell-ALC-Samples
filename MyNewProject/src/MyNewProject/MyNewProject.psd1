#
# Module manifest for module 'MyNewProject'
#

@{
    ModuleVersion = '0.0.1'
    GUID = '7a3f1c12-2a8e-4b6d-9c0a-1f9d5e7a4b21'
    Author = 'maratvel14df'
    Description = 'Sample PowerShell binary module that isolates assembly dependencies via a custom AssemblyLoadContext.'

    PowerShellVersion = '7.2'
    CompatiblePSEditions = @('Core')

    NestedModules = @('MyNewProject.Commands.dll')
    FunctionsToExport = @()
    CmdletsToExport = @('Invoke-MyNewProject')
    VariablesToExport = '*'
    AliasesToExport = @()
}
