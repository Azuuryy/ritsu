# Platform and renderer gate inventory (2026-12-11)

Read-only inventory. Repo root: `C:/Users/natha/ritsu`. HEAD at the time of the search: `f994ecbe22`. Paths below are relative to the repo root unless marked otherwise.

Tags used: `verified: <command or file:line>` where I read or searched the code; `belief: check` where the claim is my reading and has not been run. `portable`, `Windows-only`, `unknown` follow the brief's definitions, with the reason stated.

Origin (Ritsu vs upstream Torii/osu!lazer) was checked only for three files with `git log --diff-filter=A`: `client/osu.Game/Beatmaps/PerfectPerformanceWorker.cs` (added in `976d1198ea`), `client/osu.Game/Performance/RitsuFrameProfilerController.cs` (added in `f17614a1b0`), and `client/osu.Desktop/Updater/RitsuWindowsUpdateManager.cs` (listed in the `git log -3` of the updater files, `c5135e7769`). Other files are marked "origin unknown" and were not checked with `git blame`.

## 0. Headline findings

- verified: `client/osu.Game/Offline/RitsuOffline.cs:8` is `public static bool Enabled => true;`. In `client/osu.Desktop/OsuGameDesktop.cs:117-118`, `if (RitsuOffline.Enabled) return ... ? new RitsuWindowsUpdateManager() : new UpdateManager();` runs before the `VelopackUpdateManager` (`OsuGameDesktop.cs:126`) and `NoActionUpdateManager` (`OsuGameDesktop.cs:124`) returns. In this revision those two returns are unreachable.
- verified: the update source that the reachable code uses is `RitsuWindowsUpdateManager.cs:32` `https://github.com/Azuuryy/ritsu`, a Windows x64 Velopack path with an RSA signature check (`RitsuWindowsUpdateManager.cs:124-131, 170-177, 182`). The `ShikkesoraSIM/torii-osu` feeds (`VelopackUpdateManager.cs:149,153,164,332`, `NoActionUpdateManager.cs:41`) and the macOS `curl ... install-mac.sh | bash` path (`VelopackUpdateManager.cs:385-392`, host `lazer.shikkesora.com`) are present in source but are not reached from the desktop entry point in this revision (see headline 1).
- verified: the Max PP worker (`--ritsu-pp-worker`) runs on every OS with no OS guard in its launch code. Only the power-throttling call is Windows-only (`PerfectPerformanceWorker.cs:341-361`). It sets `DOTNET_gcServer=1` (`PerfectPerformanceWorker.cs:120`).
- verified: the frame profiler is gated to Windows and Linux (`client/osu.Game/Performance/RitsuFrameProfilerController.cs:34`), so macOS is excluded by design. `docs/commands/ritsu.md:36-38` says the same ("sous Windows ou Linux").
- verified: the framework's renderer list per OS is in `toriirefresh-framework/osu.Framework/Platform/GameHost.cs:884-930` (section 2). The framework checkout is at commit `25e68d530f7116437c4cfaf127169ac4d6619927`, matching `dependencies.json` (`verified: git -C toriirefresh-framework rev-parse HEAD`).
- verified: the active build scripts produce Windows x64 only for the installer and update package. `Package.ps1` is the only script that publishes Linux and macOS, and its own header says those builds are cross-published previews (section 3).
- verified: the one tracked CI workflow that runs on a hosted runner (`.github/workflows/github-releases-to-discord.yml:31`) is a notifier. All client workflows under `client/.github/workflows/` are `.disabled`.

## 1. Platform APIs in client code (Ritsu-specific vs upstream)

Search: `grep -rnE "OperatingSystem\.Is|RuntimeInformation|Environment\.OSVersion|ProcessArchitecture|DllImport|LibraryImport|Process\.Start|Registry|SetPriorityClass|PriorityClass|[Ee]fficiency"` over `client/osu.Game`, `client/osu.Game.Rulesets.Osu` and `client/osu.Desktop`. It returned 122 lines (verified: count command). The pattern also matches `NewFeatureRegistry`, `AuraRegistry`, `RitsuCommandRegistry` and the word "efficiency" in comments, which are false positives. `client/osu.Game.Rulesets.Osu` had no match (verified: the grep covered that path). The search covered the working tree, so untracked files were included.

### 1a. Ritsu PP worker, power and priority

