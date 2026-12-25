# Beamly

[![CI](https://github.com/louis8408/Beamly/actions/workflows/ci.yml/badge.svg)](https://github.com/louis8408/Beamly/actions/workflows/ci.yml)
[![Quality gate](https://sonarcloud.io/api/project_badges/measure?project=louis8408_Beamly&metric=alert_status)](https://sonarcloud.io/summary/new_code?id=louis8408_Beamly)
[![Latest release](https://img.shields.io/github/v/release/louis8408/Beamly)](https://github.com/louis8408/Beamly/releases/latest)
[![License: MIT](https://img.shields.io/github/license/louis8408/Beamly)](LICENSE)

**Cast your Windows desktop — with sound — to Miracast-compatible projectors and TVs, even when Windows' own "Connect" (Win+K) fails.**

Beamly implements the Wi-Fi Display (Miracast) *source* protocol itself instead of relying on Windows' built-in
casting stack. As far as we know, it is the only open-source Windows sender that speaks the Miracast protocol
directly to off-the-shelf receivers.

## Why

Some receivers connect to Windows, then drop the session about a second later. On the projector we started with,
a packet capture showed Windows itself closing the connection 0.1 s after the receiver's capability reply.
Beamly runs the same negotiation with its own implementation and gets past that point.

## What it does

- Finds the receiver over Wi-Fi Direct and links to it (WinRT Wi-Fi Direct APIs)
- Runs the full RTSP control exchange (M1–M8) with keep-alives and a clean teardown
- Captures the desktop with Desktop Duplication, encodes H.264 on the GPU (NVENC) or CPU (x264) via ffmpeg,
  and streams MPEG-TS over RTP
- Captures what the PC is playing (WASAPI loopback) and sends it in the same stream as AAC, so sound stays in sync
- Tray app: choose your projector from a list, Cast / Stop, quality presets, automatic retries, step-by-step help when a cast fails; plus a CLI (`list`, `probe`, `cast`)

## Install

Download **Beamly-win-Setup.exe** from the [latest release](https://github.com/louis8408/Beamly/releases/latest) and run it.
It installs for your user only (no administrator rights), adds a Start menu shortcut, updates itself from GitHub Releases,
and can be removed from *Settings → Apps*. Beamly lives in the system tray. On first start it asks you to choose your projector: open the projector's Miracast / Screen Mirroring screen and pick it from the list. After that, double-click the tray icon to cast. If a cast fails, Beamly shows what went wrong and what to try next.

The installer is not code-signed yet, so Windows SmartScreen may say "Windows protected your PC": choose
*More info → Run anyway*.

## Requirements

- Windows 10/11 with a Wi-Fi adapter whose driver supports Miracast
  (`netsh wlan show drivers` → *Wireless Display Supported: Yes*)
- [ffmpeg](https://ffmpeg.org): Beamly offers to install it with winget on first use (it isn't bundled because of its GPL licence)
- To build from source: the .NET 10 SDK

## Tested with

| Receiver | Result |
|---|---|
| Elfin Flip projector (MediaTek receiver) | ✅ Desktop and sound at 1080p30 |

Beamly has only been tested with one receiver so far. The full list, including Wi-Fi adapters, is in
[COMPATIBILITY.md](COMPATIBILITY.md).

## Did it work with your projector or TV?

Please tell us either way: **[report your projector or TV](https://github.com/louis8408/Beamly/issues/new?template=compatibility-report.yml)**.
It's a short form (model, what happened, your Wi-Fi adapter) with an optional log. Reports that it *works* are just as
useful: they go straight into the compatibility list. Beamly sends nothing anywhere by itself; you choose what to share.

## Build and run

```powershell
dotnet build Beamly.slnx
dotnet test Beamly.slnx
dotnet run --project src\Beamly.Cli -- cast --name "Your projector name"
```

Run the receiver's Miracast screen first. If discovery finds nothing after a dropped session, unplugging and
replugging a USB Wi-Fi adapter resets Windows' Wi-Fi Direct state.

## Troubleshooting

- **VPN software** (NordVPN was confirmed) can block the Miracast control connection even when disconnected.
- **Black bars or cut-off edges**: if your screen is not 16:9 (e.g. a 21:9 ultrawide), choose **Picture** in
  Advanced settings: *Fill* (default) uses the whole projector and cuts off the sides, *Fit* shows the whole desktop
  with black bars, *Stretch* squashes it.
- **Blocky or smeared picture**: video packets are being lost over the air.
  - Plug the USB Wi-Fi adapter into a port on the back of the PC. Front-panel and USB 3 ports can interfere with 2.4 GHz.
  - Try the other option under **Connection** in the tray menu. By default the projector runs the Wi-Fi Direct
    connection and picks its channel; many USB adapters can only run it on 2.4 GHz themselves.
  - **Advanced settings...** in the tray menu shows live diagnostics charts while casting (packets dropped, sound gaps)
    and lets you tune keyframe size and interval, send pace, maximum delay and projector buffer. Change one value at a time.
  - The log (tray menu → Open logs folder) has the same numbers every 10 s. "dropped N late" means the Wi-Fi could
    not keep up; "gaps while sound was playing" means Windows delivered sound late.
- **Video in a browser shows black** (e.g. streaming sites): turn off hardware acceleration and restart the browser.
  Beamly shows this tip in its status window while casting. Beamly does not bypass copy protection.
  - Chrome: Settings → System → *Use graphics acceleration when available*
  - Edge: Settings → System and performance → *Use graphics acceleration when available*
  - Firefox: Settings → General → Performance → untick *Use recommended performance settings*, then
    *Use hardware acceleration when available*

## Architecture

Clean Architecture: `Domain` (RTSP and Wi-Fi Display model, ports) → `Application` (negotiation, casting use cases)
→ `Infrastructure` (WinRT, TCP, ffmpeg, WASAPI) → `Cli` / `Tray` (composition roots). The layering is enforced by
architecture tests.

## See also

- [MiracleCast](https://github.com/albfan/miraclecast) — Miracast source and sink for Linux
- [Microsoft MS-MICE](https://learn.microsoft.com/openspecs/windows_protocols/ms-mice/) — Miracast over infrastructure

## Support

Beamly is free and MIT-licensed. If it saved your evening, you can support it through the **Sponsor** button on this page.

## Legal

Miracast® is a registered trademark of the Wi-Fi Alliance. Beamly is not certified by or affiliated with the
Wi-Fi Alliance or any receiver manufacturer; "Miracast-compatible" describes the protocol it implements.
