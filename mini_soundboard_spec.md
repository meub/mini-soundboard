# Mini Soundboard → Virtual Mic (Windows) — Product + Technical Spec

## 1. Overview

### 1.1 Goal
Build a tiny Windows desktop app that acts as a **mini soundboard**:
- User creates a one-column list of sound buttons from local **.mp3** or **.wav** files
- Clicking a button plays the sound into a selected **virtual microphone device** so Discord (or any app) hears it
- User can optionally **monitor** the sound locally (hear it too) while it plays

### 1.2 Non-goals (v1)
- Voice capture/mixing with your real mic (no “full mixer” in v1)
- Real-time DSP (EQ, reverb)
- Multi-device streaming beyond “virtual mic + optional monitor”
- Cloud sync, multi-profile, mobile
- Per-app audio routing

---

## 2. User Stories

1. As a user, I can **add** a sound by dragging an audio file onto the window or using an **Add** button.
2. As a user, I can click a sound button and it plays through my **virtual mic**.
3. As a user, I can optionally hear (monitor) sounds locally while they play.
4. As a user, I can remove a sound from the list easily.
5. As a user, I can reorder sounds via a settings menu.
6. As a user, my window height grows/shrinks based on how many sounds are in the list.
7. As a user, I can use long music tracks as buttons too.

---

## 3. Product Requirements

### 3.1 Functional requirements

**Sound List**
- Display a **single column** list of **buttons**
- Button label = friendly name derived from the filename (without extension), editable in Settings (v1.1 optional)
- Clicking a button plays the associated audio file

**Add Sounds**
- Accept `.mp3` and `.wav`
- Add via:
  - Drag-and-drop onto window
  - “Add…” button (file picker, multi-select)
- When a file is added:
  - create an entry in the list
  - persist in app settings

**Remove Sounds**
- Each row has a small “Remove” affordance (e.g., context menu or X icon)
- Confirmation optional (default off)

**Reorder**
- Settings menu includes a “Reorder” view:
  - list items with up/down arrows OR drag handles (preferred)
  - order persists

**Playback**
- Output to a user-selected **Virtual Mic Output Device** (a Windows render device such as “CABLE Input”)
- Optional “Monitor to speakers/headphones” toggle:
  - if enabled, also play to a user-selected monitor device (e.g., Jabra 510)
- Simultaneous playback:
  - allow starting a new sound to **stop current** (default behavior)
  - optional mode to allow **overlap/multiple** (v1.1)

**Window auto-size**
- Window height adjusts based on number of sounds:
  - min height: fits header + ~3 buttons
  - max height: capped; after cap, list becomes scrollable
- Width fixed or minimally resizable; keep it “tiny app” feel

### 3.2 UX requirements
- Buttons look like buttons (clear affordance)
- One-column, no clutter:
  - Header: device status + Add button + Settings button
  - List: buttons
- Fast interactions:
  - adding files should be <2 clicks or drag-drop
  - remove should be 1 action

### 3.3 Performance requirements
- Low latency playback start (target < 150ms perceived)
- Handles long files (music) without loading full file into memory
- Stable for repeated use in a Discord call

### 3.4 Persistence requirements
- Persist the list + order + device selections across restarts

---

## 4. Technical Architecture

### 4.1 Recommended stack
- **C# .NET 8** + **WPF**
- MVVM (CommunityToolkit.Mvvm)
- **NAudio** for device selection and playback pipeline

Rationale: direct and reliable access to WASAPI devices on Windows.

### 4.2 Key concept: “Virtual Mic” on Windows
Most “virtual microphones” are exposed as a **render/output device** (e.g., “CABLE Input”).  
Your app plays to that render device; Discord selects the corresponding **recording/input device** (e.g., “CABLE Output”) as its microphone.

**Discord setup**
- Discord Input device: the virtual cable “Output” / virtual mic
- Discord Output device: your real speaker (e.g., Jabra 510)

---

## 5. Audio Pipeline Spec

### 5.1 Device selection
- **Virtual Mic Output Device**: WASAPI render device list
- **Monitor Output Device (optional)**: WASAPI render device list
- Save both in settings by device ID + fallback by name if ID changes

### 5.2 Playback formats
- Internal pipeline: float samples (ISampleProvider)
- Resample decoded audio into:
  - 48kHz, 2ch float (recommended) OR match device mix format
- Convert to device format via NAudio when rendering

### 5.3 Decoding
- `.wav`: NAudio `AudioFileReader` handles WAV/PCM; or `WaveFileReader`
- `.mp3`: use NAudio `AudioFileReader` (MediaFoundationReader on Windows) or explicit `MediaFoundationReader`
- Ensure long file streaming works (decode progressively, don’t fully preload)