| Location | What | Tag | Reason |
|---|---|---|---|
| `client/osu.Game/Beatmaps/PerfectPerformanceWorker.cs:47` | `ARGUMENT = "--ritsu-pp-worker"` | portable | No OS guard in the launch path. Origin: Ritsu (`976d1198ea`). |
| `client/osu.Desktop/Program.cs:321-328` | Worker entry point, `Environment.ProcessPath` set as worker executable | portable | Runs before any OS branch. verified: file:line. |
| `PerfectPerformanceWorker.cs:76-82, 94` | `ProcessPriorityClass` mapping and `process.PriorityClass = ...` | unknown | Portable .NET API. Whether priority is honoured on Linux/macOS is not verified. belief: check. |
| `PerfectPerformanceWorker.cs:120-122` | `DOTNET_gcServer=1`, `DOTNET_GCDynamicAdaptationMode=0`, `DOTNET_TieredCompilation=0` for the child process | portable | Environment variables set on every OS. The .NET runtime honours them on Linux/macOS: belief: check. |
| `PerfectPerformanceWorker.cs:124` | `Process.Start(info)` for the worker | portable | No OS guard in the file apart from line 346 (verified: grep for `OperatingSystem|RuntimeInfo` in the file). |
| `PerfectPerformanceWorker.cs:341-349` | `disablePowerThrottling()` returns early unless `OperatingSystem.IsWindows()` | Windows-only | Explicit guard at line 346. Ritsu-specific comment at 341 about "efficiency-mode". |
| `PerfectPerformanceWorker.cs:361` | `[DllImport("kernel32.dll")] SetProcessInformation` | Windows-only | kernel32 import; only called from the guarded method. |
| `client/osu.Game/Beatmaps/BeatmapDifficultyCache.cs:103` | `DefaultPerformanceWorkers` uses `GCSettings.IsServerGC` | portable | Runtime API. |

### 1b. Hardware fingerprint (origin unknown; `Software\Torii` key suggests Torii)

| Location | What | Tag | Reason |
|---|---|---|---|
| `client/osu.Game/Online/HardwareFingerprint.cs:58-71, 100-128` | `RuntimeInformation.OSDescription` and `ProcessArchitecture`, then Windows, macOS and Linux branches | Windows-only for the Windows branch, unknown for macOS and Linux | Branches exist (verified: file:line). The macOS and Linux reads were not inspected. |
| `HardwareFingerprint.cs:164-183` | Registry reads (MachineGuid, CPU name, BIOS strings) | Windows-only | Under guard at line 329 and in `readWindowsRegistryString` (line 350). |
| `HardwareFingerprint.cs:315` | `[DllImport("kernel32.dll")]` | Windows-only | Guarded at line 329. |
| `HardwareFingerprint.cs:348-420` | Reflection-based registry helpers (`Microsoft.Win32.Registry` via `Type.GetType`) | Windows-only | Each helper returns early unless `IsWindows()` (lines 350, 382, 414). |
| `HardwareFingerprint.cs:473` | `Process.Start(psi)` | unknown | Program not inspected. |
| `HardwareFingerprint.cs:527-580` | Device token in file (Linux branch at 527) and in `HKCU\Software\Torii\DeviceToken` (lines 553, 576-580) | Windows-only for the registry fallback | Guards at 551 and 576. |

### 1c. Hard links

| Location | What | Tag | Reason |
|---|---|---|---|
| `client/osu.Game/IO/HardLinkHelper.cs:65-100` | OS switch for Windows, Linux and macOS | unknown for Linux and macOS | Branches exist; runtime behaviour not run. |
| `HardLinkHelper.cs:111-129` | `kernel32` `CreateHardLink`, `CreateFile`, `GetFileInformationByHandle`, `CloseHandle` | Windows-only | kernel32 imports. |
| `HardLinkHelper.cs:152-156` | `libc` `link` and `stat` | unknown | libc on Linux and macOS, not run. |

### 1d. Windows desktop shell (origin unknown)

