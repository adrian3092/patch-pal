<div align="center">
  <img src="assets/icon/icon-128.png" alt="Patch Pal icon" width="84" height="84">
  <h1>Patch Pal</h1>
  <p><strong>A fast, native Windows 11 app that scans your installed programs and updates them across winget, Scoop, and Chocolatey.</strong></p>
  <p>Code-signed &bull; Zero telemetry &bull; Native x64 &amp; ARM64 &bull; No .NET install required &bull; Headless CLI reports</p>

  <p>
    <a href="https://github.com/adrian3092/patch-pal/releases/latest">
      <img alt="Latest release" src="https://img.shields.io/github/v/release/adrian3092/patch-pal?style=flat-square&amp;label=release&amp;color=0078D4">
    </a>
    <a href="https://github.com/adrian3092/patch-pal/releases">
      <img alt="GitHub downloads" src="https://img.shields.io/github/downloads/adrian3092/patch-pal/total?style=flat-square&amp;color=2ea043">
    </a>
    <a href="https://github.com/adrian3092/patch-pal/actions/workflows/ci.yml">
      <img alt="CI status" src="https://img.shields.io/github/actions/workflow/status/adrian3092/patch-pal/ci.yml?branch=main&amp;style=flat-square&amp;label=CI">
    </a>
    <img alt="Platform" src="https://img.shields.io/badge/Windows-10%20%7C%2011%20(x64%20%26%20ARM64)-0078D4?style=flat-square">
    <a href="LICENSE">
      <img alt="License: MIT" src="https://img.shields.io/github/license/adrian3092/patch-pal?style=flat-square">
    </a>
  </p>

  <p>
    <a href="https://github.com/adrian3092/patch-pal/releases/latest"><strong>Download Latest Release</strong></a>
    &nbsp;&middot;&nbsp;
    <a href="#why-patch-pal">Why Patch Pal?</a>
    &nbsp;&middot;&nbsp;
    <a href="#install">Install</a>
    &nbsp;&middot;&nbsp;
    <a href="#cli">CLI &amp; Reports</a>
    &nbsp;&middot;&nbsp;
    <a href="#faq">FAQ</a>
  </p>
</div>

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="assets/screenshots/updates-dark.png">
  <img alt="Patch Pal's Updates page listing seven programs with updates available" src="assets/screenshots/updates-light.png">
</picture>

---

## Why Patch Pal?

Windows has great package managers, and full package-store GUIs like UniGetUI already exist. **Patch Pal is built for a narrower job—and tries to do it cleanly:**

- **Focused strictly on patching, not an app store.** Open it, see what's outdated, click **Update all**, and close it. No package-browser clutter, ads, or background services.
- **Registry-first inventory.** Reads the same Uninstall registry keys as **Programs and Features** (HKLM + HKCU + WOW6432Node) and cross-references **winget**, **Scoop**, and **Chocolatey** in parallel—so you see *every* installed app, including ones **Not tracked** by any package manager.
- **Handles real-world winget quirks.** Detects when Windows silently holds a Store/MSIX update (such as ChatGPT or Claude) while the app is running in the background, and can close and finish it automatically. On ARM64 PCs, tells you when a failure is caused by a missing ARM64 installer instead of leaving you with a cryptic error.
- **GUI for desktop users, CLI for automation.** Run interactive one-click updates in a native Fluent Windows 11 interface, or schedule headless `--export-html` / `--export-csv` audit reports via Task Scheduler.
- **Trustworthy by default.** Authenticode code-signed releases (v2.3.0+), zero telemetry, open-source MIT license, and a self-contained .NET 10 binary with no runtime prerequisites.

## Features

- **Native Windows 11 Fluent UI** (WPF on .NET 10) with light, dark, and system themes across **Updates**, **All apps**, **History**, and **Settings**.
- **Parallel multi-manager scanning** across winget, Scoop, and Chocolatey—first scan typically finishes in 5–15 seconds.
- **Per-app, selected, or bulk updates** with live in-place progress and persistent failure reasons that stay visible across rescans.
- **Automatic held-update completion** for background Store/MSIX apps (configurable in Settings).
- **Update history with full logs** so you can see what changed, when it ran, and why anything failed.
- **Headless CLI & standalone reports** (`--no-gui`, `--export-csv`, `--export-html`) for scheduled tasks and patch audits.
- **Native x64 and ARM64 builds** (Intel/AMD and Snapdragon Copilot+ PCs) with zero .NET prerequisites.

## Requirements

