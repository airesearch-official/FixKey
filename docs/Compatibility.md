# FixKey compatibility log

## M4 live verification passed

The tester verified Vertex AI JSON project detection and Test Connection, shortcut editing, theme switching and a live “Translate To Hindi” custom preset. Enabling and disabling Start with Windows immediately added and removed FixKey in Task Manager's Startup Apps. A full sign-in cycle and shortcut conflicts still need manual checks.

The first-launch smoke test opened Settings without credentials. Closing the window left the tray process running and wrote no settings. Automated tests use temporary folders, synthetic keys and simulated registry and shortcut failures. For M4.1, check repeated Save, the temporary confirmation, Close after a theme preview, the native title bar, themed checkboxes and Quit FixKey.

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

Launch with `dotnet run --project src/FixKey -- --debug --delay-ms=3000`. Switch apps before each attempt. Use a single Alt+Q. Verify motion alone allows paste, then test Escape, typing, clicking another field and switching windows separately. Each should cancel. Exit through the tray, add `--fail` and check for a simulated failure after the transform. The trace contains timings, status labels, window/process identifiers, sequence numbers and lengths only. A successful paste log indicates input dispatch. Check the actual result in the editor.

| Editor | First Alt+Q | Three-second delay | Original clipboard | Single Ctrl+Z | No selection |
|---|---|---|---|---|---|
| Windows 11 Notepad | Passed | Passed | Pending | Pending | Pending |
| Chrome / Google Translate | Passed | Passed | Pending | Pending | Pending |
| VS Code | Pending | Untested | Pending | Pending | Pending |
| Word | Pending | Untested | Pending | Pending | Pending |

Use disposable text and clipboard contents. Copy a marker, select “teh documents recieve grammer fixes” and release Alt+Q. Move the pointer without clicking during the delay. Expect “the documents receive grammar fixes”. Undo once and paste the marker in a separate field. Repeat with multiline text and emoji. Test a focus switch during a simulated delay, failure, an empty selection and a new copy during the delay.

Check HTML, RTF, bitmap, DIB and file-drop restoration separately. Private formats, owner-display data, legacy metafile pictures and palettes are skipped. The aggregate backup limit is 25 MiB. Fallback cannot distinguish an editor's automatic whole-line copy from a selection if selection metadata is unavailable. Some apps use a separate clipboard owner process and may be skipped. The editor controls undo and how quickly it reads a paste.
