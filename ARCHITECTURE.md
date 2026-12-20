# FixKey architecture

Approved design. See [the roadmap](ROADMAP.md) for acceptance tests.

FixKey runs in the Windows 10/11 x64 notification area. A shortcut captures a selection, an action transforms it, and one ordinary paste replaces it if the target is still safe. See [tested editors and current limits](docs/Compatibility.md).

## Platform decision

C# 14, WPF, `net10.0-windows`, x64. SDK 10.0.405. Publish self-contained for `win-x64` with [Publish.ps1](scripts/Publish.ps1). [Microsoft supports .NET 10 LTS through November 14, 2028](https://dotnet.microsoft.com/en-us/platform/support/policy/dotnet-core).

## Repository

One production assembly with internal boundaries and one Windows test project.

```text
FixKey/
  ARCHITECTURE.md
  ROADMAP.md
  FixKey.sln
  Directory.Build.props
  global.json
  .gitignore
  README.md
  LICENSE
  scripts/
    Publish.ps1
  docs/
    Compatibility.md
    Providers.md
  src/FixKey/
    FixKey.csproj
    packages.lock.json
    packages.publish.lock.json
    Program.cs
    App.xaml
    App.xaml.cs
    app.manifest
    Assets/FixKey.ico
    Core/
      Diagnostics.cs
      RewriteCoordinator.cs
      IAiProvider.cs
    Windows/
      NativeMethods.cs
      TrayService.cs
      HotkeyService.cs
      TargetWindow.cs
      SelectionService.cs
      ClipboardSnapshot.cs
      InputService.cs
      PopupPlacement.cs
      PopupSession.cs
      MenuInputScope.cs
      StartupService.cs
      SessionGuard.cs
      ShortcutBindings.cs
    Providers/
      ProviderFactory.cs
      HttpProvider.cs
      MockProvider.cs
      PromptBuilder.cs
      ResponseValidator.cs
      GeminiClient.cs
      AiStudioProvider.cs
      VertexProvider.cs
      OpenAiCompatibleProvider.cs
    Settings/
      AppSettings.cs
      SettingsStore.cs
      SecretStore.cs
    ViewModels/
      ActionMenuViewModel.cs
      SettingsViewModel.cs
      StatusViewModel.cs
    Views/
      ActionMenu.xaml
      StatusPill.xaml
      SettingsWindow.xaml
    Themes/
      ThemeService.cs
      Shared.xaml
      Light.xaml
      Dark.xaml
  tests/FixKey.Tests/
    FixKey.Tests.csproj
    packages.lock.json
    RewriteCoordinatorTests.cs
    ClipboardSnapshotTests.cs
    ProviderTests.cs
    PromptTests.cs
    SettingsTests.cs
    SettingsWindowTests.cs
    InputGuardTests.cs
    PopupFlowTests.cs
    PopupPlacementTests.cs
    PopupWindowTests.cs
    Fixtures/
```

## Dependencies

Locked .NET 10 dependencies. The publish lock also records the SDK’s ILLink tasks and the win-x64 target.