| Location | What | Tag | Reason |
|---|---|---|---|
| `client/osu.Desktop/Program.cs:297-298, 308-311` | `user32 MessageBoxW` in `logFatalError` | Windows-only | Guard at 308. |
| `Program.cs:338-345` | `VelopackApp.Build().SetAutoApplyOnStartup(false).Run()` and update-hook args | Windows-only | Guard at 338. |
| `Program.cs:347-369` | Windows version check (`Environment.OSVersion.Version`) and SDL message box | Windows-only | Guard at 347. |
| `Program.cs:374-375` | `NVAPI.ThreadedOptimisations` | Windows-only | Guard at 374. NVAPI is `client/osu.Desktop/NVAPI.cs:417-423` (`kernel32` `LoadLibrary`, `nvapi.dll`, `nvapi64.dll`). |
| `Program.cs:394-398` | Forces `OSU_SDL3=1` on non-Windows when ForceSDL3 is set | unknown | Linux and macOS path; behaviour not run. |
| `Program.cs:406-415` | Linux SDL thread env (`SDL_THREAD_PRIORITY_POLICY`, `SDL_THREAD_FORCE_REALTIME_TIME_CRITICAL`) | Linux-only | Guard at 406. |
| `Program.cs:449-460` | Renderer config and `NovaRendererBootstrap.PrepareRenderer` | Windows-only or Linux (`IsWindows() || IsLinux()`) | Guard at 449. No macOS path. |
| `Program.cs:572-579` | `VelopackApp.Build()` and `app.Run()` | unknown | No guard. Runs on every OS. Linux and macOS behaviour not verified. |
| `Program.cs:576-577` | `configureWindows(app)` | Windows-only | Guard at 576. |
| `Program.cs:585` | `WindowsAssociationManager.InstallAssociations()` | Windows-only | Inside `configureWindows`. |
| `client/osu.Desktop/Windows/WindowsKey.cs:91-97` | `user32` `SetWindowsHookExA`, `UnhookWindowsHookEx`, `CallNextHookEx` | Windows-only | Lives under `osu.Desktop/Windows/`. Caller `OsuGameDesktop.cs:181` (`GameplayWinKeyBlocker`) was not checked for a guard. belief: check. |
| `client/osu.Desktop/Windows/WindowsAssociationManager.cs:160-385` | `Shell32` import and `HKCU` registry writes | Windows-only | Lives under `osu.Desktop/Windows/`. |
| `client/osu.Desktop/OsuGameDesktop.cs:71-104` | Stable install path from `Registry.ClassesRoot` | Windows-only | Guard at line 71. |
| `OsuGameDesktop.cs:147` | `Process.Start(new ProcessStartInfo ...)` | unknown | Not inspected. |

### 1e. Ritsu updater

| Location | What | Tag | Reason |
|---|---|---|---|
| `client/osu.Desktop/Updater/RitsuWindowsUpdateManager.cs:32` | `repository = "https://github.com/Azuuryy/ritsu"` | Windows-only (reachable path) | Only used by `RitsuWindowsUpdateManager`. Ritsu-specific (`c5135e7769`). |
| `RitsuWindowsUpdateManager.cs:35` | `OperatingSystem.IsWindows() && ProcessArchitecture == X64` for the Velopack locator | Windows-only | Explicit guard. |
| `RitsuWindowsUpdateManager.cs:124-131, 170-177, 182` | Downloads `Ritsu-win-x64.update.sig` and checks RSA PKCS1 SHA-256 against embedded `Ritsu.UpdatePublicKey.pem` | Windows-only | Signature path is part of the Windows update flow. |
| `client/osu.Desktop/Updater/VelopackUpdateManager.cs:149-164` | Torii update sources, `github.com/ShikkesoraSIM/torii-osu` | portable in code, but unreachable in this revision | See headline 1. |
| `VelopackUpdateManager.cs:173-178` | macOS manual path, `if (RuntimeInfo.OS == macOS && !velopackManagesThisInstall)` | unknown | Unreachable in this revision (`OsuGameDesktop.cs:118`). |
| `VelopackUpdateManager.cs:385-392` | `/bin/bash -c "curl -fsSL https://lazer.shikkesora.com/install-mac.sh | bash -s -- ..."` | unknown (macOS) | Reaches a host outside the GitHub feed named by AGENTS.md. Unreachable in this revision. |
| `client/osu.Game/Updater/NoActionUpdateManager.cs:41` and `MobileUpdateNotifier.cs:58` | `api.github.com/repos/ShikkesoraSIM/torii-osu/releases` | portable in code | Not reached on desktop in this revision (`OsuGameDesktop.cs:124`). `OsuGameAndroid.cs:132` and `OsuGameIOS.cs:71` use `MobileUpdateNotifier`. |
| `client/osu.Game/Updater/UpdateManager.cs:82` | Base manager opens `https://github.com/ppy/osu` externally | unknown | The base manager is what macOS and Linux get now (`OsuGameDesktop.cs:118`). Its behaviour on those OSes was not read. |

