# Harbor

A Windows desktop downloader and local media converter. Harbor uses WPF on .NET 10, with a separate job queue and adapters for yt-dlp and FFmpeg. The source and test harness use the platform libraries only.

## Run

**Portable ZIP** (separate from the source repository) — Extract all of `Harbor-Portable-win-x64.zip` to a writable folder on Windows x64 and open **Harbor.exe**. Keep the entire **app** folder beside it. The launcher's local .NET 10 Desktop runtime, yt-dlp, FFmpeg, FFprobe, Deno and Poppins fonts are included. No system installation is required. See **Start here.txt** in the ZIP. A browser is optional for sign-in. Some sites may require other services or software. This is an unsigned personal build.

**Smaller developer build** (after running the local build script) — Open **Release/Harbor.exe** on Windows x64 with the .NET 10 Windows Desktop Runtime. Keep Harbor.dll, Harbor.Core.dll and Harbor.runtimeconfig.json beside it. Use a writable folder. To review without a startup update, run `Release\Harbor.exe --offline-review`. This switch suppresses the updater only. Explicit link actions still use the network.

* Harbor looks in its folder, ffmpeg/bin, PATH and the existing Pictures folder under `yt download\Youtube Dowloader`. FFmpeg and FFprobe can also be located beside the discovered engine. Use **Settings → Engines** to pin a full executable path. Leave a field blank to restore automatic detection. No installer, registry entry, protocol handler or administrator access is required.
* The first normal launch stages a **private** copy of an auto-detected yt-dlp in `tools` beside Harbor. Each normal launch checks that copy in the background using yt-dlp's built-in update command. A successful version check allows it to replace the managed binary. Failure leaves the prior engine available. Jobs started during the check can use the previous version. See Settings for status or disable the checkbox and save. This needs a working standalone yt-dlp build, Internet access and write access. Explicit downloader paths and legacy forks are pinned. Harbor does not update FFmpeg or the reference application.
* If detection fails, point Harbor to trusted existing executables. See [yt-dlp](https://github.com/yt-dlp/yt-dlp), [FFmpeg](https://ffmpeg.org/) and [.NET for Windows](https://dotnet.microsoft.com/download/dotnet/10.0) for prerequisites. Some sites can require additional runtimes, plug-ins or sign-in. The smaller developer build omits the external tools.
* Use FFmpeg and FFprobe from the same distribution. Without FFmpeg the default video path requests a combined stream. Audio extraction, remuxing and many embedding operations require FFmpeg. FFprobe enables duration-based progress during conversion. A separate probe path applies to Harbor's local conversion jobs. yt-dlp locates its own probe beside FFmpeg or on PATH.

## Interface and live progress

Choose **Light**, **Dark** or **Glass** under **Settings → Appearance**. The sun or moon changes brightness within Glass. Drag **Transparency** from 20% to 70%, or use the arrow keys. Harbor remembers the value and starts at 48% for new and existing profiles. The main window uses [WPF per-pixel transparency](https://learn.microsoft.com/en-us/dotnet/api/system.windows.window.allowstransparency?view=windowsdesktop-10.0). **Soften background** defaults to on and asks Windows to diffuse fine details behind Harbor. Switch it off to see through clearly. This optional accent effect depends on the Windows build, graphics session and system transparency preferences. If unavailable, Harbor retains the clear tint. The slider sets how much of the backdrop passes through the main tint. Windows controls the amount of blur. The caption and cards have a stronger tint to protect contrast. Choose Light or Dark before sharing a screen if the background is sensitive. High Contrast keeps the window opaque.

Across all themes, the sun–moon switch slides, card highlights follow the pointer, and moving selection pills bend the icons and labels passing beneath them. Text returns to normal at rest. This lens acts on Harbor's own controls. The app never captures the desktop to refract other windows.

Hover over the Harbor mark for a single turn. Hold a tab to enlarge it slightly, then drag along the navigation, media mode or appearance bar. The page stays in place until release. Escape cancels. You can also click, or use Left and Right followed by Space. Hover hints describe commands and shortcuts. The portable app loads its own Poppins fonts with a Segoe UI fallback. At compact widths, use the navigation icons or keyboard shortcuts. Windows animation preferences control the main transitions. Sign-in and per-link editing open in the current workspace. Press Escape to return. Windows file pickers and safety confirmations still use native dialogs.

A running job pins its transfer panel to the bottom of the window. It remains visible on every workspace. It shows current rate, a rolling history of up to 40 measured rates, percentage, ETA, bytes and waiting count. The short read-only gauge under the speed compares the current rate with the peak for this stream. A falling rate moves that gauge back. The wide bar shows job progress independently. It pulses while Harbor waits for a total and finishes at 100% on success. The circular X cancels the current job. Rate samples come from the latest yt-dlp report at roughly 400 ms intervals. The bar chart scales to the highest visible sample. Speed is in binary units per second. FFmpeg shows processing speed as a multiplier. Unknown totals give an indeterminate bar and estimated percentages use ≈. Separate streams and playlist entries may reset the totals. Activity shows job counts, ring indicators, output locations and retry actions.

## Everyday use

1. Paste an HTTP(S) URL and press Enter. Video defaults to the best available streams with sound and automatic container selection. Change **Save to** for the destination.
2. Choose **Audio** for extraction. The numeric K values request a bitrate and VBR 0 is the highest variable quality. **Inspect formats** fetches the first item's metadata. Choose a source and optionally a matching audio stream for silent video. An explicit stream overrides automatic quality and sound choices. Use automatic selection for playlists. The picker sorts by quality or size and shows decimal MB below 1 GB and GB from 1 GB up. The combined figure adds selected source tracks before merging or conversion. An ≈ marks a metadata or bitrate estimate. Unknown sizes stay unknown.
3. **More options → Expert controls** contains extra arguments, file import and a manual override for the standard presets. **More options** also exposes playlist ranges, item lists, dates, template history, subtitles, companion files and metadata. Use a range like `2-8`, items like `1,3,5-9`, or a date like `20260530`. The range ends at the specified index. A template such as `%(title)s [%(id)s].%(ext)s` is relative to the chosen folder. Folder separators are intentionally excluded. [Template fields](https://github.com/yt-dlp/yt-dlp#output-template) come from yt-dlp.
4. **Activity** shows jobs in queue order. Percentage, speed, ETA and file names depend on engine output. Cancel stops the active process tree or skips a waiting job. Retry uses the original options. Resubmit the source to use changed options. Downloads can leave resumable partial files. FFmpeg publishes the output only after successful completion. A saved log contains status events and selected diagnostics.
5. For removed YouTube videos, use **Tools → Find in archive** with the link or 11-character ID. A matching archive must exist. Verify link uses simulated extraction, which does contact the site. Subtitles-only accepts language codes such as `en,es` or `all`.

## Recovery and session access

* Each ordinary network job can retry a transient problem three times after the first attempt. The countdown waits 2, 4 and 8 seconds. Cancel also stops this wait. **Retries per request** configures the engine's own internal retries separately. Rate limits, sign-in, storage problems, unknown failures and custom commands need review. Custom commands may have side effects, so Harbor avoids automatic replay.
* The tool's exit code often covers many causes. Harbor classifies recognized diagnostics and shows a green explanation with a suggested next step. It keeps raw messages out of the log. If a site extractor fails, automatic mode checks the private copy of yt-dlp and reruns the job on an updated engine once. A successful recent check can be reused for five minutes. If the check fails or automatic checks are disabled, **Update & retry** lets you initiate it. Pinned tools, other forks and offline review skip managed updates. Harbor never updates the browser.
* **Retry** reuses the same job and original options. **×** removes one inactive job and its history. **Clear log** removes all inactive jobs and the event history while leaving active work and media files intact. **Save log** writes a separate file that these controls do not delete.
* For a permitted YouTube membership download, use **Sign in → Open Google sign-in**. Sign in on YouTube in the browser, then select that browser and profile in Harbor, or supply your own Netscape cookies file. Prefer a dedicated profile. Allow yt-dlp to use it, select **Check access**, then **Use session**. If the job already needs authentication, choose **Sign in & retry** to replace its session and reuse its row. Other jobs keep their existing options.
* This is browser-based sign-in. [yt-dlp’s YouTube guide](https://github.com/yt-dlp/yt-dlp/wiki/Extractors#logging-in-with-oauth) describes the OAuth limitation and account risk. yt-dlp can access cookies in the selected profile or file. The YouTube option passes them only on qualifying HTTPS YouTube requests submitted to yt-dlp. Use a trusted engine. The simulation checks whether a video ID and availability classification are readable. Public and unlisted links cannot confirm a membership. With a link entered, Use session first checks it if necessary. Leave the link empty to select a session for future jobs. It cannot guarantee membership, format access or a successful download. Google passwords should only be entered in the browser. Harbor does not provide DRM bypass.

## Batch and conversion

Paste multiple links together, import a text file, or collect copied links in Batch. Empty lines and lines starting with # are ignored. Position the caret on a line and select **Edit line**. Alternatively use the three-column syntax below. The mode and extra arguments are optional.

```text
https://example.org/one.mp4
https://example.org/two.mp4 | Audio | --audio-format mp3
https://example.org/three.mp4 | Custom | -f best
```

Only run arguments and lists from trusted sources. Custom options can change outputs, access local files or execute programs through the external engine. Quote arguments containing spaces, with matching single or double quotes. Harbor supplies normal input and output paths. It does not expand shell variables. Select **Verify links** to test extraction before queuing. Clipboard collection and auto-download are opt-in and session-only. Auto-download acts on newly copied single links even while another workspace is open.

**Convert** supports multi-select, dropping files and one path per line. Leave the output name empty for a batch. Automatic chooses settings by extension. Auto FFmpeg delegates to the encoder. A video bitrate takes precedence over CRF. Preset and profile are for H.264. WebM uses VP9 and Opus. Custom extensions in Settings make additional suffixes available but do not install encoders. **Merge** keeps video from the first file and audio from the second, or mixes both audio tracks. For stream copy, choose a compatible container such as MKV. **Tools** includes lossless audio extraction, removal of audio, and palette-optimized GIFs.

## Shortcuts and privacy

Ctrl+L focuses the link. Ctrl+1 through Ctrl+5 select workspaces. Ctrl+J shows Activity. Ctrl+comma opens Settings. Ctrl+Enter submits the current form. Use Tab, Shift+Tab, arrows and Space for controls.

Settings are stored beside Harbor in settings.json. Keep that directory private. Passwords, browser/cookie choices, custom argument strings and URLs are excluded from preferences. Credentials and original arguments remain in memory for retry until the job is cleared or the app closes. Passwords may be visible in child process command lines. A cookies file may be updated by the downloader. Only select a file you intend it to use. Downloaded metadata or sidecars can contain private information. Use only media you are authorized to access.

## Build and check

With a .NET 10 SDK on Windows, run from this folder.

```powershell
dotnet build Desktop/Harbor.csproj -c Release
dotnet run --project Desktop/Harbor.csproj -c Release -- --offline-review
dotnet run --project Tests/Harbor.Tests.csproj -c Release
dotnet run --project Tests/Harbor.Tests.csproj -c Release -- --integration
```

The local executable was built with **PowerShell 7** using the local fallback below. This machine had the .NET 10.0.11 Desktop runtime and SDK 8.0.428. The fallback invokes the existing Roslyn compiler with installed .NET 10 assemblies and binds a Windows apphost to the .NET 10 runtime configuration. It makes no restore or installation request. Use the SDK build above for normal development. Close Harbor before rebuilding its output.

```powershell
./build-local.ps1 -Destination Release -Layout
dotnet ./Release/Harbor.Tests.dll --integration
```

The optional -Layout flag runs a separate offscreen WPF test that writes previews under Layout. The previews use sample transfer values. The app does not include those fixtures.

Integration tests need automatically discoverable yt-dlp, FFmpeg and FFprobe. They generate test media and run a temporary server on 127.0.0.1. Each run leaves a uniquely named folder under fixtures in the test output. The tests fail with a nonzero exit code on an unsuccessful assertion.

The selector uses a WPF pixel shader. `Desktop/Lens.ps` is the compiled asset for `Desktop/Lens.hlsl`. Run `./Packaging/CompileLens.ps1` only after editing the shader, then rebuild. The compiler uses the Windows D3DCompiler library. The shipped app loads the embedded bytecode.

## Create a personal portable ZIP from local binaries

After the tests, run `./Packaging/Build.ps1` and `./Packaging/Check.ps1` from the source folder. The packager expects the engine folder under Pictures described above, Deno on PATH and four Poppins faces in the user fonts directory. Override these with -Bin, -Deno and -FontFolder. Check component versions and refresh Documentation notices for any different files. These scripts use the installed .NET 10 runtime and an existing SDK to assemble and verify the Windows x64 apphost locally. The verifier extracts a clean folder under Release, checks the runtime location and runs integration tests there. The ZIP does not include the test runner or its fixtures. The portable runtime must be refreshed separately for security releases.

## Source and verification

* Core/Settings.cs handles preferences and discovery. Core/Download.cs and Core/Media.cs construct argument arrays. Core/Execution.cs manages child processes, output parsing and queue state. Core/Update.cs handles private updates. Core/Recovery.cs and Core/Problems.cs handle retries and diagnostics. Core/MediaFormats.cs parses and sorts streams.
* Desktop contains the shell, shared theme, vector controls, animated transfer display and workspaces. Tests/Program.cs contains the offline checks and local integration harness.
* [Feature checklist](PARITY.md) and [test report](TESTING.md) describe coverage and limitations.

Harbor was written independently using the [murrty/youtube-dl-gui 3.2.3 source](https://github.com/murrty/youtube-dl-gui/tree/3.2.3) as a functional reference. Its [license](https://github.com/murrty/youtube-dl-gui/blob/3.2.3/LICENSE) is GNU GPL version 3. No upstream application code, translations, graphics, executable or settings are bundled. External tools retain their own licenses. The original program and data are independent of this directory.
