# MyNewProject

A PowerShell binary module sample that demonstrates how to isolate assembly
dependencies using a custom `AssemblyLoadContext` combined with the
`AssemblyLoadContext.Default.Resolving` event.

This sample follows the same technique documented in
[Resolving-Event-with-ALC](../Resolving-Event-with-ALC/), but packaged as a
self-contained starter project you can clone and adapt.

## Layout

```
MyNewProject
├── build.ps1                   # Top-level build script
├── nuget.config                # NuGet feeds (points to the shared local packages)
└── src
    └── MyNewProject
        ├── MyNewProject.psd1   # Module manifest
        ├── MyNewProject.sln    # Solution file
        ├── build.ps1           # Per-module build script
        ├── Commands           # Cmdlet + custom ALC
        │   ├── Command.cs
        │   ├── CustomALC.cs
        │   └── MyNewProject.Commands.csproj
        └── LocalDependency    # Utility assembly used by the cmdlet
            ├── LocalDependency.cs
            └── LocalDependency.csproj
```

After a successful build, the module is staged in `./bin/MyNewProject` and
takes the following on-disk shape:

```
MyNewProject
│   MyNewProject.Commands.dll
│   LocalDependency.dll
│   MyNewProject.psd1
│
└───Dependencies
        SharedDependency.dll
```

The conflicting dependency `SharedDependency.dll` is intentionally moved to a
`Dependencies` subfolder so the default loader never picks it up — only the
custom ALC will resolve it.

## Building

Requires the .NET SDK 6.0.100 or newer.

```powershell
./build.ps1
```

The published module appears under `./bin/MyNewProject`.

## Usage

```powershell
Import-Module ./bin/MyNewProject/MyNewProject.psd1

Invoke-MyNewProject -UseSharedDependency
Invoke-MyNewProject -UseLocalDependency
```

The first call triggers a direct load of `SharedDependency.dll`. The second
call goes through `LocalDependency.dll`, which in turn requests
`SharedDependency.dll`. In both cases the request is intercepted by the
`Resolving` handler in `CustomALC.cs` and served from the singleton
`AssemblyLoadContext`.

## How it works

1. `ModuleInit.OnImport` registers a handler on
   `AssemblyLoadContext.Default.Resolving` when the nested module is loaded.
2. The handler only reacts to the exact version of `SharedDependency` this
   module depends on, delegating to a singleton `MyNewProjectAlc` instance.
3. `MyNewProjectAlc` loads the assembly from the `Dependencies` folder using
   `LoadFromAssemblyPath`, which keeps it out of the default load context and
   prevents type-identity conflicts with other modules that load a different
   version of `SharedDependency`.
4. `ModuleInit.OnRemove` unregisters the handler when the module is unloaded.

See the [parent sample's README](../Resolving-Event-with-ALC/README.md) for an
extended discussion of the limitations of this approach.
