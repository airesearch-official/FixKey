# FixKey

Highlight text in a Windows app and press **Alt+Q** to choose a rewrite, or **Ctrl+Alt+F** to fix spelling and grammar immediately. FixKey pastes the result back into the same selection.

> “I recieve teh grammer correction.” → “I receive the grammar correction.”

FixKey lives in the system tray on **Windows 10 and 11 x64**. Use your own AI provider or a local Ollama model. The portable download includes .NET. No installer, administrator access or FixKey account is required.

## Download and get started in 60 seconds

Have a provider key or local model ready. If you need one, start with [provider setup](#provider-setup).

> **Windows SmartScreen** may warn that this unsigned open-source app is unrecognized. Download only from this repository's **Releases** page. Before opening the EXE, run `Get-FileHash .\FixKey.exe -Algorithm SHA256` in PowerShell in the download folder and compare the full hash with the one for that release. **Stop if they differ.** If the hash matches and you trust the source, choose **More info → Run anyway** if Windows offers it. You can also [build from source](#build-from-source).

1. Open **Releases**, choose the latest release and download **FixKey.exe** under **Assets**. Verify the download as described above.
2. Put the EXE in a folder you plan to keep. Double-click it. The first launch may take a few seconds.
3. In **Settings → Providers**, choose your provider and enter its details. Click **Test Connection**. This sends a short spelling sample and may use provider credits.
4. Click **Save**, look for **✓ Settings saved**, then **Close**. FixKey keeps running. Double-click the checkmark in the taskbar tray to reopen Settings. Check the hidden icons under **^** if needed.
5. In Notepad, type `I recieve teh grammer correction.` and select the sentence. Press and release **Alt+Q**, then **1**. Review the change. Use **Ctrl+Z** in the editor to undo if supported.

## Provider setup

Choose one provider. A model ID is the exact name your provider uses for a model. Availability, usage limits, billing and data handling depend on your account. Always test with non-sensitive text first.

### Google AI Studio · Free tier available

1. Sign in to [Google AI Studio](https://aistudio.google.com/apikey) and create an API key. See [Google's key guide](https://ai.google.dev/gemini-api/docs/api-key) if you need to select a project.
2. Select **Google AI Studio** in FixKey and paste the key into **API key**.
3. Select a model or type an available ID without `models/`. Check [Gemini pricing](https://ai.google.dev/gemini-api/docs/pricing) for free-tier eligibility, limits and how Google uses data for your tier.
4. Choose **Test Connection → Save**.

### Google Vertex AI · Service account or ADC

1. Follow [Google Cloud's setup guide](https://cloud.google.com/vertex-ai/generative-ai/docs/start/quickstarts/quickstart-multimodal) to prepare a project with billing, Vertex AI API access and permission to call the model.
2. Select **Google Vertex AI** and choose one sign-in method.
   - **Service account JSON** — Click **Browse** and select a trusted service account key file. Check the detected project ID. Keep the file in a protected, permanent location outside this repository. See [Google's key safety guidance](https://cloud.google.com/iam/docs/best-practices-for-managing-service-account-keys).
   - **Application Default Credentials (ADC)** — [Configure ADC](https://cloud.google.com/docs/authentication/provide-credentials-adc), for example with `gcloud auth application-default login`. Check **Use Application Default Credentials (ADC) instead** and enter your project ID.
3. Choose **global** or a region that serves your model. Enter its model ID. The tested combination was `gemini-3.5-flash-lite` in `global`.
4. Choose **Test Connection → Save**. Keep the JSON file in place if you use one.

### OpenAI, OpenRouter, Groq or local Ollama

1. Select **OpenAI-Compatible** and choose the matching **Server preset**.
2. Use the provider's API key and model ID. The preset fills in the base URL.

| Preset | How to get started | Base URL |
| --- | --- | --- |
| OpenAI | Create an [API key](https://platform.openai.com/api-keys) and choose a [model](https://platform.openai.com/docs/models) with Chat Completions support. | `https://api.openai.com/v1` |
| OpenRouter | Create a [key](https://openrouter.ai/settings/keys) and copy the full [model ID](https://openrouter.ai/models), including its provider prefix. | `https://openrouter.ai/api/v1` |
| Groq | Create a [key](https://console.groq.com/keys) and choose a [supported model](https://console.groq.com/docs/models). | `https://api.groq.com/openai/v1` |
| Local Ollama | [Install Ollama](https://docs.ollama.com/quickstart), download a local chat model and leave Ollama running. Enter its exact name from `ollama list`. Leave the key blank for the default local server. | `http://localhost:11434/v1` |

3. When changing servers, clear the old key or enter a replacement. For a custom endpoint, use a trusted HTTPS server. HTTP is allowed only on loopback. FixKey appends `/chat/completions`.
4. Choose **Test Connection → Save**. If a local model takes time to load, adjust **General → Request timeout** up to 60 seconds.

## Shortcuts

| Keys | Action |
| --- | --- |
| **Alt+Q** | Open the action menu near the selection |
| **Ctrl+Alt+F** | Fix grammar and spelling immediately |
| **1** / **2** | Fix Grammar & Spelling / Make Natural & Clear |
| **3** / **4** | Professional Tone / Shorten & Summarize |
| **5** | Expand or collapse Custom Presets |
| **6** through **9** | Pick one of the first four expanded presets |
| **↑** / **↓** / **Tab**, then **Enter** | Navigate and choose any item |
| **Esc** | Dismiss the menu or cancel a pending rewrite |

You can also click an action. Clicking outside the menu dismisses it. While **Fixing…** is visible, keep the selection in place. Typing, clicking or switching windows can cancel the edit. Moving the pointer is fine.

Change the two global shortcuts under **Shortcuts**. On **General**, choose System, Dark or Light, or enable **Start FixKey with Windows**. **Save** applies changes immediately. **Close** discards unsaved edits, including a theme preview. **Quit FixKey** stops the app.

## Custom presets

Open **Actions & Prompts → + Add**. Give the preset a unique name such as **Translate to Hindi**. In the instruction field, enter “Translate into natural Hindi. Keep names, numbers, links and paragraph breaks.” Use the arrows to reorder presets, then **Save**. Select some text, press **Alt+Q → 5** and choose your preset.

## Privacy and security

- FixKey has **zero telemetry**. Choosing an action or using Instant Fix sends the selection and editing instructions only to your chosen AI endpoint. Opening and dismissing the menu makes no rewrite request. Cancellation cannot recall a request already sent. Check your provider's retention policy, including any downstream model providers.
- FixKey saves no rewrite history. It temporarily uses the Windows clipboard for copy and paste. Windows clipboard history, sync or third-party tools may retain copied text. Avoid passwords, secrets and sensitive selections.
- Saved API keys use [Windows DPAPI for the current user](https://learn.microsoft.com/en-us/dotnet/api/system.security.cryptography.dataprotectionscope). This protects stored keys but cannot isolate them from other software running as you. Leave a masked field blank to keep the saved key.
- Settings live in `%AppData%\FixKey`. Model names, custom prompts and the path to a Vertex JSON file are stored as plain text. Keep secrets out of prompts and URLs. Moving the EXE does not move credentials.
- FixKey checks the active editor before pasting. A failed request skips the paste. Review AI edits before sending or saving them.

## Tested app compatibility

| App | Live checks |
| --- | --- |
| Windows 11 Notepad | Menu by keyboard and mouse, Instant Fix and dismissal passed |
| Chrome · Google Translate input | Menu preserved the selection. Both shortcuts and dismissal passed |
| Chrome · Gemini web input | Menu preserved the selection. Both shortcuts and dismissal passed |
| Edge, Brave, WhatsApp, Discord, VS Code and Office | Further manual testing needed |

Windows 10 is a target platform awaiting live verification. See the [compatibility log](docs/Compatibility.md) for test scope and known limits.

FixKey needs an editable selection that accepts standard copy and paste. The replacement is plain text. Formatting and undo depend on the editor. Clipboard backup is best effort up to 25 MiB and can skip private formats. If an editor hides selection information, copying a whole line without a highlight can look like a selection. Always highlight the exact words first.

## Troubleshooting

| What happened | What to try |
| --- | --- |
| Nothing appeared after launch | Check the tray under **^**. A configured copy starts quietly and a second copy exits. Right-click the icon and choose **Settings**. |
| Shortcut unavailable | Close another app using it or record a new shortcut. Test in regular Notepad. Elevated windows and protected fields can block input. |
| No replacement | Release the shortcut, keep the selection and avoid copying anything else. Identical output is skipped. Check **Test Connection** and try a short sentence. |
| Authentication, permission or model error | Check your provider, key, model ID, region, project access and available quota. For a moved JSON file, use **Browse** again. |
| Timeout or rate limit | Check connectivity, wait before trying again, or increase the timeout in **General**. Confirm the local server is running if you use Ollama. |
| Startup stopped after moving the EXE | Quit the old copy and launch the new one once. Check **Start FixKey with Windows** and Windows **Startup Apps**. |

For troubleshooting builds, see [diagnostics and offline testing](docs/Providers.md). Avoid posting credentials, private prompts or personal file paths in issues.

## Uninstall

1. In **General**, uncheck **Start FixKey with Windows** and click **Save**. This removes only the `FixKey` value under `HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Run`. If the EXE was already removed, delete only that named value using Registry Editor.
2. Choose **Quit FixKey** or **Exit** in the tray menu. Delete **FixKey.exe**.
3. To erase preferences and encrypted keys, delete `%AppData%\FixKey`. The optional native extraction cache is normally in `%TEMP%\.net\FixKey`. External JSON files, ADC and provider accounts are separate. Revoke unused credentials with the provider.

## Build from source

Use Windows x64 and the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) specified in [global.json](global.json). From the repository root in PowerShell, run

```powershell
dotnet restore FixKey.sln --locked-mode
dotnet build FixKey.sln --no-restore
dotnet test FixKey.sln --no-build
dotnet run --project src/FixKey -- --mock --debug
```

Mock mode corrects `teh`, `recieve` and `grammer` offline. Exit through the tray before switching builds. For the portable EXE, run

```powershell
.\scripts\Publish.ps1
```

The script runs locked restores, a Release build, the tests and a compressed [self-contained single-file publish](https://learn.microsoft.com/en-us/dotnet/core/deploying/single-file/overview). It prints the byte count and SHA256 of `dist\FixKey.exe`. The Windows publish dependency graph has its own `packages.publish.lock.json`. Keep credentials, settings and binaries out of commits.

[Architecture](ARCHITECTURE.md) · [Roadmap](ROADMAP.md) · [MIT license](LICENSE)
