# Resolving assembly conflicts

The article [Resolving PowerShell module assembly dependency conflicts][the-article] contains great content about what this problem is, why it happens, and different ways for a module author to mitigate the issue.
The [most robust solution][most-robust-solution] described in the article leverages the `AssemblyLoadContext` to handle the loading requests of all a module's dependencies,
which makes sure the module gets the exact version of the dependency assemblies that it requests for.

This technique presents a clean solution for a module to avoid dependency conflicts.
It is used by the [Bicep PowerShell module](https://github.com/PSBicep/PSBicep),
and is also documented with a great example in Emanuel Palm's blog post: [Resolving PowerShell Module Conflicts](https://pipe.how/get-assemblyloadcontext/).

However, this technique requires the module assembly to not directly reference the dependency assemblies,
but instead, to reference a wrapper assembly which then references the dependency assemblies.
The wrapper assembly acts like a bridge, forwarding the calls from the module assembly to the dependency assemblies.
This makes it usually a non-trivial amount of work to apply this technique --

- For a new module, this would add additional complexity to the design and implementation;
- For an existing module, this would require significant refactoring.

Here I want to introduce a simplified solution to mitigate the problem,
which comes with [two limitations](#limitations) comparing to the [above solution][most-robust-solution] but requires way less effort from the module author.

## AssemblyLoadContext.Default.Resolving + AssemblyLoadContext

The use of the assembly resolving event is quite common for redirecting loading requests.
You can register an assembly resolving handler for the exact versions of your dependency assemblies,
and then leverage `AssemblyLoadContext` in the handler to deal with the loading.
With this, there is no need to have a wrapper assembly,
and the handler is guaranteed to return the same assembly instance for all the loading requests it receives for the same assembly.

> **NOTE:** Do not use `Assembly.LoadFrom` in the event handler.</br>
> That API always loads an assembly file to the default `AssemblyLoadContext`,
> which is actually the source of this assembly-conflict problem.

> **NOTE:** Do not use `Assembly.LoadFile` for the dependency isolation purpose.</br>
> This API does load an assembly to a separate `AssemblyLoadContext` instance, but assemblies loaded by
> this API are discoverable by PowerShell's type resolution code (see code [here](https://github.com/PowerShell/PowerShell/blob/918bb8c952af1d461abfc98bc709a1d359168a1c/src/System.Management.Automation/utils/ClrFacade.cs#L56-L61)).
> So, your module could run into the "_Type Identity_" issue when loading an assembly by `Assembly.LoadFile` while another module
> loads a different version of the same assembly into the default `AssemblyLoadContext`.

To leverage `AssemblyLoadContext`,
you need to create a custom `AssemblyLoadContext` class and directly use it to load assembly files.

We have the module `SampleModule` to demonstrate this solution.
The whole sample is organized as follows:

- [shared-dependency](./src/shared-dependency/): it's a project to produce different versions of NuGet packages for `SharedDependency.dll`.
  Three such packages of the versions `0.7.0`, `1.0.0`, and `1.5.0` are available under the folder [nuget-packages](./nuget-packages/).
- [SampleModule](./src/SampleModule/): it produces the `SampleModule` that uses _"`Resolving` event + custom `AssemblyLoadContext`"_ to handle the conflicting `SharedDependency.dll`.
  See its [README](./src/SampleModule/README.md) for details on the module structure and how it works.
- [ConflictWithHigherDeps](./src/HigherDependencyConflict/): it's a module that depends on a higher version of `SharedDependency.dll`
- [ConflictWithLowerDeps](./src/LowerDependencyConflict/): it's a module that depends on a lower version of `SharedDependency.dll`
- [scenario-demos](./scenario-demos/): it contains the demos for five scenarios that `SampleModule` can run into with the modules `ConflictWithHigherDeps` and `ConflictWithLowerDeps`.

To build and generate all the 3 modules needed for the demos,
run the `.\build.ps1` within this folder.

The generated modules will be placed in `.\bin`.
Please make sure `.NET SDK 6` is installed and available in `PATH` before building.
The version of the SDK should be `6.0.100` or newer.

Once the 3 modules are generated under `.\bin`,
go ahead to [scenario-demos](./scenario-demos/) to review the behaviors of `SampleModule` for those five scenarios.

## Architecture diagrams

The diagrams below illustrate how `SampleModule` isolates its `SharedDependency.dll v1.0.0` from the conflicting versions loaded by `ConflictWithHigherDeps` (1.5.0) and `ConflictWithLowerDeps` (0.7.0).

### Component overview

```mermaid
flowchart LR
    subgraph PS["PowerShell session"]
        direction TB
        subgraph DEF["Default AssemblyLoadContext"]
            direction TB
            GC["Greeting.Commands.dll<br/>(nested module, Get-Greeting)"]
            LD["LocalDependency.dll"]
            HC["ConflictWithHigherDeps.dll"]
            LC["ConflictWithLowerDeps.dll"]
            SDX["SharedDependency.dll<br/>v0.7.0 or v1.5.0<br/>(loaded by conflict modules)"]
        end
        subgraph ALC["MyAlc (custom AssemblyLoadContext)"]
            direction TB
            SD10["SharedDependency.dll v1.0.0<br/>from ./Dependencies"]
        end
        HND(["Resolving event handler<br/>matches v1.0.0.0 only"])
    end

    GC -- "OnImport()<br/>+= ResolvingHandler" --> HND
    GC -- "needs SharedDependency 1.0.0" --> HND
    LD  -- "needs SharedDependency 1.0.0" --> HND
    HND -- "MyAlc.LoadFromAssemblyName" --> SD10
    HC  --> SDX
    LC  --> SDX
```

### Module on disk

```mermaid
flowchart TB
    PSD["SampleModule.psd1<br/>NestedModules = Greeting.Commands.dll"]
    GC2["Greeting.Commands.dll<br/>(MyCommand, MyAlc, Init)"]
    LD2["LocalDependency.dll"]
    DEPS[/"Dependencies/"/]
    SD2["SharedDependency.dll v1.0.0"]

    PSD --> GC2
    PSD --> LD2
    PSD --> DEPS
    DEPS --> SD2
```

### Resolution flow: `Get-Greeting -UseSharedDependency`

```mermaid
sequenceDiagram
    autonumber
    actor User
    participant PS as PowerShell
    participant Default as Default ALC
    participant Handler as Resolving handler
    participant MyAlc as MyAlc (custom ALC)
    participant Disk as ./Dependencies

    Note over PS,Default: Import-Module SampleModule
    PS->>Default: Load Greeting.Commands.dll
    Default->>Handler: Init.OnImport registers handler
    User->>PS: Get-Greeting -UseSharedDependency
    PS->>Default: Resolve SharedDependency, Version=1.0.0.0
    Default-->>Default: Not present in Default ALC
    Default->>Handler: Resolving event fires
    Handler->>Handler: name == "SharedDependency 1.0.0.0"?
    Handler->>MyAlc: s_myAlc.LoadFromAssemblyName(name)
    MyAlc->>Disk: LoadFromAssemblyPath(SharedDependency.dll)
    Disk-->>MyAlc: assembly bytes
    MyAlc-->>Handler: Assembly (singleton, cached)
    Handler-->>Default: Assembly
    Default-->>PS: Type resolved
    PS-->>User: greeting string
```

### Scenario outcomes

How `SampleModule` behaves alongside the two conflict modules (see [`scenario-demos/`](./scenario-demos/)):

```mermaid
flowchart TB
    classDef ok  fill:#d4f5d4,stroke:#2a7,color:#000
    classDef bad fill:#fdd,stroke:#a33,color:#000

    S1["1. SampleModule only<br/>v1.0.0 served by MyAlc"]:::ok
    S2["2. HigherConflict → SampleModule<br/>v1.5.0 already in Default ALC,<br/>handler never fires"]:::bad
    S3["3. LowerConflict → SampleModule<br/>v0.7.0 in Default ALC,<br/>v1.0.0 still served by MyAlc"]:::ok
    S4["4. SampleModule → HigherConflict<br/>SampleModule keeps v1.0.0 via MyAlc;<br/>HigherConflict loads v1.5.0 into Default ALC"]:::ok
    S5["5. SampleModule → LowerConflict<br/>both versions coexist in different ALCs"]:::ok

    note1>"Limitation #1: a higher version<br/>already loaded in the Default ALC wins,<br/>because the Resolving event is not raised."]
    S2 -.-> note1
```

## Limitations

Comparing to technique adopted by the Bicep module, there are 2 limitations with this solution:

1. If a higher version of the dependency is already loaded in the default `AssemblyLoadContext`,
   that version will be used by your module, and the resolving handler will never be triggered.
1. If another module uses the same technique to handle the same version of the same dependency,
   and it's loaded before your module, then your module's request for that dependency will be served by that module's resolving handler.
   This's OK as long as that module is still loaded, but could potentially be a problem if that module is removed and unregistered the resolving handler that served your previous loading request.
   This is because if your module happens to have a new request for the same dependency after that point, the new request might then be served by your module's resolving handler with a new assembly instance, which could cause the type identity issue.

Please make sure you evaluate the limitations before going forward with this solution:

- For the 1st limitation, it may be acceptable to depend on a higher version dependency assembly at run time for some modules.
  For those modules, this solution could be a good fit.
- For the 2nd limitation, it would be rare to happen in practice, given that most workflows don't involve removing a loaded module.

[the-article]: https://docs.microsoft.com/powershell/scripting/dev-cross-plat/resolving-dependency-conflicts
[most-robust-solution]: https://docs.microsoft.com/powershell/scripting/dev-cross-plat/resolving-dependency-conflicts#loading-through-net-core-assembly-load-contexts
