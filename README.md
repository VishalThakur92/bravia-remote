# Bravia Remote

A small Windows desktop remote for a Sony Bravia Android TV. It has a D-pad, volume and channel, playback controls, app launcher, typing, power and Wake-on-LAN. It also has a **live view of the TV screen**.

It's a single-file WinForms app in C#. It builds with the C# compiler that ships with Windows (.NET Framework 4.x), so there's no Visual Studio, NuGet or project file.

![icon](icon_preview.png)

---

## Quick start

```powershell
powershell -ExecutionPolicy Bypass -File build.ps1     # produces BraviaRemote.exe next to the sources
.\BraviaRemote.exe
```

The first launch scans the LAN for the TV. The IP is saved to `%APPDATA%\BraviaRemote\settings.txt`.

### One-time TV setup

| Needed for | Where on the TV |
|---|---|
| Everything | Settings → Network & Internet → Home network → **IP control** → Authentication = **Normal and Pre-Shared Key**, Pre-Shared Key = **`1234`** (the app default) |
| Waking the TV from standby | Settings → Network → **Remote start = On** |
| **Live screen view** | Settings → System → About → click *Build* 7× to unlock Developer options. Then Developer options → **USB debugging** + **Network debugging** On. The first connection shows an "Allow USB debugging?" prompt on the TV; tick *Always allow*. |

### PC requirements

* Windows 10/11 with .NET Framework 4.x (built in).
* **Live view only:**
  * `adb.exe` (Android platform-tools). Searched next to the exe, in `C:\Android\sdk_clean\platform-tools\`, in `%LOCALAPPDATA%\Android\Sdk\platform-tools\`, then on PATH.
  * `ffmpeg.exe`. Searched next to the exe, on PATH, in WinGet's `Gyan.FFmpeg` package folder, then in SteelSeries GG's bundled copy. Install it with `winget install Gyan.FFmpeg`.
  * Without ffmpeg, the window falls back to slow screenshot mode (about one frame every 3 s).

---

## Features and controls

| UI | Keyboard |
|---|---|
| D-pad / OK | Arrow keys / Enter |
| Back, Home, Options (action menu) | Esc or Backspace = Back, `H` = Home |
| Volume rocker, Mute | `+` / `-`, `M` |
| Channel rocker | PgUp / PgDn |
| Input | `I` |
| Rewind / Play-Pause / Fast-forward | Space = Play/Pause |
| **Brightness slider** (sun icon): TV picture brightness/backlight, range read from the TV (0–50 here). Drag, scroll the mouse wheel, or use the keys | `[` / `]` |
| Quick apps: YouTube, Netflix, Prime Video | |
| *Kids games* menu: Hill Climb Racing, Crossy Road, Red Ball 4, Subway Surfers, Badland (shown only if installed) | |
| *All apps* menu (read from the TV) | |
| Text box: type on the TV (a text field must be focused on the TV) | `T` focuses the box |
| Power (top-right, red) | |
| **TV screen** (monitor icon, top-right) | `S` |

The status line polls the TV every 4 s (On or Standby, volume, mute, brightness). Brightness writes are coalesced, with one request in flight that always ends on the latest value (`QueueBrightness`). Polling does not overwrite the slider for 3 s after you touch it. If the TV's **Light sensor** is on, the TV may still adjust the picture on its own. If the TV stops answering, the app shows a reconnect overlay with **Retry** and **Wake TV** (Wake-on-LAN plus a power-on request).

### TV screen window

* Opens next to the remote. It's resizable and letterboxed to 16:9.
* Delay is about 0.2–0.5 s, at up to about 30 fps. The TV only sends frames when the picture changes, so the fps reading drops to 0 on a still screen. That's expected.
* Left-click or Space pauses (and stops streaming). F5 restarts the stream. Right-click offers Copy image and Save image. Esc closes the window.
* **Netflix, Prime Video and other DRM apps show black.** Android blocks capture of protected video. The window detects an all-black picture and says so.

---

## Architecture

```
BraviaRemote.cs   UI: Theme, Glyph, custom-painted controls (RoundButton, DPad, Rocker, Overlay),
                  ScreenForm (live view window), RemoteForm (main window + Main())
