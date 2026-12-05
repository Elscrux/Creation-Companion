# Agent Guidelines

## Project Overview

Creation Companion is a modern IDE that replaces the Creation Kit for Skyrim modding (and potentially other
Bethesda games). It is built on [Mutagen](https://github.com/Mutagen-Modding/Mutagen) for fast, reliable mod
editing, with an Avalonia + ReactiveUI frontend.

- Target framework: `net11.0`, C# `preview` language version, nullable warnings treated as errors
  (`Directory.Build.props`).
- Central package management via `Directory.Packages.props`, add new package versions there, not in csproj files.
- `AvaloniaUseCompiledBindingsByDefault` is enabled, prefer compiled bindings (`x:DataType`) in AXAML.

## Solution Layout

| Project                          | Purpose                                                                                              |
|----------------------------------|------------------------------------------------------------------------------------------------------|
| `CreationEditor`                 | Core, UI-agnostic services (Mutagen integration, references, queries, settings, plugins, lifecycle). |
| `CreationEditor.Avalonia`        | Avalonia UI layer: ViewModels, Views, services, Autofac modules.                                     |
| `CreationEditor.Skyrim`          | Skyrim-specific core logic.                                                                          |
| `CreationEditor.Skyrim.Avalonia` | Skyrim-specific UI and app entry point (`Program.cs`).                                               |
| `Plugins/*`                      | First-party plugins (each with an Autofac `*Module`), loaded from the `Plugins` folder at runtime.   |
| `Tests/*`                        | Test projects (`CreationEditor.Skyrim.Tests`, `CreationEditor.Avalonia.Tests`), xunit.v3.            |

## Core Services

Core services live in `CreationEditor/Services` and are registered via Autofac. The most important ones:

- `Environment/IEditorEnvironment` - the central entry point, provides the game environment, the active mod,
  mutable mods, and the link cache. React to `ActiveModChanged` and `LoadOrderChanged` instead of caching state.
- `Mutagen/Record/IRecordController` - all record mutations (create, duplicate, delete, override, remap).
- `Mutagen/References` - reference tracking for records and assets, with caches, queries, and update triggers.
- `Mutagen/Mod/Save` - the save pipeline, composed of `ISaveStep` implementations.
- `Asset` and `DataSource` - asset links and data sources (file system folders and BSA archives).
- `Query` - reflection-based query system for filtering and transforming records.
- `Config`, `Settings`, `State` - configuration options, persisted settings, and persisted state repositories.
- `Notification`, `Search`, `Integrations`, `Plugin`, `Lifecycle` - user notifications, search, external tool
  integrations, plugin loading, and startup/shutdown tasks.

## Build & Test

```sh
dotnet build CreationEditor.sln
dotnet test Tests/CreationEditor.Skyrim.Tests -c Release --no-build
dotnet test Tests/CreationEditor.Avalonia.Tests -c Release --no-build
```

- Tests use xunit.v3 with Microsoft.Testing.Platform. On .NET 10+ SDKs set
  `DOTNET_TEST_RUNNER=Microsoft.Testing.Platform` (CI does this).
- Run the relevant test project(s) after changes, run the full suite only for risky or wide-reaching changes.
- Always build the full solution before considering a task done.

### Test Infrastructure

- Skyrim tests use `CreationEditorAutoDataAttribute` (`Tests/CreationEditor.Skyrim.Tests/AutoData/`) to wire up
  AutoFixture with `CreationEditorCustomization` and supports `configureMembers`, `GameRelease`, and a fake file
  system (`TargetFileSystem.Fake`).
- Avalonia tests run headless via `Avalonia.Headless.XUnit` (`[assembly: AvaloniaTestFramework]` in
  `TestAppBuilder.cs`). The module initializer builds the ReactiveUI builder and binds
  `RxSchedulers.MainThreadScheduler` to an immediate sequencer, so `ObserveOnGui` delivers inline in tests.

## Architecture & Patterns

### MVVM & ReactiveUI

- ViewModels derive from `ViewModel` (`CreationEditor.Avalonia/ViewModels/ViewModel.cs`), which provides
  `WhenActivated`, `Disposables`, and `DisposeWith` support.
- Use ReactiveUI source generators: `[Reactive] public partial T Prop { get; set; }` for observable properties,
  `[ReactiveCommand]` for commands, and `[ObservableAsProperty]` for derived values.
- Keep ViewModels free of Avalonia control types, pass UI concerns through services (e.g. `IMainWindowProvider`).
- View/ViewModel naming must stay aligned (`FooVM` ↔ `FooView`) so
  `CreationEditor.Avalonia/ViewLocators/ReflectionViewLocator.cs` resolves views automatically.
- Dispose subscriptions: use `.DisposeWith(disposables)` inside `WhenActivated`, or add to `Disposables`.

### Mutagen & Records

- All record interactions must go through `IRecordController` (`CreationEditor/Services/Mutagen/Record/`), never
  mutate records directly.
- Wrap record edits in `RegisterUpdate(record, updateAction)` so changes are tracked and emitted through the
  controller's observables (`RecordChanged`, `RecordChangedDiff`, `RecordCreated`, `RecordDeleted`).
- Use FormKeys (`Mutagen.Bethesda.FormKeys.SkyrimSE`) for vanilla references instead of raw FormKeys.

### Observables

- Cold observables must use `Publish()` and `RefCount()` to prevent multiple subscriptions from causing
  unintended side effects.
- Prefer composing observables over imperative event handlers.
- Use `ReactiveUI`'s extension functions, and types like `Signal` for observables
- Use `ReactiveMarbles.ObservableEvents` for source generated event observables (e.g. `this.Events().PropertyChanged`).
- Never use `System.Reactive` or `System.Reactive.Linq`, they are superseded by `ReactiveUI`'s own implementations.

### Dependency Injection (Autofac)

- Register services in Autofac modules: core UI modules live in `CreationEditor.Avalonia/Modules/*Module.cs`,
  core service modules in `CreationEditor` (e.g. `CommandLineContainerSetup`), plugin modules in
  `Plugins/<Plugin>/<Plugin>Module.cs`.
- Prefer constructor injection, use `Func<T>` factories for late/resolved-per-use construction.
- Optional dependencies are injected as nullable (`IPluginService?`).

### Logging

- Inject `ILogger<T>` (Serilog) into services - do not use `Console.WriteLine` or `Debug.WriteLine` for
  diagnostics.
- Log at appropriate levels and include context (record/formkey identifiers, file paths) in messages.
- Logging running background tasks should use `ANotifier` implementations which call `INotificationService`
  to track progress steps of a long-running task.

### Async

- `runtime-async` is enabled (`Directory.Build.props`), use `async`/`await` rather than `.Result`/`.Wait()`.
- Long-running work (mod loading, saving, asset processing) must not block the UI thread, use the busy service
  (`IBusyService`) for progress indication.
- Propagate `CancellationToken` through async calls, use `ConfigureAwait(false)` in library code, and use
  `Task.Run` only for CPU-bound work.
- Ensure that async methods are properly awaited and exceptions are handled.

### Error Handling

- UI-level exceptions are handled by `ObservableExceptionHandler` / `UiCrashHandler`
  (`CreationEditor.Avalonia/Services/Exceptions/`), do not swallow exceptions silently.
- Validate inputs early and surface user-facing problems through the notification service (`INotificationService` /
  `INotificationVM`), not message boxes scattered in services.

## Extension Points

- **Startup/shutdown behavior**: implement `ILifecycleTask`, tasks are discovered by assembly scanning and
  executed by `CreationEditor/Services/Lifecycle/LifecycleStartup.cs`.
- **Plugins**: assemblies are loaded from the `Plugins` folder, UI plugins use `ExtensionModule` and register
  their Autofac module.
- **CLI extensions**: implement `ICommandLineEntryPoint` verbs.

## UI Guidelines (Avalonia)

- Use Avalonia and Fluent UI best practices for layout, spacing, and visual hierarchy.
- Use Avalonia MCP server guidance when making UI/UX decisions.
- Only use Avalonia AutomationProperties when explicitly requested.
- In AXAML, put every property of a control on its own line for readability.
- Prefer existing layout controls and style classes when available, create new style classes or templated
  controls only when needed.
- Use `Card`, `ExpanderCard`, `Header`, and other controls from `CreationEditor.Avalonia/Views/Basic` for consistent
  styling and behavior.
- Favor semantic controls (e.g. `LabeledContentControl`, `Separator`) over ad-hoc elements.
- Keep spacing consistent (Fluent spacing scale: 4, 8, 12, 16, 20, 24).
- Prefer theme-aware resources (`DynamicResource`) for colors and text styles, avoid hard-coded colors and fonts.
- Use `FontIcon` with Unicode characters for icons when possible, or `SymbolIcon` for standard icons.
- Use clear, user-friendly labels and helper text.
- Avoid layout jumps.

## Code Style

- Formatting is enforced by `.editorconfig`, follow it and do not hand-format.
- Do not use semicolons or em-dashes in comments, documentation, or commit messages. Dashes, commas, and periods
  are allowed.
- In comments, do not wrap lines early. Use up to 150 characters per line.

## Process

- Validate changes against existing patterns in the project.
- Keep edits minimal and focused, update only what is needed for the request.
- Update directly related documentation when behavior or public APIs change.
- Validate workflow changes with `dotnet build CreationEditor.sln`.
