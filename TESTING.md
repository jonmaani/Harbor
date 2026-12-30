# Verification report

## Executed

The offline build produced Harbor.exe and the managed assemblies. The integration harness completed with **85 passed, 0 failed**, including a repeat after the latest layout changes. The executable and tests used Windows x64, Microsoft.WindowsDesktop.App 10.0.11, yt-dlp 2026.12.12 and FFmpeg/FFprobe 8.1.2 essentials. The installed .NET 8 SDK supplied the Roslyn compiler and apphost. A normal .NET 10 SDK build could not be run on this machine.

| Checks | What they establish |
|---|---|
| 1–16 | Argument boundaries, video selection, embedding switches, range end, connection settings, sorting, credentials, VBR, archive IDs, malformed inputs, traversal, proxy credentials, CRF and atomic settings replacement. |
| 17–27 | Structured percentage, unknown and estimated lengths, rate formatting, encoder ETA, ordered queue, running and queued cancellation, sanitized failure, retry and simulated staged update/failure. |
| 28–42 | Discovery and actual encoding from synthetic video and sine wave audio. Video, MP3, M4A, WAV, custom copy, GIF, silent video, audio extraction, MKV merge and audio mix. FFprobe checks on selected outputs. Existing file protection and real FFmpeg cancellation. |
| 43–49 | Real yt-dlp against a local loopback HTTP fixture. Inspect formats, verify, download, check intermediate speed and byte progress with throttling, compare every byte, postprocess audio and probe the MP3. |
| 50 | Real yt-dlp simulation on synthetic restricted metadata and a generated empty Netscape file. No account or external video request. |
| 51–63 | Decimal unit boundaries, missing and estimated sizes, combined tracks, sorting, codec labels, explicit IDs, simulated YouTube access, user consent validation, host restrictions and cookies file arguments. |
| 64–79 | Network vs site and account diagnoses, three automatic retries, cancellation during backoff, in-place retry, update and retry, current-version and failed update handling, safe unknown errors and changing sessions on the same job. Synthetic runner only. |
| 80–85 | Availability check arguments, rejecting unrelated hosts and malformed results, public vs unknown responses, persisted Glass, brightness and transparency, plus the default for older profiles. |

## Portable verification

Packaging/Check.ps1 extracts the archive into a directory with spaces. It checks for unexpected executables and private files, clears ordinary tool paths for the child process, points .NET root variables at a missing directory and verifies that the real app creates its WPF shell with the local runtime in offline mode. It adds the test harness only to that extracted copy. The portable suite includes two extra assertions covering engine discovery and the explicit Deno path. This test is on the development machine, with no fresh Windows VM or second computer.

## Interface checks

An earlier out/Harbor.exe started with --offline-review and the Windows process reported a responding Harbor window. Layout/Check.cs renders the actual WPF controls offscreen. All eight workspaces passed bounds checks at 760×540, 1120×810 and 1440×810. Both palettes were rendered at 1120×810, plus Download and Activity at the compact and wide sizes. The check also exercised the circular theme change, verified cleanup of its overlay, and checked transfer panel visibility across navigation, speed and percentage labels and clearing after a job. The Activity images use deterministic sample data. The separate integration suite checked real telemetry on a throttled loopback server.

Compared the controls with the three reference clips. Revisions addressed stale theme colors, the navigation marker, heading and control typography, the oversized row action, contrast and progress visualization. Native dialogs for file selection and confirmation remain. The first pre-redesign UI review checked keyboard focus, Tab, Ctrl+L, Ctrl+2, Ctrl+3, Ctrl+5 and Ctrl+comma. The current layout suite checks the shared watermark inset, tooltip layout, drag preview, release and cancellation, and offscreen light and dark Glass renders. The selector enlarges the pressed tab without rotation, including when the tab is initially inactive. The harness renders seven frames in the logo turn, samples edge-on pixels, raises a mouse-enter event and checks the return to idle. Physical pointer capture was not simulated. This revision checked the real WPF video and audio controls, selection total, clearing details, accurate button radius, in-place retry, individual dismissal and bulk log clearing. A hidden presentation source exercised the moving mode highlight, routed Escape on the picker, Escape for the sign-in panel and the F1 handler. Keyboard-only end-to-end use, timing on another GPU, high DPI, snap behavior, screen readers and actual Google sign-in remain unverified.

Run `dotnet ./Release/LayoutCheck.dll --compositor` after the layout build to verify the actual desktop composition. This opt-in check briefly shows two windows on the primary screen, changes a patch behind Harbor from white to black and samples one point in the empty margin. The red channel changed by 122 out of 255 at 48% in both Glass brightness modes, by 51 at 20% and by 179 at 70%. Ordinary Light and Dark both changed by zero. The offscreen renders measured alpha 133 in the margin and 204 on a card at the default. No desktop capture is saved. High Contrast, remote desktops and secondary displays were not verified.

Processes run on background tasks with concurrent stdout and stderr readers. UI progress refreshes on a 200 ms timer. The source scan found no synchronous Task.Wait, Task.Result, Thread.Sleep or ProcessStartInfo.Arguments assignment. No frame-time profile, large-batch stress test, UI cancellation walkthrough or accessibility-tool audit was performed.

## Remaining verification

Only the three user-authorized Instagram UI references were downloaded, using yt-dlp directly with video-only streams. No public site was tested through the GUI. No authentication, cookies, browser profiles, proxy, public playlist, site-specific extractors, archives, live subtitles or network updates were used. No software was installed or updated, and no system settings or protocols were changed. GitHub source and license inspection was read-only. FFmpeg and yt-dlp were run from existing paths with test outputs inside this project. No reference application behavior was inferred to be tested merely from its visible controls.

See [PARITY.md](PARITY.md) for differences, missing features and legacy compatibility limits.
