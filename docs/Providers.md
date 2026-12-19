# Provider testing with the tray app

Use PowerShell from the FixKey repository root. Exit any running FixKey tray instance before changing providers. Environment variables apply at startup. An unset or blank `FIXKEY_PROVIDER` selects the offline mock, as does `mock`.

**Privacy and cost** — A connection probe sends “Fix teh spelling.” through the selected model once. Choosing a menu action or pressing Ctrl+Alt+F sends the selected text to that provider. Dismissing the menu sends nothing. Both can incur charges. Use disposable text first. Keep credentials outside the repository. Use a dedicated PowerShell session, avoid persistent environment settings, and close the session after testing. Environment variables are visible to child processes. M2 does not save keys to disk.

## Choose one provider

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

Optionally set `FIXKEY_TIMEOUT_SECONDS` to an integer from 1 through 600. The default is 30. Run the probe before enabling live edits.

```powershell
dotnet run --project src/FixKey -- --test-connection
if ($LASTEXITCODE -eq 0) {
    dotnet run --project src/FixKey -- --debug
}
```

Check the provider name in the startup trace. The connection command exits with 0 on success and 1 on failure. It never opens the tray or reads the clipboard. When the tray is running, select a test sentence and press Alt+Q. Use 1–4 to choose an edit, or 5 to expand the temporary presets. Choose 6 for natural English or 7 for concise bullet points. Arrow keys and Enter also work. Escape and outside clicks cancel. Ctrl+Alt+F runs grammar repair directly. Check the result, Ctrl+Z and clipboard restoration.

In offline mock mode, all actions run the deterministic typo replacements. Use a configured live provider to judge tone, translation and summaries.

Exit through the tray and close the dedicated terminal. To explicitly clear a key in the current process, use `Remove-Item Env:FIXKEY_API_KEY -ErrorAction SilentlyContinue`.