### 1f. Other

| Location | What | Tag | Reason |
|---|---|---|---|
| `client/osu.Game/Utils/SentryLogger.cs:185` | `Environment.OSVersion` as a Sentry tag | portable | API call on all OSes. Telemetry is out of scope for the feature rule. |
| `client/osu.Game/Mapperatorinator/MapperatorinatorReadiness.cs:430` | `IsAppleSilicon` (macOS and `Arm64`) | portable API, unknown behaviour | Pure check. |
| `client/osu.Game/Mapperatorinator/MapperatorinatorRunner.cs` | Multiple `Process.Start` calls: `nvidia-smi` (1303, 1358), `lspci -d 1002:` (1725), `powershell` (1683), `ffmpeg` (1245), process starts at 882, 1248, 1695, 2329. OS branches at 626, 927, 1495-1498 (ROCm on Linux guarded by `/dev/kfd`) and 260 (PyTorch CPU wheel on Linux). | unknown | Origin not checked (`git log --diff-filter=A` returned nothing for this file, so history is unclear). The guards around 1303 and 1358 were not read. |
| `client/osu.Desktop/NVAPI.cs:417-423` | `kernel32 LoadLibrary`, `nvapi.dll`, `nvapi64.dll` | Windows-only | Called only under the guard at `Program.cs:374`. |

### 1g. Settings UI guards

| Location | What | Tag | Reason |
|---|---|---|---|
| `client/osu.Game/Overlays/Settings/Sections/Graphics/RendererSettings.cs:42-50` | Hides Vulkan renderer items unless Windows or Linux | portable (UI) | Comment says `torii:`, so Torii-origin. |
| `RendererSettings.cs:126-...` | Force-SDL3 toggle shown only on non-Windows, non-Android, non-iOS | unknown | Shows on Linux and macOS. The effect on macOS is not verified. |
| `client/osu.Game/Performance/RitsuFrameProfilerController.cs:34` | `IsSupported => OperatingSystem.IsWindows() || OperatingSystem.IsLinux()` | Windows and Linux only | Explicit feature gate. Ritsu-specific (`f17614a1b0`). |

## 2. Updater, worker, GC, profiler, shaders, renderers

### 2a. Updater and its worker

- Windows-only in this revision. Reachable path: `client/osu.Desktop/OsuGameDesktop.cs:117-118` returns `RitsuWindowsUpdateManager` when `IsManagedInstallation` (Windows, x64, and `AppId == "Ritsu.Desktop"`, `RitsuWindowsUpdateManager.cs:35, 40-41`). Otherwise it returns the base `UpdateManager` (`OsuGameDesktop.cs:118`).
- Feed: `https://github.com/Azuuryy/ritsu` (`RitsuWindowsUpdateManager.cs:32`), channel `win-x64` (line 31), app id `Ritsu.Desktop` (line 30). Matches AGENTS.md for Windows.
- Signature: `RitsuWindowsUpdateManager.cs:124` downloads `Ritsu-win-x64.update.sig`, and `:128-131` throws if verification fails. The key is loaded from the embedded resource `Ritsu.UpdatePublicKey.pem` (line 182) and checked with RSA PKCS1 SHA-256 (lines 175-177).
- Packaging of the signed update: `Package-WindowsUpdate.ps1:12` throws unless `$IsWindows`; `:47` publishes `-r win-x64 --self-contained true`; `:53` runs `vpk ... --channel win-x64`; `:59-61` writes `Ritsu-win-x64.update.sig`.
- Worker process for the updater: none found. The `Velopack` dependency's update flow is the only other process path (`VelopackUpdateManager.cs:392` for the unreachable macOS script). belief: check.
- Non-Windows update status: Linux and macOS use the base `UpdateManager` (`OsuGameDesktop.cs:118`). `ROADMAP.md:112` says "Define update support for Linux and macOS, which still use manual downloads." Consistent with the code as read.

### 2b. `--ritsu-pp-worker` and server GC