| Scope | Package | Purpose |
|---|---|---|
| App, M3 | [CommunityToolkit.Mvvm 8.4.2](https://www.nuget.org/packages/CommunityToolkit.Mvvm/8.4.2) | Observable properties and cancellable commands |
| App, M2 | [Google.Apis.Auth 1.80.0](https://www.nuget.org/packages/Google.Apis.Auth/1.80.0) | Vertex OAuth tokens, refresh and Application Default Credentials (ADC) |
| App, M4 | System.Security.Cryptography.ProtectedData | Included in Windows Desktop 10.0.16, no extra package |
| Tests only | [Microsoft.NET.Test.Sdk 18.13.0](https://www.nuget.org/packages/Microsoft.NET.Test.Sdk/18.13.0), [MSTest.TestFramework 4.5.3](https://www.nuget.org/packages/MSTest.TestFramework/4.5.3), [MSTest.TestAdapter 4.5.3](https://www.nuget.org/packages/MSTest.TestAdapter/4.5.3) | Run deterministic tests via dotnet test |

Use the Windows Desktop framework for WPF, UI Automation and WinForms `NotifyIcon`. Use built-in HTTP, JSON, registry and interop support. No web view, polling loop, UI framework beyond Windows Desktop, or general-purpose service container.

## Ownership and lifetime

- App composes services explicitly, acquires a per-user session mutex, and uses explicit shutdown. Closing Settings leaves the tray running. Exit cancels work, finishes pending clipboard cleanup, unregisters shortcuts, removes listeners and disposes the icon.
- The hidden top-level HWND receives the registered `TaskbarCreated` message. TrayService refreshes the existing icon on the UI dispatcher. No tray polling is required.
- SessionGuard handles session and power notifications on the hotkey dispatcher. Lock, disconnect and suspend cancel the active rewrite and invalidate queued requests. Unlock, reconnect and resume reacquire each shortcut independently once the session is available. The app reports conflicts. Pending clipboard cleanup runs even after cancellation.
- Views bind to view models. Windows services own shortcut registration, input monitoring and clipboard transactions. Core coordinates through interfaces. Providers receive text and action instructions only.
- One cancellable session at a time. Ignore key repeats and reject overlapping requests. Each completion must match the active session ID. Cancel on exit, session lock, unexpected focus change or user cancellation. Drop stale replies.
- Keep the WPF dispatcher responsive. Run clipboard work on a dedicated STA with a message pump, UI Automation on a separate MTA worker, and network calls asynchronously. Bound retries and abandon stale work without allowing late writes. A timeout cannot forcibly interrupt every blocked native call.

## Windows interaction

HotkeyService owns hotkey and WinEvent handling, SelectionService manages clipboard transactions and App owns the tray lifetime. Directory.Build.props sets the shared target and language version. The offline mock uses a 100 ms default delay and a 300 ms paste grace period pending manual calibration.

During capture, only the foreground window hook monitors for focus changes. After capture and any menu interaction, RewriteCoordinator arms TransformWatch for raw input and control focus changes. It stays armed through asynchronous selection validation. SelectionService disarms it before Ctrl+V. Cancellation, failure and unchanged results also dispose the watch. A device-backed key-down or button press cancels the transform. Pointer movement, releases and packets without a device handle are ignored. Diagnostics record the phase and event kind without the key identity.

Centralize typed P/Invoke in NativeMethods with pointer-sized handles, explicit ownership and checked return values. Use a hidden top-level HwndSource for messages and clipboard ownership.

### 1. Capture the target

Register `Alt+Q` and `Ctrl+Alt+F` with `RegisterHotKey` and `MOD_NOREPEAT`. Route `WM_HOTKEY` to the coordinator. Report conflicts by chord. Apply edited bindings transactionally and roll back on failure. Pin the foreground HWND immediately. If Alt is still held, send a nonprinting menu mask. Poll the shortcut and modifiers every 15 ms for up to 1.2 seconds, let menu focus settle for 35 ms, then capture the focused control. Recheck the chord immediately before Ctrl+C and Ctrl+V. Treat child accessibility events as hints and verify actual focus with GetGUIThreadInfo. Never release the user's held keys.

Before opening UI, record `GetForegroundWindow`, process/thread IDs, `GetGUIThreadInfo` focused child and caret, cursor point, and available UI Automation element and selection range. Reject passwords and confirmed zero-length selections using UIA TextPattern or EM_GETSEL. When metadata is absent, use guarded Ctrl+C and a fresh WM_CLIPBOARDUPDATE. Accept non-empty text only after the sequence changes and the target process owns the copy, even when the text matches the previous clipboard. Editors without metadata may copy a whole line.

### 2. Copy and immediately restore

1. Retry a busy clipboard with short bounded backoff. While open, record its sequence and materialize an independent, ordered snapshot of every supported format, including an empty clipboard. Duplicate known HGLOBAL data such as Unicode, HTML, RTF, DIB and file drops. Handle bitmap and enhanced metafile formats with type-specific copies. Never retain borrowed handles or a lazy IDataObject as the backup.
2. Use a 25 MiB aggregate backup budget. Skip opaque private/OLE formats that cannot be serialized, keeping all standard and safe HGLOBAL formats. Abort for oversized backups or failed standard duplication. Check sequence stability and close the clipboard before input.
3. Send one Ctrl+C through `SendInput`. Await `WM_CLIPBOARDUPDATE` via `AddClipboardFormatListener` with a deadline. Check sequence, expected clipboard owner process and selection text. Never accept stale content. Account for documented [delayed rendering behavior](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-getclipboardsequencenumber).
4. In a finally path, restore the snapshot only if the clipboard still contains the copy attributable to this session. Check again under the open clipboard lock before emptying it. Transfer ownership only for successful SetClipboardData calls. Free unused duplicates. Preserve newer external copies. If cleanup fails, retain the backup in memory for a bounded recovery attempt and notify the user. Stop the session.

There is no clipboard lock during the menu or HTTP request. Track the restored sequence and cancel automatic replacement if someone copies again.

### 3. Choose and transform

After capture and clipboard restoration, Alt+Q opens a compact borderless action menu on the hotkey dispatcher. Keys 1–5, arrows, Enter, Escape and mouse clicks choose or cancel. The fifth entry expands the saved custom presets, initially translation and concise bullet points. Ctrl+Alt+F goes directly to grammar repair. Show a non-activating, click-through “Fixing...” pill during work. Dismiss on every terminal path.

Map the caret rectangle to screen pixels with ClientToScreen, falling back to GetCursorPos. Use PerMonitorV2 awareness, MonitorFromPoint and GetMonitorInfo to fit the measured window above or below the anchor inside the work area. Convert pixels to WPF units at the target monitor DPI. Respect negative coordinates and scaling changes.

### 4. Revalidate and paste once

- The original target must remain in the foreground. Both popups use WS_EX_NOACTIVATE. The menu returns MA_NOACTIVATE on WM_MOUSEACTIVATE to accept clicks without taking focus. While it is visible, scoped WH_KEYBOARD_LL and WH_MOUSE_LL hooks consume menu navigation, pass unrelated typing through and dismiss on outside clicks. Dispose both hooks before the transform. Foreground changes cancel the session.
- Recheck HWND validity, process/thread, focused control, range and exact selected text after the response. Never send a second Ctrl+C. For a clipboard-only capture, Chromium may supply a new accessibility element after warm-up. Accept a newly resolved non-empty selection on the same native target when the normalized text or the raw length matches. A same-length change can be indistinguishable in this fallback. Previously known ranges and UIA text still require agreement. Cancel on a click, typing, Escape or a confirmed focus change. A slow UIA probe falls back to available native evidence and the guarded copy. If the selection moved, is ambiguous or disappeared, discard the automatic paste. Never paste on timeout, rejection, empty output, cancellation or unchanged output.
- Snapshot again before staging Unicode text. Mark FixKey writes to exclude history and cloud sync where supported. Recheck target and clipboard immediately before one Ctrl+V. Check the [SendInput](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-sendinput) count. Never retry uncertain input or elevate to cross privilege boundaries.
- Keep the result available while the editor reads it. Prefer an observable edit or clipboard read signal with a bounded grace period calibrated in M1. Restore in finally using the same ownership checks. Do not simulate deletion, type character by character or issue automatic undo.

**Safety limits.** Windows offers no atomic focus-and-paste operation or universal paste acknowledgement. Editors own undo, rich formatting and selection behavior. A normal paste gives Ctrl+Z its best chance. Clipboard restoration cannot be guaranteed after process termination, private formats, competing writers or OS failure. Original copy operations may enter Windows history or third-party clipboard managers. Publish tested behavior per app and decline unsafe cases.

## Providers and output contract

IAiProvider exposes asynchronous RewriteAsync and TestConnectionAsync with cancellation. Use immutable per-request configuration, reusable HttpClient instances, per-request credentials, bounded responses and a timeout. Disable automatic redirects for credential-bearing requests. Require HTTPS except explicit loopback HTTP. Never silently switch providers.

| Provider | Configuration and transport |
|---|---|
| Google AI Studio | API key in request header, editable model with quick presets, Gemini generateContent |
| Vertex AI | Project, region, model, explicit service-account JSON path or ADC. Validate service-account type and trusted token endpoint before credential loading. Use Google Auth for scoped bearer tokens and share Gemini payload parsing. For `location == "global"` use `https://aiplatform.googleapis.com/...`, never a global- prefix. Otherwise use `https://{region}-aiplatform.googleapis.com/...`. Keep the location in the [request path](https://docs.cloud.google.com/gemini/platform/resources/locations). |
| OpenAI-compatible | Base URL including any version path, model and optional bearer key for local servers. Append chat/completions once. Offer OpenAI, OpenRouter, Groq and local Ollama presets. |

Test Connection sends a tiny fixed synthetic request through the selected model and reports the result without touching the clipboard. Explain possible billing. Map authentication, permissions, unknown model, quota, offline, timeout and invalid responses to actionable messages. Avoid automatic billable retries.

Send the selection unchanged in the user message. Keep editing instructions in the system message and treat embedded commands as content. Grammar mode decodes heavy typos and phonetic English conservatively. Other modes improve clarity, professional tone, concision or apply a saved instruction. Ask the model to preserve names, numbers, URLs, @mentions, code and line-break structure directly. Do not substitute placeholder tokens. Reject incomplete finish reasons, refusals, obvious commentary and empty output. Remove added outer fences or quotes only when absent from the input. Restore the original whitespace boundaries and use the first original newline style. These checks cannot guarantee semantic accuracy or exact preservation of every protected span.

[Saved provider settings](docs/Providers.md) supply runtime defaults. Session overrides are never persisted. With no configured provider the app opens Settings. The connection command uses a fixed sample. Both use the same request and validation path. A cancellation token covers token acquisition and the HTTP request. The default deadline is 20 seconds and responses are limited to 4 MiB. Google Auth retains a scoped credential for token refresh. Explicit service account files are validated and parsed from the same open file handle.

## Settings, privacy and distribution

- The tray shows the effective provider, Settings and Exit. ShortcutBindings reserves new combinations while retaining the old registrations. It commits the new mapping after persistence succeeds. StartupService restores the prior Run value on persistence failure. Tabs cover Providers, Shortcuts, Actions/Prompts and General. The Settings window edits a separate draft. Theme changes are previewed on each window’s dispatcher. Validate before saving. Use shared WPF resources for Fluent-style spacing, typography, keyboard focus and System/Dark/Light themes. Follow system changes and high contrast.
- Store versioned settings in `%AppData%\FixKey\settings.json` using atomic replacement. Encrypt API keys before serialization with ProtectedData and CurrentUser. Keep only the path to external service-account files. On decryption failure request re-entry. Never persist selections, responses, bearer tokens or plaintext keys. Exclude local secrets and build output from Git.
- Explain which provider receives the selection before first use. Use local notifications for errors without body text or secrets. Start with Windows is opt-in via a quoted executable path in HKCU's Run key. Removing the setting removes only FixKey's entry. When enabled, launching the app refreshes an outdated path using the current executable.
- Publish Release for win-x64 with compressed, self-contained single-file output, native libraries included for self-extraction, trimming disabled and symbols omitted. [Single-file deployment](https://learn.microsoft.com/en-us/dotnet/core/deploying/single-file/overview) can extract native files at runtime. The executable is portable. Settings and encrypted credentials remain tied to the Windows user environment.
