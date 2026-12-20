# FixKey roadmap

Follow the [architecture](ARCHITECTURE.md). Record automated and manual outcomes separately.

## Environment check

Verified Windows 11 Pro x64 build 26300, SDK 10.0.405, MSBuild 18.9.25 and Microsoft.WindowsDesktop.App 10.0.16.

Target .NET 10 LTS (`net10.0-windows`) and C# 14. No additional workloads required.

See the architecture for NuGet pins and framework-provided DPAPI.

## Milestone 1 — Prove safe in-place replacement offline

M1.1 passed first-press and three-second delay checks in Windows 11 Notepad and Chrome. See the [manual compatibility log](docs/Compatibility.md) for remaining coverage. Run `dotnet run --project src/FixKey -- --debug --delay-ms=3000` with the additional `--mock` flag to repeat the delayed check. Exit through the tray before changing flags.

**Build** the solution, test harness, single-instance tray shell, Exit command, Alt+Q registration, selection capture, focus checks, clipboard backup and guarded paste. Use a deterministic local mock that changes a known typo and can simulate delay or failure. Alt+Q runs the mock directly until M3. Reject confirmed empty selections and passwords. Fall back to a fresh non-empty copy with a new clipboard sequence number when UIA or EM_GETSEL metadata is unavailable. Never copy a second time before paste. No network or credentials.

**Test**

- Run automated coordinator tests with fake input, clipboard and target services. Inject copy timeout, busy clipboard, unsupported format, cancellation, stale completion and partial input. Assert no paste on failure and no second paste.
- In Notepad, a browser textarea, VS Code and Word where available, select “teh quick fox”, trigger the mock, verify “the quick fox”, then press Ctrl+Z once. Repeat with multiline text, emoji and non-English characters.
- Seed the clipboard with empty content, text, HTML/RTF, an image and copied files. Compare restored formats and usable content after success and failure. Skip opaque formats while preserving standard data within 25 MiB. Stop before copy on oversized standard backups.
- During a delayed transform, switch windows, change selection in the same document, close the target, copy something else and press the shortcut repeatedly. Also try no selection in a line-copy editor, a password field, an elevated window and an occupied shortcut.

**Exit gate** — Record app versions, selection detection, restore, undo and limitations in docs/Compatibility.md. Demonstrate 20 consecutive successful cycles in Notepad and a browser textarea with no wrong-target paste or lost clipboard content. Treat any unsafe write as a blocker. Document safely skipped controls.

## Milestone 2 — Add AI providers and strict prompts

Implemented with [optional environment configuration](docs/Providers.md). Fixture tests cover all three adapters. The local HTTP probe verified keyless requests and redirect rejection. The tester verified live Vertex AI on global with gemini-3.5-flash-lite, including undo and clipboard restoration.

**Build** IAiProvider, shared Gemini transport, AI Studio, Vertex with Google Auth and ADC, and OpenAI-compatible chat completions. Add the five action instructions, response validation, connection probe, cancellation and error mapping. Keep the mock available for tests.

**Test**

- Use a fake HTTP handler and synthetic fixtures to check URL construction, authentication boundaries, request roles, global vs regional Vertex host routing, token refresh handling and response parsing. Exercise 401, 403, 404, 429, 5xx, offline, timeout, refusal, malformed JSON and truncated output.
- Check heavy typos, phonetic English, embedded instructions, code, URLs, line endings and unwanted wrappers. Verify the prompt transmits the original text unchanged. Review meaning, preserved spans and tone manually on a small fixed sample.
- Run opt-in probes with synthetic text for each configured provider, including keyless loopback. Record live coverage separately from fixture coverage. Keep credentials outside the repository.

**Exit gate** — All three adapters pass fixture tests. Every failed or cancelled rewrite leaves the selection untouched. No credentials or selected text appear in diagnostics.

## Milestone 3 — Add the floating menu and Instant Fix

M3.1 passed live checks in Google Translate, Gemini web input and Notepad. See [the compatibility log](docs/Compatibility.md).

**Build** the cursor or caret anchored menu, five numbered actions, custom preset picker, non-activating “Fixing...” pill and Ctrl+Alt+F grammar shortcut. M4 replaces the initial two presets with the saved list. Keep both paths on the same coordinator.

**Test** — Exercise keys 1–5, arrows, Enter, Escape, mouse, outside click and shortcut repeats. Confirm Instant Fix never opens the menu. Try monitor corners, negative coordinates, different taskbar edges and mixed 100%, 150% and 200% scaling. Switch apps during a slow response and verify cancellation.

**Exit gate** — Both paths pass M1's replacement and undo checks. No off-screen menu, focus theft, lingering pill or paste after dismissal.

## Milestone 4 — Make setup accessible and secure

M4 passed [manual verification](docs/Compatibility.md). See [the setup guide](docs/Providers.md) for first launch and developer overrides.

**Build** tray Settings with Providers, Shortcuts, Actions/Prompts and General tabs. Include editable models and presets, Vertex file picker and ADC, endpoint validation, Test Connection, shortcut conflict recovery, custom prompt editing, opt-in startup and System/Dark/Light themes. Add DPAPI persistence and actionable error notifications.

**Test** — Configure each provider from a clean profile. Check failed and successful probes using unsaved values, restart persistence, corrupt settings, unavailable credential files and decryption failure. Search settings, backups and diagnostics for a synthetic plaintext key. Verify conflicting shortcuts retain previous bindings. Toggle startup and check the quoted path and removal. Exercise keyboard navigation, high contrast and live theme changes.

**Exit gate** — A first-time user can configure a provider, test it, save a preset and perform both rewrite flows without editing files. No saved plaintext keys. Failed settings changes preserve the last working configuration.

## Milestone 5 — Harden and package the public release

The portable build passed M5 manual verification. The compressed v1.0.0 EXE passed launch, single-instance, shutdown and offline probe checks. See the [verification log](docs/Compatibility.md) for measured results and remaining platform coverage.

**Build** scripts/Publish.ps1 around locked restore, Release tests and self-contained single-file `dotnet publish` for win-x64. Add a beginner README, MIT LICENSE, compatibility table, privacy notes, troubleshooting, build instructions and startup removal steps.

**Test**

- Repeat M1–M4 on clean Windows 10 and 11 x64 environments. Extend coverage to Edge/Chrome, WhatsApp, Discord, VS Code, Notepad and Office. Record versions and limitations for each.
- Exercise clipboard managers, slow paste, Explorer restart, sleep/resume, session lock, network loss, provider throttling and shutdown during a request. Run 100 mock cycles and record idle CPU, working set, handle growth, startup time, local replacement latency and executable size.
- Launch the published EXE on a machine without .NET installed, including from a path with spaces. Verify tray launch, settings, both shortcuts, undo and clean exit. Inspect release contents for secrets and audit dependencies.

**Exit gate** — One downloadable FixKey.exe works without a separate runtime installation. Publish measured compatibility and known limits. Resolve any unsafe replacement or clipboard recovery defects before release.