- Entry: `Program.cs:321-326`. Cross-OS, no guard.
- Server GC: `PerfectPerformanceWorker.cs:120` sets `DOTNET_gcServer=1` for the child process; the parent reads `GCSettings.IsServerGC` at `BeatmapDifficultyCache.cs:103` and `PerfectPerformanceWorker.cs:272`. The benchmark `client/osu.Game.Tests/NonVisual/RitsuPerfectPerformanceBenchmark.Parallel.cs:33, 90` references `DOTNET_gcServer=1`.
- Tag: portable in code (no OS guard on the path). Behaviour on Linux and macOS is unknown (not run).

### 2c. Frame profiler

- Gate: `client/osu.Game/Performance/RitsuFrameProfilerController.cs:34`, `IsSupported` is Windows or Linux. `CanStart` at line 36 also requires `profiler.CanStart`.
- The profiler files `client/osu.Game/Performance/RitsuFrameProfiler.cs`, `RitsuFrameProfiler.Continuous.cs` and `RitsuFrameProfiler.Spikes.cs` contain no match for the platform-API pattern (verified: the grep in section 1 returned no hits for those files). belief: check for other platform calls (for example `Stopwatch` or `GC` counters, not searched).
- Tag: Windows and Linux only, by explicit gate. macOS is not supported by this feature (verified: file:line).
- Framework-side profile capture: `patches/framework-offline.patch:192` (`osu.Framework/Statistics/FrameProfileCapture.cs`). Not inspected for platform calls.

### 2d. Ritsu shaders

Files (verified: `git ls-files client/osu.Game/Shaders`):
- `client/osu.Game/Shaders/sh_RitsuRecolourTexture.fs`
- `client/osu.Game/Shaders/sh_RitsuGradientTexture.fs`
- `client/osu.Game/Shaders/sh_RitsuGradientPath.fs`
- `client/osu.Game/Shaders/sh_RitsuGradientTriangle.vs`
- `client/osu.Game/Shaders/sh_RitsuGradientTriangle.fs`

Embedded in `client/osu.Game/osu.Game.csproj:66-70` as `EmbeddedResource`. Consumers are documented in `client/osu.Game/Skinning/Retouches/RitsuGradientEffect.cs:23` (`sh_RitsuGradientTexture.fs`) and `RitsuPathGradientEffect.cs:21` (`sh_RitsuGradientPath.fs`). The consumer of `sh_RitsuRecolourTexture.fs` and `sh_RitsuGradientTriangle.*` was not identified (unknown).

Renderer support (from the framework at `25e68d5`):
- `toriirefresh-framework/osu.Framework/Configuration/RendererType.cs` enumerates: Automatic, Metal, Vulkan, Direct3D11, OpenGL, Direct3D11_DXVK (Nova), OpenGL_Zink (Nova), Deferred_Metal, Deferred_Vulkan, Deferred_Direct3D11, Deferred_OpenGL.
- `toriirefresh-framework/osu.Framework/Platform/GameHost.cs:884-930` `GetPreferredRenderersForCurrentPlatform()`:
  - Windows: Direct3D11, Direct3D11_DXVK, Vulkan, OpenGL, OpenGL_Zink, Deferred_Direct3D11, Deferred_Vulkan.
  - Linux: Vulkan, OpenGL, OpenGL_Zink, Deferred_OpenGL, Deferred_Vulkan.
  - macOS: Metal, Deferred_Metal, OpenGL.
  - iOS: Metal, Deferred_Metal (GL not supported, per the comment at line 917).
  - Android: OpenGL only.
- Renderer dispatch: `GameHost.cs:966-1010`.
- Whether each Ritsu shader compiles and renders correctly on each renderer: unknown. Not tested, and the framework's shader translation was not read.
- Tag for shaders: unknown (renderer behaviour), with the list above as the framework's stated support.

### 2e. Nova renderer bootstrap (Windows and Linux)

- `client/osu.Desktop/Windows/NovaRendererBootstrap.cs:20` Windows path copies DXVK or Zink DLLs (`opengl32.dll`, `libgallium_wgl.dll`, line 14) into the base directory.
- Line 37 Linux path sets `MESA_LOADER_DRIVER_OVERRIDE=zink` and `GALLIUM_DRIVER=zink`.
- Tag: Windows-only and Linux-only branches. The Windows Zink DLL is committed at `client/osu.Desktop/runtimes/win-x64/zink/libgallium_wgl.dll` (verified: git grep binary match).

