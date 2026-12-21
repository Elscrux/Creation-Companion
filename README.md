<div style="text-align: center">

<img src="CreationEditor.Skyrim.Avalonia/Assets/Skyrim-Basic.ico" width="120" alt="Creation Companion logo">

# Creation Companion

**A modern, fast, and intelligent IDE that is meant to replace the Creation Kit for Skyrim modding**

[![.NET](https://github.com/Elscrux/Creation-Editor/actions/workflows/dotnet.yml/badge.svg)](https://github.com/Elscrux/Creation-Editor/actions/workflows/dotnet.yml)
[![.NET 11](https://img.shields.io/badge/.NET-11.0-512BD4?logo=dotnet)](https://dotnet.microsoft.com/download/dotnet/11.0)
[![License](https://img.shields.io/badge/License-GPL_3.0-blue.svg)](LICENSE)
[![Platform](https://img.shields.io/badge/platform-Windows%20%7C%20Linux-0078D6)](https://github.com/Elscrux/Creation-Editor/actions)
[![Discord](https://img.shields.io/badge/Discord-Mutagen-5865F2?logo=discord&logoColor=white)](https://discord.gg/GdKZ3SH)

[Download Latest Build](https://github.com/Elscrux/Creation-Editor/actions) ·
[Report a Bug](https://github.com/Elscrux/Creation-Editor/issues) ·
[Contribute](CONTRIBUTING.md)

</div>

## About

Creation Companion is a modern IDE for Skyrim modding is aiming to replace the Creation Kit.
Built on [Mutagen](https://github.com/Mutagen-Modding/Mutagen) for fast and reliable mod editing, it combines record
browsing and editing, reference tracking, queries, asset management, and an extensible plugin system in one
app.

## Screenshots

|                    Record Browser                    |                   Record Editor                    |
|:----------------------------------------------------:|:--------------------------------------------------:|
| ![Record browser](.github/images/record-browser.png) | ![Record editor](.github/images/record-editor.png) |
|                  **Asset Browser**                   |                  **Integrations**                  |
|  ![Asset browser](.github/images/asset-browser.png)  |  ![Integrations](.github/images/integrations.png)  |

## Vision

Creation Companion is meant to be a modern IDE that will be able to fully replace the Creation Kit for Skyrim modding.
The Creation Kit is slow, prone to crashes, unintuitive, undocumented, and hard to extend.
Creation Companion aims to be:

- **Fast** - near instant startup with asynchronous background loading, powered by Mutagen
- **Familiar** - recreates Creation Kit features so experienced users can switch over easily
- **Documented** - tooltips and helpful hints everywhere, sourced from the
  [Creation Kit Wiki](https://ck.uesp.net)
- **Intelligent** - automatic feedback on what you do, with warnings for potential issues and suggestions for
  improvements, in the spirit of
  [Antigen](https://github.com/Mutagen-Modding/Antigen)
- **All in one** - browse, edit, and modify mods in one tool, no need to switch between applications
- **Productive** - custom scripts that recompile at runtime for batch actions and repetitive tasks
- **Extensible** - support for custom third-party plugins and integrations with external tools

## Download

Download the latest build from
[GitHub Actions](https://github.com/Elscrux/Creation-Editor/actions) (a GitHub account is required to download
artifacts). Builds are produced for Windows and Linux on every push to `master`.

## Building from Source

Requires the .NET 11 SDK and a Skyrim Special Edition installation. See
[CONTRIBUTING.md](CONTRIBUTING.md) for full setup instructions, including game directory configuration and
integrations.

```sh
git clone https://github.com/Elscrux/Creation-Editor.git
cd Creation-Editor
dotnet build CreationEditor.sln
dotnet run --project CreationEditor.Skyrim.Avalonia
```

## Plugins

Creation Companion is extensible through plugins loaded from the `Plugins` folder. These first-party plugins
ship with the editor:

| Plugin                                                       | Description                                                                                                                         |
|--------------------------------------------------------------|-------------------------------------------------------------------------------------------------------------------------------------|
| [Analyzer](Plugins/AnalyzerPlugin)                           | Runs [Antigen](https://github.com/Mutagen-Modding/Antigen) analyzers on your mods and displays the results.                         |
| [Build Stripper](Plugins/BuildStripper)                      | Strips records and assets from a build based on configurable feature flags.                                                         |
| [Dialogue Exporter](Plugins/DialogueExporter)                | Exports dialogue to voice sheets for voice actors (replacing CK voice export) and VaSynth scripts for placeholder voice generation. |
| [Leveled List](Plugins/LeveledList)                          | Generates leveled lists and enchantments based on template configurations.                                                          |
| [Lip Generator](Plugins/LipGenerator)                        | Generates `.lip`, and `.fuz` files from audio files in parallel.                                                                    |
| [Mapper](Plugins/MapperPlugin)                               | Creates heatmaps from objects placed in the world to get an overview of the distribution.                                           |
| [Nif Editor](Plugins/NifPlugin)                              | Batch edit NIF meshes properties, like vertex colors or collision.                                                                  |
| [Promote to Master](Plugins/PromoteToMaster)                 | Adds a context action on records to promote records to a master mod.                                                                |
| [Query](Plugins/QueryPlugin)                                 | Spreadsheet-like query columns for browsing and editing records.                                                                    |
| [Release Pipeline](Plugins/ReleasePipeline)                  | Guided release wizard with checks and configurable pipeline actions.                                                                |
| [Search](Plugins/SearchPlugin)                               | Text search and replace across all records in the load order.                                                                       |
| [Vanilla Duplicate Cleaner](Plugins/VanillaDuplicateCleaner) | Finds and cleans duplicated vanilla records.                                                                                        |
| [Water Flow Painter](Plugins/WaterFlowPainter)               | Paints water flowmaps for cells and exports them as textures.                                                                       |
| [Water Map](Plugins/WaterPlugin)                             | Generates water gradient maps for worldspaces.                                                                                      |

## Contributing

Pull requests are always welcome. Join the
[Mutagen Discord](https://discord.gg/GdKZ3SH) and ping @Elscrux to talk about the project, or check out
[CONTRIBUTING.md](CONTRIBUTING.md) to get started. A basic project setup with issues is already in place.

## License

This project is licensed under the [GPL-3.0 License](LICENSE).