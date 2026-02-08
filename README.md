# Mini Soundboard

A tiny Windows soundboard app that plays audio into a virtual microphone device — perfect for Discord, Teams, or any voice chat.

## How It Works

1. Install a virtual audio cable (e.g. [VB-Audio Virtual Cable](https://vb-audio.com/Cable/))
2. In Mini Soundboard: set **Virtual Mic** to "CABLE Input"
3. In Discord: set **Input Device** to "CABLE Output"
4. Add sounds, click to play — others in the call hear them

Optionally enable **Monitor** to hear the sounds yourself through your speakers/headphones.

## Features

- Single-column list of sound buttons (MP3/WAV)
- Add sounds via file picker or drag-and-drop
- Play to any WASAPI render device (virtual mic)
- **Mic passthrough** — mix your real microphone with soundboard audio
- Optional monitor output to a second device (speakers/headphones)
- Playback progress bar on sound buttons
- Global volume slider
- Reorder and manage sounds in Settings
- Auto-sizing window with scroll when list gets long
- Settings persist across restarts

## Download & Install

### Option 1: Download exe (recommended)

Download from the [latest release](https://github.com/meub/mini-soundboard/releases/latest):

- **[MiniSoundboard-v1.0.exe](https://github.com/meub/mini-soundboard/releases/download/v1.0/MiniSoundboard-v1.0.exe)** (~1 MB) — requires [.NET 8 Desktop Runtime](https://dotnet.microsoft.com/en-us/download/dotnet/8.0) installed
- **[MiniSoundboard-v1.0-self-contained.exe](https://github.com/meub/mini-soundboard/releases/download/v1.0/MiniSoundboard-v1.0-self-contained.exe)** (~156 MB) — no runtime needed, everything bundled

Just download and run — no installation required.

### Option 2: Build from source

1. Install the [.NET 8 SDK](https://dotnet.microsoft.com/en-us/download/dotnet/8.0)
2. Clone this repo:
   ```
   git clone https://github.com/meub/mini-soundboard.git
   cd mini-soundboard
   ```
3. Build and run:
   ```
   dotnet run
   ```

To publish a self-contained release:
```
dotnet publish -c Release -r win-x64 --self-contained
```

## Requirements

- Windows 10/11
- [.NET 8 Desktop Runtime](https://dotnet.microsoft.com/en-us/download/dotnet/8.0) (or .NET 8 SDK for building from source)
- A virtual audio cable driver (for virtual mic functionality)

## Stack

C# / .NET 8 / WPF / NAudio / CommunityToolkit.Mvvm