- Windows 10 1809+ or Windows 11 (**x64** or **ARM64**).
- At least one supported package manager for update detection:
  - [winget](https://learn.microsoft.com/windows/package-manager/winget/) — pre-installed on modern Windows (otherwise install **App Installer** from the Microsoft Store).
  - [Scoop](https://scoop.sh/) — optional.
  - [Chocolatey](https://chocolatey.org/) — optional.
- **No .NET runtime needed** — the release bundles everything it needs.

## Install

Download from the **[latest GitHub release](https://github.com/adrian3092/patch-pal/releases/latest)** (every release includes `SHA256SUMS.txt` and Authenticode signatures from v2.3.0+):

| Format | Intel / AMD (x64) | ARM64 (Snapdragon, etc.) | Best for |
|---|---|---|---|
| **Installer** *(recommended)* | `PatchPal-Setup-x.y.z-x64.exe` | `PatchPal-Setup-x.y.z-arm64.exe` | Most users (installs to `Program Files`, adds Start menu shortcut, uninstalls via Windows Settings) |
| **Portable zip** | `PatchPal-portable-x.y.z-x64.zip` | `PatchPal-portable-x.y.z-arm64.zip` | Manual placement in an admin-protected folder |

### Installer (recommended)

1. Download `PatchPal-Setup-x.y.z-x64.exe` (or `-arm64.exe`) from the [latest release](https://github.com/adrian3092/patch-pal/releases/latest).
2. Run it, approve the UAC prompt, and finish the wizard.
3. Launch **Patch Pal** from the Start menu.

> [!NOTE]
> Patch Pal runs as administrator so package-manager upgrades don't trigger per-app UAC prompts. Setup installs it into `Program Files` (where only administrators can modify files) so non-admin processes can't tamper with the executable.

<details>
<summary>Upgrading from v2.1.0 or earlier ("just for me" install)</summary>

If you previously installed v2.1.0 or earlier into `%LOCALAPPDATA%\Programs\PatchPal`, Setup removes that old copy automatically while keeping your settings and update history. If Setup can't remove it (for example, when a different admin account approves the UAC prompt), uninstall the old copy from **Settings → Apps → Installed apps**.

</details>

### Portable zip

1. Download `PatchPal-portable-x.y.z-x64.zip` (or `-arm64.zip`).
2. Right-click the zip → **Properties** → tick **Unblock** → **OK**.
3. Extract the entire folder (keeping `PatchPal.exe` and its `*_cor3.dll` files together) into an admin-only directory such as `C:\Program Files\PatchPal` — not `Downloads` or your Desktop.
4. Run **`PatchPal.exe`**.

### From source

```powershell
git clone https://github.com/adrian3092/patch-pal.git
cd patch-pal
dotnet run --project src/PatchPal.App
```

Requires the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0).

## Usage

### GUI

Just run `PatchPal.exe`. Scan, review, and update from the **Updates** page; browse everything installed on **All apps**; review past updates (including failure logs) on **History**.

### CLI

Run the same exe with flags for headless use:

| Flag | Description |
|---|---|
| `--no-gui` | Print available updates to the console and exit |
| `--export-csv <path>` | Write a CSV report and exit |
| `--export-html <path>` | Write a stand-alone HTML report and exit |
| `--source <list>` | Restrict sources: `winget,scoop,chocolatey` (default: the sources enabled in Settings) |
| `--include-system-components` | Include Windows components and hotfixes (also on when enabled in Settings) |

```powershell
# Print updates to the console
PatchPal.exe --no-gui

# Generate a stand-alone HTML report
PatchPal.exe --export-html report.html

# Generate a CSV (handy for scheduled tasks)
PatchPal.exe --export-csv "$env:USERPROFILE\Desktop\updates.csv"

# Restrict to specific package managers
PatchPal.exe --no-gui --source winget
PatchPal.exe --no-gui --source scoop,chocolatey

# Include Windows components and hotfixes
PatchPal.exe --no-gui --include-system-components
```

Exit code `0` on success, `1` on error. The CLI is scan/export only; running upgrades is done from the GUI.

## Schedule a daily check

Run this once in an admin PowerShell window. It creates a Task Scheduler job that writes a fresh HTML report at 9 a.m. (adjust the report path; the exe path is where the installer puts it). The task runs as administrator, so it must point at a copy only an administrator can change, such as the one in Program Files, never one in your user folder. `-RunLevel Highest` is required: Patch Pal requests administrator rights, and a task without it can't show the UAC prompt.

```powershell
$action  = New-ScheduledTaskAction -Execute "$env:ProgramFiles\PatchPal\PatchPal.exe" `
    -Argument '--export-html "C:\Tools\PatchPal\latest.html"'
$trigger = New-ScheduledTaskTrigger -Daily -At 9am
Register-ScheduledTask -TaskName 'Patch Pal Daily' -Action $action -Trigger $trigger -RunLevel Highest
```

## How it works

```
+---------------------------+
|  Registry Uninstall keys  |  <-- HKLM, HKCU, WOW6432Node
+-------------+-------------+
              |
              v
+---------------------------+      +---------------------+
|  Installed program list   |      |  winget upgrade     |
+-------------+-------------+      |  scoop status       |
              |                    |  choco outdated -r  |
              |                    +----------+----------+
              |                               |  (queried in parallel)
              +---------+---------+-----------+
                        |         |
                        v         v
              +-------------------------+
              |  Name match + version   |  <-- exact, then base-name,
              |  comparison             |      then word-boundary
              +-----------+-------------+
                          |
                          v
              +-------------------------+
              |     GUI  /  CLI         |
              +-------------------------+
```

The **Source** column tells you which manager owns each update; updating dispatches to the correct CLI (`winget upgrade`, `scoop update`, `choco upgrade`). Patch Pal asks for administrator rights once at launch, so individual upgrades run silently in the background with their output captured in History.

## FAQ

**Does it modify anything on its own?**
No. It only reads the registry and queries package managers. Updates only run when you explicitly click an Update button in the GUI.

**Why does Windows say "Windows protected your PC"?**
Releases from v2.3.0 on are code signed, so Windows shows the publisher's name instead of "Unknown publisher". SmartScreen can still warn about a download until enough people have run it, because its trust builds up over time even for signed files. Check the signature (**Properties → Digital Signatures**) and the SHA-256 hash (see below), then click **More info → Run anyway**. For the portable zip, right-click it → **Properties** → **Unblock** before extracting.

**Why is the download so big?**
The exe bundles the entire .NET runtime so it runs on any machine with zero prerequisites: no .NET install, no PowerShell version requirements.

**A program shows "Not tracked" but I know there's an update.**
"Not tracked" means the program isn't in any of the package-manager catalogs, so Patch Pal can't see or apply updates for it; it can only report on what winget/Scoop/Chocolatey know about. For full coverage, install winget at minimum.

**Does it support PortableApps / Microsoft Store / Steam / etc.?**
Microsoft Store apps appear if winget can see them (it usually can). Steam and other store-managed apps are listed as installed, but their own clients handle their updates.

**Why does Microsoft Edge say "Updates itself" instead of offering an update?**
Windows installs Edge with Edge's own installer, but winget only has Edge as an MSI package, and winget refuses to upgrade across installer types. Edge keeps itself current through Edge Update; to update right away, open Edge and go to **Settings → About Microsoft Edge**.

**Why does it ask for administrator rights at launch?**
winget and Chocolatey need admin rights to update machine-wide installs. Asking once at startup means no per-update UAC prompts and no flashing console windows, and it lets Patch Pal capture each upgrade's output for the History page. Standard-user accounts will need an administrator to approve the prompt.

Scoop is a per-user tool, so Patch Pal runs it with your normal rights, not as admin. Scoop apps installed for all users (`scoop install -g`) need admin to update; Patch Pal won't run Scoop as admin for them, so update those from an admin prompt with `scoop update -g <app>`. Chocolatey is used only when it's installed in a folder only an administrator can change, as its installer sets it up.

## Verify a release

Each GitHub release includes a `SHA256SUMS.txt`. Verify a downloaded artifact:

```powershell
Get-FileHash .\PatchPal-Setup-2.3.0-x64.exe -Algorithm SHA256
```

Compare against the published hash before running. Releases from v2.3.0 on also carry an Authenticode signature; check the file's **Properties → Digital Signatures** tab. Releases up to v2.2.0 are unsigned.

## Privacy

Patch Pal does not send any information to other networked systems unless the user, or the person installing or operating it, asks it to. It has no telemetry. To find and install updates it runs the package managers on your PC (winget, Scoop, Chocolatey), which contact their own servers under their own privacy policies (for winget, the [Microsoft Privacy Statement](https://privacy.microsoft.com/privacystatement)).

## Building releases

```powershell
# Publish the self-contained exe (per architecture). WPF's native *_cor3.dll files
# land beside PatchPal.exe and must ship with it.
dotnet publish src/PatchPal.App -c Release -r win-x64 --self-contained `
  -p:PublishSingleFile=true -o dist/publish-x64

# Build the installer (requires Inno Setup 6 installed)
& "C:\Program Files (x86)\Inno Setup 6\ISCC.exe" `
  /DMyAppVersion=2.3.0 /DMyAppArch=x64 /DMySourceDir=..\dist\publish-x64 `
  installer\setup.iss
```

Swap `win-x64` / `x64` for `win-arm64` / `arm64` to build the ARM64 artifacts.

CI builds a draft release when a version tag is pushed: `git tag v2.3.0 && git push --tags`. See [`.github/workflows/release.yml`](.github/workflows/release.yml) for details.

## Contributing

PRs welcome. Please:

1. Open an issue first for non-trivial changes.
2. Use the .NET 10 SDK; `dotnet test` must pass.
3. Keep `PatchPal.Core` UI-free; all WPF code lives in `PatchPal.App`.

## License

[MIT](LICENSE).