### 2f. Framework patch touching Windows-only code

- `patches/framework-offline.patch:1001` touches `osu.Framework/Platform/Windows/WindowsMouseHandler.SDL2.cs` (Windows-only file). Recorded for completeness.

## 3. Build and packaging

What each script and project targets today:

| Item | Target | Evidence |
|---|---|---|
| `Build.ps1:7, 13` | `win-x64`, self-contained | verified: file:line |
| `Build.ps1:23` | Writes `Launch Ritsu.cmd` (Windows launcher) | verified |
| `Pipeline.ps1:9-16` | Checks `artifacts/Ritsu-<version>-win-x64.zip` only | verified |
| `Verify.ps1` | Windows only: `Start-Process`, `framework.ini`, Windows PowerShell comment at line 40 | verified |
| `Package.ps1:13-14` | `[ValidateSet('win-x64','linux-x64','osx-x64','osx-arm64')]`, default all four | verified |
| `Package.ps1:9-11` | Header: "The Windows package is the only one that can be launched and validated on Windows; the Linux and macOS packages are cross-published previews." | verified |
| `Package.ps1:45-47` | `dotnet publish -r $rid --self-contained true`, `PublishSingleFile=false` | verified |
| `Package.ps1:64` | Calls `tools/package-artifacts.py` | verified. The script was not read: unknown what it produces. |
| `Package-WindowsUpdate.ps1:12, 47, 53` | Windows only, `win-x64`, Velopack `vpk --channel win-x64` | verified |
| `osu.Desktop/osu.Desktop.csproj:3` | `net11.0` | verified |
| `osu.Desktop/osu.Desktop.csproj:16` | `RuntimeIdentifiers` = `win-x64;linux-x64;osx-x64;osx-arm64` | verified |
| `osu.Game/osu.Game.csproj:3` | `net10.0`, no `RuntimeIdentifiers` | verified |
| `tools/Ritsu.Validation/Ritsu.Validation.csproj:4` | `net11.0` | verified |
| `Torii.CosmeticCreator.csproj:13` | `RuntimeIdentifiers` = the four desktop RIDs | verified |

