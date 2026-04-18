# Customize+ Helper

A Dalamud plugin that connects to [Customize+](https://github.com/Aether-Tools/CustomizePlus) via IPC
to provide extended profile management and bonus functionality.

## Requirements

- [Customize+](https://github.com/Aether-Tools/CustomizePlus) must be installed and loaded.
- Dalamud API Level 14.

## Usage

```
/cphelper   — Toggle the main window
```

## Features

- View all Customize+ profiles with enable/disable controls
- Auto-refreshing profile list
- Foundation for automation, conditional profiles, and more

## Building

Requires .NET 10 SDK and Visual Studio 2022 (or Rider).

```
cd src
dotnet build -c Release
```

The compiled DLL is output to the plugin root (`../`).
