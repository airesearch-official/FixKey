# FixKey compatibility log

## M5 portable verification passed

The tester verified the portable EXE on Windows 11 before compression. Save, Close and Quit FixKey worked as expected, and the dark title bar and themed checkboxes displayed correctly. Both Alt+Q and Ctrl+Alt+F passed in Notepad and Chrome. The custom Hindi preset, recovery after locking and unlocking Windows, clipboard restoration and Ctrl+Z also passed.

### v1.0.0 compressed release

Locked Release build on Windows x64 with .NET SDK 10.0.405. All 133 tests passed with no skips, build warnings or errors. Compression reduced the single EXE to 76,141,815 bytes (72.61 MiB), a 56.4% reduction.

Two launches without arguments reached the hidden engine window in 3.685 s and 0.536 s respectively. Both exited cleanly. A duplicate launch exited while the first instance stayed active. The offline mock connection probe also passed. These smoke tests used the compressed file. The full manual checks above used the original portable build.

### Original portable build measurements

Windows 11 x64, .NET SDK 10.0.405. The locked Release build produced a single 174,811,337-byte EXE (166.71 MiB). Debug and Release each passed 133 tests with no skips. The dependency audit reported no known vulnerabilities for the app or test project at verification time.

| Check | Observed result |
| --- | --- |
| Configured tray launch | Hidden engine window observed after 5.66 s on the first debug-logging launch and 0.40 s on a warm launch without arguments. These are single observations, including process creation. |
| Idle, no arguments, Settings closed | Working set 109.98 MiB, private bytes 61.23 MiB. Over 15 seconds the process used 0 ms of measurable CPU and kept 849 handles. No app polling timer runs in the idle tray. |
| Portable runtime | Native WPF modules loaded from the extraction cache. No shared .NET runtime modules observed. Offline mock connection probe succeeded from a folder with spaces. |
| Lifecycle | Duplicate launch exited. The original process handled a synthetic TaskbarCreated message, reported successful shortcut registration after simulated unlock and resume, and exited cleanly on WM_CLOSE. |
| Automated checks | 100 mock coordinator cycles with a simulated editor, cancellation of a late reply across lock and sleep, recovery after shortcut conflicts and opt-in startup path repair using a simulated registry. |

The simulated lifecycle messages went only to the test process. Lock and unlock were also verified manually. Actual Explorer restart, physical sleep, a moved startup-enabled EXE, Windows 10 and a computer without .NET installed still need live verification. No live AI requests were made during these smoke tests.

### Portable retest

1. Quit any running copy. Double-click `dist\FixKey.exe`. Open Settings from the tray and repeat the M4.1 checks below.
2. Verify both shortcuts and undo in a disposable document. Lock during a pending edit. After unlock, check that the stale result is discarded and both shortcuts still work. Repeat after sleep.
3. Check for one tray icon after Explorer restarts. With startup enabled, quit before moving the EXE. Launch from its new location and verify only the FixKey startup command changes. Restore your preferred startup setting before quitting.

## M4 live verification passed

The tester verified Vertex AI JSON project detection and Test Connection, shortcut editing, theme switching and a live “Translate To Hindi” custom preset. Enabling and disabling Start with Windows immediately added and removed FixKey in Task Manager's Startup Apps. A full sign-in cycle and shortcut conflicts still need manual checks.

The first-launch smoke test opened Settings without credentials. Closing the window left the tray process running and wrote no settings. Automated tests use temporary folders, synthetic keys and simulated registry and shortcut failures. The tester verified the M4.1 settings changes during the M5 portable checks above.

## M3.1 live verification passed

The tester reported 100% success across Google Translate, Gemini web input and Windows 11 Notepad. The non-activating menu preserved selection in all three. Keyboard and mouse action selection, Instant Fix, Escape and outside-click dismissal all passed.

### Regression checklist

Repeat in Notepad and Chrome with disposable text and a clipboard marker.

- Press Alt+Q, choose 1 and verify one replacement, Ctrl+Z and the clipboard marker.
- Use the arrows and Enter for actions 2–4. Try mouse hover and click. Expand 5 and try both starter presets.
- Dismiss with Escape and a click outside. Expect no provider call or paste.
- Press Ctrl+Alt+F and verify grammar repair skips the menu. Check that the animated pill leaves focus in the editor.
- During a slow response, move the pointer without clicking. Try Escape, switching apps and changing fields in separate runs. The pill should disappear on cancellation or failure.
- Check both popups at the taskbar, screen corners and on monitors with different scale settings. Record any unexpected focus changes and the last debug step.

## M2 live Vertex AI verification

The tester reported a successful first connection and live Alt+Q correction of heavy typos using `gemini-3.5-flash-lite` in `global`. Ctrl+Z and clipboard restoration both worked. This test preceded automatic project detection and the M3 menu.

Windows 11 Pro x64 build 26300, .NET Desktop Runtime 10.0.16. Automated tests cover the coordinator, mock, selection checks, native layouts, independent Unicode handle duplication, size limits and clipboard ownership policy. A process smoke test confirmed startup, duplicate instance exit and orderly shutdown. These checks do not send input to other apps or modify the live clipboard.

## M1.1 retest

The tester confirmed 100% first-press success in both Windows 11 Notepad and Chrome's Google Translate input after the M1.1 watcher fix, including `--delay-ms=3000`. Trial counts, app versions and separate clipboard, undo and empty-selection results were not reported.

The first M1.1 traces showed keyboard cancellation before shortcut release. With the revised watcher, expect `[KEYS_RELEASED]` and `[COPY]` with a restored sequence before `[WATCH] armed`. Confirm `[WATCH] disarmed` precedes `[PASTE] sending`. During the delay a physical key press should report `[CANCEL] keyboard input (phase=transform, kind=keydown)` without sending a paste.

Launch with `dotnet run --project src/FixKey -- --mock --debug --delay-ms=3000`. Switch apps before each attempt. Use a single Alt+Q. Verify motion alone allows paste, then test Escape, typing, clicking another field and switching windows separately. Each should cancel. Exit through the tray, add `--fail` and check for a simulated failure after the transform. The trace contains timings, status labels, window/process identifiers, sequence numbers and lengths only. A successful paste log indicates input dispatch. Check the actual result in the editor.

This table records only the M1.1 results. Clipboard restoration and Ctrl+Z subsequently passed during M5.

| Editor | First Alt+Q | Three-second delay | Original clipboard | Single Ctrl+Z | No selection |
|---|---|---|---|---|---|
| Windows 11 Notepad | Passed | Passed | Pending | Pending | Pending |
| Chrome / Google Translate | Passed | Passed | Pending | Pending | Pending |
| VS Code | Pending | Untested | Pending | Pending | Pending |
| Word | Pending | Untested | Pending | Pending | Pending |

Use disposable text and clipboard contents. Copy a marker, select “teh documents recieve grammer fixes” and release Alt+Q. Move the pointer without clicking during the delay. Expect “the documents receive grammar fixes”. Undo once and paste the marker in a separate field. Repeat with multiline text and emoji. Test a focus switch during a simulated delay, failure, an empty selection and a new copy during the delay.

Check HTML, RTF, bitmap, DIB and file-drop restoration separately. Private formats, owner-display data, legacy metafile pictures and palettes are skipped. The aggregate backup limit is 25 MiB. Fallback cannot distinguish an editor's automatic whole-line copy from a selection if selection metadata is unavailable. Some apps use a separate clipboard owner process and may be skipped. The editor controls undo and how quickly it reads a paste.