### 5.4 Rendering (two outputs)
Approach A (recommended for v1 simplicity):
- Create two independent output chains:
  - Chain 1 → Virtual Mic device
  - Chain 2 → Monitor device (optional)
- Feed both from the same decoded stream by using a **tee** mechanism:
  - decode once → buffer → two consumers
- If implementing tee is too complex for v1:
  - decode twice (acceptable for v1; slightly higher CPU) with consistent start time

Approach B (more correct, v1.1):
- Single decode → `BufferedWaveProvider` → two `WasapiOut` instances

### 5.5 Concurrency rules (v1)
- Default: only one sound plays at a time
  - clicking a new button stops the current sound and starts the new one
- Provide Stop button (optional) in header

### 5.6 Volume controls (v1)
- Global volume slider for soundboard output (applies to both outputs)
- Optional per-sound volume (v1.1)

### 5.7 Monitoring toggle behavior
- When Monitor is ON: play to both outputs
- When Monitor is OFF: play only to the virtual mic output

---

## 6. UI Specification

### 6.1 Main window layout
**Top bar**
- “Virtual Mic:” dropdown (render devices)
- “Monitor:” checkbox + dropdown (render devices; enabled only if checked)
- Buttons:
  - **Add…**
  - **Settings**
- Optional: global volume slider

**List area**
- Single column list
- Each row:
  - Primary: a big **Button** labeled with the sound name
  - Secondary: remove affordance (right-click context menu: Remove)

**Auto-sizing**
- Window height = header + (rowHeight * rowCount) + padding, up to MaxHeight
- After MaxHeight, list scrolls

### 6.2 Settings window
Tabs (or simple sections):
1. **Sounds**
   - Reorder list (drag handles preferred)
   - Remove selected
   - (Optional v1.1) Rename
2. **Audio**
   - Default devices
   - Output gain
   - “Stop current when new plays” (toggle)
3. **Hotkeys** (v1.1)
   - Map hotkeys to sounds

---

## 7. Data Model & Persistence

### 7.1 Settings file location
- `%AppData%\MiniSoundboard\settings.json`

### 7.2 Settings schema
```json
{
  "virtualMicDeviceId": "string",
  "monitorEnabled": true,
  "monitorDeviceId": "string",
  "globalVolume": 0.85,
  "stopOnNewPlay": true,
  "sounds": [
    {
      "id": "guid",
      "filePath": "C:\\sounds\\thunder.mp3",
      "displayName": "thunder"
    }
  ]
}
```

### 7.3 Migration & robustness
- If a sound file path is missing:
  - show disabled button with warning icon
  - allow user to relink or remove

---

## 8. Error Handling

- If no virtual mic device selected: block playback with actionable message
- If device fails to open:
  - show error and allow reselect
- If file can’t decode:
  - show error and keep entry disabled
- Never crash on playback; log errors to `%AppData%\MiniSoundboard\logs\app.log`

---

## 9. Security & Privacy
- All files remain local
- No network calls required
- No recording; playback only

---

## 10. Testing Plan

### 10.1 Manual tests
- Add MP3/WAV via drag-drop and file picker
- Remove entries
- Reorder entries
- Play short SFX and long music tracks
- Monitor on/off behavior
- Confirm Discord hears virtual mic playback
- Restart app and confirm list persists

### 10.2 Edge cases
- Rename/move audio files after adding
- Change default Windows audio device mid-session
- Add 100+ clips (ensure UI remains responsive)
- Long playback (2+ hours) stability

---

## 11. Milestones

### Milestone 1 (MVP)
- WPF UI with one-column list
- Add/remove sounds (persisted)
- Device selection
- Play to virtual mic output device

### Milestone 2 (Monitoring + Reorder)
- Monitor output toggle + selection
- Settings reorder UI
- Window auto-sizing + scroll cap

### Milestone 3 (Polish)
- Better error states + disabled entries
- Global volume
- Optional Stop button
- Hotkeys (v1.1)

---

## 12. “How it Works” Quick Setup Guide (for the app README)

1. Install a virtual audio cable (e.g., VB-Audio Virtual Cable).
2. In Discord:
   - Input Device = “CABLE Output” (virtual mic)
   - Output Device = your speaker/headset (e.g., Jabra 510)
3. In MiniSoundboard:
   - Virtual Mic device = “CABLE Input”
   - Enable Monitor and set Monitor device = your speaker/headset (optional)
4. Click a sound button. Others in the call will hear it; if Monitor is enabled, you will too.