- Searches for `RuntimeIdentifier` over `*.csproj`, `*.props`, `*.targets` (non-Templates, non-Tests), and for `win-arm64` over `*.ps1`, `*.bat`, `*.sh`, `*.csproj`, `*.props`, `*.targets`, did not match for win-arm64. Ritsu's own RID list therefore has no Windows arm64 or Linux arm64 target (verified: the search results).
- Android RID: `client/osu.Android.props:8` `android-arm64` (Torii, not Ritsu's desktop build).
- CI: the only tracked workflow in the repo root is `.github/workflows/github-releases-to-discord.yml`, `runs-on: ubuntu-latest` at line 31. It posts release notes to Discord (verified: file). Every file under `client/.github/workflows/` is `.disabled` (verified: `git ls-files`).
- The disabled upstream `client/.github/workflows/build-gu.yml.disabled:128-152` matrix lists `win-x64`, `win-arm64`, `linux-x64`, `linux-arm64`, `osx-x64`, `osx-arm64`, and `android`. It is disabled and is not used by Ritsu's scripts (verified: file:line). Ritsu's release tool `client/release.ps1:5` says "build-gu.yml sees the v* tag and publishes", which refers to a disabled workflow. `client/release.ps1:50` asks for `yes` by Read-Host before pushing a tag (verified). belief: check whether any release pipeline is active outside this repo.
- The macOS code comment in `VelopackUpdateManager.cs:~167-170` says "el bundle se arma a mano en el CI (cross-compilado, sin velopack)". The CI it refers to is the disabled workflow (belief: check).
- `client/release.bat` and `client/release-nova.bat` call `release.ps1` with and without `-Nova`.

## 4. What the docs claim about platforms (quoted)

- `README.md:62`: "Download the latest build from the [releases page](https://github.com/Azuuryy/ritsu/releases/latest) (Windows, macOS and Linux)." (verified: git grep)
- `INSTALLATION.md:5`: "Download the Windows x64 package from GitHub Releases ..." (verified)
- `INSTALLATION.md:7`: "Each release also has Linux x64 and macOS (Intel and Apple Silicon) archives. They are cross-published preview builds that are not tested on those systems, and the macOS app is unsigned, so Gatekeeper warns befor..." (verified)
- `INSTALLATION.md:19`: "Requirements: Windows x64, Git and the .NET 11 SDK ..." (verified)
- `INSTALLATION.md:23`: "`Package-WindowsUpdate.ps1` builds the Windows x64 installer and the matching full Velopack package ..." (verified)
- `INSTALLATION.md:58`: "This publishes Windows, Linux and macOS builds and writes the archives and their `.sha256` sidecars to `artifacts/`. Only the Windows package is launched and validated on Windows; the Linux and macOS packages ar..." (verified)
- `ROADMAP.md:5`: "Ritsu started as a portable Windows x64 Torii client with local play ..." (verified)
- `ROADMAP.md:30`: "... The Linux native crash remains under investigation." (verified)
- `ROADMAP.md:107`: "Windows x64 has a Velopack implementation (`client/osu.Desktop/Updater/RitsuWindowsUpdateManager.cs`) ..." (verified)
- `ROADMAP.md:112`: "Define update support for Linux and macOS, which still use manual downloads. Torii's separate macOS install path is a reference." (verified)
- `ROADMAP.md:118`: "Test upgrades, channel changes, interruptions, rollback and recovery, and offline startup on every supported platform before enabling automatic updates." (verified)
- `CHANGELOG.md:128`: "... The Linux crash reported after long sessions remains under investigation." (verified)
- `VALIDATION.md:156`: "- The Linux and macOS packages, which are cross-published previews and are not launched on those systems." (verified)
- `skills/changelog-versioning/SKILL.md`: my search for `windows|linux|macos|platform|x64|arm64` (case-insensitive) over `skills/changelog-versioning` did not match. The skill does not state platform support.

Sentence check: my search for `verified locally` (case-insensitive) over the tracked tree (`git grep -i -- .`) did not match. No repo file states "Verified locally on", so I do not write that sentence.

## Could not check

- Shader behaviour per renderer (no run; framework shader translation not read).
- Linux and macOS behaviour of every item tagged unknown (no run, no build).
- Content of `tools/package-artifacts.py`.
- Base `UpdateManager` behaviour on macOS and Linux (`client/osu.Game/Updater/UpdateManager.cs` only grepped, not read).
- Mapperatorinator: origin, and the guards around `nvidia-smi` at lines 1303 and 1358.
- `HardwareFingerprint.cs:473` and `OsuGameDesktop.cs:147` `Process.Start` contents.
- `git blame`: not run. Origin only from `git log --diff-filter=A` on three files.
- Untracked files: `git grep` covers tracked files only. My first search (`grep -rnE` over the working tree) covered untracked files for the platform-API pattern. A second broader search over the whole working tree (for `ritsu-pp-worker|ServerGC|gcServer|sh_Ritsu`) timed out and was moved to background task `btjkramiw`, output file `C:\Users\natha\AppData\Local\Temp\claude\4d668a7f746eb2e1\187e00e4-1448-4a88-9a24-7ca963d94393\tasks\btjkramiw.output`. I did not read it. The `git grep` version was used instead.
- Upstream osu!lazer and Torii macOS and Linux behaviour: not inspected.

Deviated from the brief: none on scope. The brief's "Ritsu-specific" test was applied only by path and by `git log --diff-filter=A` for three files, so most "origin unknown" tags stay open. I did not write any sentence about macOS or Linux behaviour beyond what the files say.

Risks:
- If `RitsuOffline.Enabled` is changed from `true` (`client/osu.Game/Offline/RitsuOffline.cs:8`), `OsuGameDesktop.cs:124-126` becomes reachable. That would turn on `ShikkesoraSIM/torii-osu` update feeds and the macOS `curl ... | bash` path to `lazer.shikkesora.com`, which AGENTS.md does not allow ("signed updates from the official Ritsu GitHub Releases feed").
- The Linux "native crash" is documented as open (`CHANGELOG.md:128`, `ROADMAP.md:30`), so Linux is not claimed stable anywhere in the repo.
- The disabled upstream CI matrix (win-arm64, linux-arm64, osx) is not active, so no arm64 or macOS artifact is built by Ritsu's own scripts (section 3).
