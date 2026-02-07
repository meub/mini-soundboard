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
- Optional monitor output to a second device (speakers/headphones)
- Global volume slider
- Reorder and manage sounds in Settings
- Auto-sizing window with scroll when list gets long
- Settings persist across restarts

## Requirements

- Windows 10/11
- .NET 8 SDK
- A virtual audio cable driver (for virtual mic functionality)

## Build & Run

```
dotnet run
```

## Stack

C# / .NET 8 / WPF / NAudio / CommunityToolkit.Mvvm