Tv.cs             Everything that talks to the TV (no UI code)
TvStream.cs       Live video pipeline: adb screenrecord -> ffmpeg -> raw BGRA frames
build.ps1         csc build script
make_icon.ps1     Generates sony.ico (+ icon_preview.png) with System.Drawing
```

### How it talks to the TV (`Tv.cs`)

* **Sony REST API**, `POST http://<ip>/sony/<service>` with header `X-Auth-PSK: 1234`, JSON-RPC body `{method, id, params, version}`:
  * `system`: `getPowerStatus`, `setPowerStatus`, `getRemoteControllerInfo` (IRCC codes)
  * `audio`: `getVolumeInformation`
  * `video`: `getPictureQualitySettings` / `setPictureQualitySettings` (target `brightness`). The TV also exposes contrast, colour, sharpness, picture mode, local dimming, light sensor, HDR mode and colour temperature through these same two methods.
  * `appControl`: `getApplicationList`, `setActiveApp`, `setTextForm`
* **IRCC (SOAP)**, `POST /sony/IRCC`, for button presses. The base64 codes are hard-coded in `Tv.codes` and refreshed from the TV at connect time.
* **Discovery**: tries the saved IP first. Otherwise it scans every `/24` the PC is on for TCP 8008 (500 ms timeout, all 254 hosts in parallel), then confirms with `getPowerStatus`.
* **Wake-on-LAN**: magic packet to the broadcast address on UDP 9. The MAC address is in settings.
* **ADB** (screen only):
  * `adb connect <ip>:5555` runs once per IP (`EnsureAdb`).
  * `Screenshot()` = `adb exec-out screencap -p`. This is the fallback and takes about 3 s per frame, because the TV's CPU spends most of that time encoding the PNG.

### Live view pipeline (`TvStream.cs`)

```
adb -s IP:5555 exec-out screenrecord --output-format=h264 --size 1280x720 --bit-rate 8000000 --time-limit 180 -
   | (pumped by a thread in-process)
ffmpeg -flags low_delay -probesize 32 -analyzeduration 0 -framerate 60 -f h264 -i - -f rawvideo -pix_fmt bgra -s 1280x720 -
   -> read fixed 1280*720*4-byte frames -> double buffer -> UI timer (15 ms) copies into a Bitmap via LockBits
```

* `screenrecord` exits after at most 3 minutes, so the loop restarts it automatically. The last frame stays on screen during the restart, which takes about 1 s.
* **Do not add `-fflags nobuffer`.** With this raw H.264 input, ffmpeg then produces zero frames. This was tested.
* Stream and fallback state, plus all drawing, live in `ScreenForm` (`Tick()`, `ShowPixels()`, `Grab()`).

### Settings file

`%APPDATA%\BraviaRemote\settings.txt`:

```
ip=192.168.1.5
psk=1234
mac=60:E9:AA:C1:49:21
```

Delete it to force rediscovery. The PSK and MAC defaults are hard-coded in `Tv.cs`.

---

## Known TV and environment facts

* TV: Sony **KD-43X80L**, Android TV 12 (SDK 31), arm64. The panel is 3840×2160 and the UI renders at 1920×1080.
* The TV's IP changes with DHCP (seen as both `.2` and `.5`). Discovery handles it. A DHCP reservation on the router would make start-up faster.
* This PC's ADB key is already authorised on the TV.

## Gotchas for editing

* **Icon glyphs are Private Use Area characters** (Segoe Fluent Icons / Segoe MDL2) inside `Glyph` string constants. They look blank in most editors. Keep the files **UTF-8**. Don't round-trip them through Windows PowerShell `Get-Content`/`Set-Content`: that reads UTF-8 without a BOM as ANSI and corrupts the glyphs. Use a real editor, or `[IO.File]::ReadAllText/WriteAllText` with UTF-8. In new code prefer escapes like `"\uE7F4"`.
* Layout uses design pixels scaled by `Theme.S()`. The app is DPI-aware via `SetProcessDPIAware`, and the window is a fixed 340×812 design size.
* All network calls run on `Task.Run`. UI updates go through `Ui(...)` (BeginInvoke).

## Ideas for next steps

* Click or tap on the live view to send the matching D-pad key, or real touch with `adb shell input tap x y`.
* Show the live view inside the remote window as a collapsible panel.
* Audio volume slider using `audio.setAudioVolume`.
* More picture controls (picture mode, contrast, light sensor). It's the same API as brightness.
* App icons in the menus (`getApplicationList` returns icon URLs).
* Settings UI for IP, PSK and MAC, and an "Install ffmpeg/adb" helper.
* Run in the tray with global hotkeys.
