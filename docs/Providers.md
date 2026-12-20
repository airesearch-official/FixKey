# Configure FixKey

On first launch, Settings opens automatically. To return, double-click the FixKey tray icon or right-click it and choose **Settings**. Closing Settings leaves the tray running.

1. In **Providers**, select the service that should receive your highlighted text.
   - **Google AI Studio** needs an API key and a model ID.
   - **Google Vertex AI** accepts a trusted service account JSON file via **Browse**. Check the detected project ID, location and model. For Application Default Credentials, select ADC and enter a project ID.
   - **OpenAI-Compatible** offers server presets for OpenAI, OpenRouter, Groq and local Ollama. Enter your model ID and the server's key if required.
2. Choose **Test Connection** to send one short spelling sample using the form values. No clipboard data is used. Both this probe and edits may incur provider charges.
3. Choose **Save** to apply the configuration immediately. The tray header shows your active provider and model. Select sample text, press your menu shortcut and choose an action. Instant Fix runs grammar repair directly.

**Privacy** — FixKey sends selected text to the chosen provider when you choose an edit or use Instant Fix. Dismissing the menu sends nothing. Keys are stored using Windows DPAPI for the current user. Only the location of your service account file is kept. Leave a masked field blank to retain a saved key. To switch servers, clear or replace the previous key. Clearing an active AI Studio key pauses editing until a provider is configured.

**Customize** — Record shortcuts on the Shortcuts tab. Alt+Q and Ctrl+Alt+F are the defaults. Under Actions & Prompts, edit or reorder the presets under option 5. Custom instructions are stored as text, so keep secrets out of them. General controls the theme, the 5–60 second timeout and optional startup. Save applies changes and keeps Settings open. Close discards unsaved edits and restores the last saved theme. Quit FixKey exits the tray app.

**Recovery** — The General tab opens `%AppData%\FixKey`. Damaged settings are backed up as encrypted `corrupt-*.dpapi` files. If Windows cannot unlock a saved key, re-enter it in Settings.

## Optional developer overrides

Saved settings are the default. Explicit `--mock` forces offline testing, including `--delay-ms=3000` and `--fail`. Non-empty `FIXKEY_*` variables override saved values for the launched session. Use a fresh terminal without these variables to test saved settings. The Settings probe always tests the form itself. Debug traces omit selected text, responses and credentials.

The following examples configure a session without changing saved settings. Exit the tray before relaunching.

### Vertex AI

Use a Google Cloud project with Vertex access and a model available to the project in the chosen location. The explicit credential path points to a trusted Google service account file outside the repository.

```powershell
$env:FIXKEY_PROVIDER = 'vertex'
Remove-Item Env:FIXKEY_VERTEX_PROJECT -ErrorAction SilentlyContinue
$env:FIXKEY_VERTEX_LOCATION = 'global'
$env:FIXKEY_VERTEX_CREDENTIALS = (Resolve-Path -LiteralPath (Read-Host 'Full service account JSON path without quotes')).Path
$env:FIXKEY_MODEL = 'gemini-3.5-flash-lite'
```

FixKey reads `project_id` from the service account JSON unless `FIXKEY_VERTEX_PROJECT` overrides it. For ADC, set `FIXKEY_VERTEX_PROJECT` explicitly. To use Application Default Credentials (ADC) instead, remove `FIXKEY_VERTEX_CREDENTIALS` from the session. Google Auth then uses the configured ADC source. The global endpoint has no region prefix. Set a region such as `us-central1` for a regional deployment.

### Google AI Studio

PowerShell 7 can mask input without adding the key to command history.

```powershell
$env:FIXKEY_PROVIDER = 'aistudio'
$env:FIXKEY_MODEL = 'gemini-3.5-flash-lite'
$env:FIXKEY_API_KEY = Read-Host 'AI Studio key' -MaskInput
```

The fast default is `gemini-3.5-flash-lite`. The high-accuracy preset is `gemini-4-hydrogen`. Any available model ID without the `models/` prefix can be used. Check availability with your provider. Thinking settings are omitted by default. Set `FIXKEY_THINKING_BUDGET` to `0` only if your model supports it.

### OpenAI-compatible servers

Set `FIXKEY_PROVIDER` to `openai`, `FIXKEY_MODEL` to the server's model ID and `FIXKEY_BASE_URL` to the provider's base. Enter a matching key via masked input into `FIXKEY_API_KEY`. Clear any previous key before switching servers. For a keyless server, leave the key unset.

| Service | Base URL |
|---|---|
| OpenAI (default) | `https://api.openai.com/v1` |
| OpenRouter | `https://openrouter.ai/api/v1` |
| Groq | `https://api.groq.com/openai/v1` |
| Ollama | `http://localhost:11434/v1` |

The adapter appends `/chat/completions` once. Only localhost and loopback IPs permit HTTP. The configured server receives the key when set.

## Probe and launch

Optionally set `FIXKEY_TIMEOUT_SECONDS` to an integer from 5 through 60. The default is 20. Run the probe before enabling live edits.

```powershell
dotnet run --project src/FixKey -- --test-connection
if ($LASTEXITCODE -eq 0) {
    dotnet run --project src/FixKey -- --debug
}
```

Check the provider name in the startup trace. The connection command exits with 0 on success and 1 on failure. It never opens the tray or reads the clipboard. When the tray is running, select a test sentence and press Alt+Q. Use 1–4 to choose an edit, or 5 to expand your presets. The initial presets are natural English translation and concise bullet points. Arrow keys and Enter also work. Escape and outside clicks cancel. Ctrl+Alt+F runs grammar repair directly. Check the result, Ctrl+Z and clipboard restoration.

In offline mock mode, all actions run the deterministic typo replacements. Use a configured live provider to judge tone, translation and summaries.

Exit through the tray and close the dedicated terminal. To explicitly clear a key in the current process, use `Remove-Item Env:FIXKEY_API_KEY -ErrorAction SilentlyContinue`.
