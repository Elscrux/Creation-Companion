# Contributing to Creation Companion

Thanks for your interest in contributing. This document explains how to set up a development environment and
submit changes. For coding conventions and architecture rules, see [AGENTS.md](AGENTS.md).

## Getting Started

### Prerequisites

- [.NET 11 SDK](https://dotnet.microsoft.com/download/dotnet/11.0)
- [Git](https://git-scm.com/)
- A Skyrim Special Edition installation. The editor finds the game automatically in standard locations (Steam, GOG). If
  it cannot be found, pass the game directory on the command line:

  ```
  CreationCompanion.exe --game-directory "C:\Games\Skyrim Special Edition"
  ```

  The short form `-g <path>` works as well.

### Build and Run

```sh
git clone https://github.com/Elscrux/Creation-Editor.git
cd Creation-Editor
dotnet build CreationEditor.sln
dotnet run --project CreationEditor.Skyrim.Avalonia
```

XAML hot reload is enabled in debug builds via HotAvalonia, so UI changes apply without restarting the app.

### Integrations

External tools (Havok converters, texture processors, archive tools, lip generators, and more) are managed
inside the app through the Integrations window. Tools can be downloaded automatically from GitHub or Nexus
Mods, or configured manually by pointing at an existing executable. No manual installation is required before
building.

### Tests

Tests use xunit.v3 with Microsoft.Testing.Platform. On .NET 10+ SDKs set the test runner environment variable
before running tests:

```sh
# PowerShell
$env:DOTNET_TEST_RUNNER = "Microsoft.Testing.Platform"
dotnet test Tests/CreationEditor.Skyrim.Tests -c Release --no-build
dotnet test Tests/CreationEditor.Avalonia.Tests -c Release --no-build
```

See the Test Infrastructure section in [AGENTS.md](AGENTS.md) for how the test projects are set up.

## Submitting Changes

1. Fork the repository and create a descriptive branch from `dev`.
2. Make your changes, following the guidelines in [AGENTS.md](AGENTS.md).
3. Add or update tests for behavior changes.
4. Commit using [Conventional Commits](https://www.conventionalcommits.org/):

   ```
   feat: add cell view filter for water depth
   fix: correct load order sorting for light plugins
   docs: expand plugin development notes
   refactor: extract reference cache serialization
   ```

5. Open a pull request against the `dev` branch.

### Pull Request Requirements

- CI must pass (build and tests on Linux and Windows).
- Behavior changes should come with relevant tests.
- Try to keep pull requests focused, one feature or fix per PR.

## Reporting Issues

- Search existing issues before opening a new one.
- For bugs, include the CrashLog.txt from the app directory and the steps to reproduce.
- For feature requests, describe the workflow you are trying to achieve.

## Plugin Development

Creation Companion supports third-party plugins loaded from the `Plugins` folder. The easiest way to learn is
to look at the first-party plugins in this repository, for example `Plugins/SearchPlugin` or
`Plugins/VanillaDuplicateCleaner`. Each plugin registers an Autofac module and can extend the UI, add record
actions, or provide command line verbs.

## Questions

Join the [Mutagen Discord](https://discord.gg/GdKZ3SH) and ping @Elscrux.
