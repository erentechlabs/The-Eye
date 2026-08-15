# TheEye

TheEye is a lightweight Windows 10/11 desktop assistant that runs in the system tray. Select any open window once, capture its current image and accessible text on demand, and receive a concise AI response in a modern always-on-top panel. Local Ollama analysis is the free, offline default; OpenAI is optional.

<p align="center">
  <img src="docs/images/theeye-settings.png" alt="TheEye English settings interface" width="540" />
</p>

<p align="center">
  <strong>Private by default · Local vision AI · Windows 10/11 · No screenshot files</strong>
</p>

## Features

- Select a real top-level window through a transparent full-screen picker
- Keep the selected window when the response panel is hidden to the tray
- Restore the same selection with one tray-icon click; use **Change Window** only when needed
- Draw a thin, click-through highlight around the selected window
- Capture only the selected window with `PrintWindow` and a visible-area fallback
- Extract readable text through Windows UI Automation
- Analyze text or image plus text with local Ollama and `qwen3-vl:8b`
- Optionally use the OpenAI Responses API
- Enter a custom question about the selected window
- Copy, repeat, close, and scroll long responses
- Configure the analysis shortcut, provider, model, mode, and optional history
- Protect an optional OpenAI API key with Windows DPAPI
- Process screenshots entirely in memory without writing temporary image files

## Requirements

- Windows 10 version 2004 (build 19041) or later, or Windows 11
- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) or later for development
- [Ollama for Windows](https://docs.ollama.com/windows) and `qwen3-vl:8b` for free local analysis
- An OpenAI API key only when the OpenAI provider is selected

## Run from source

Open PowerShell in the repository root:

```powershell
dotnet restore .\TheEye.sln
dotnet build .\TheEye.sln --configuration Debug
dotnet run --project .\src\TheEye.App\TheEye.App.csproj
```

Prepare the local vision model once:

```powershell
ollama pull qwen3-vl:8b
```

TheEye starts in the system tray without opening a main window. The default local provider does not require an API key.

## Usage

1. Make sure Ollama is running and `qwen3-vl:8b` is installed.
2. Left-click the TheEye tray icon and click the window you want to analyze.
3. The selected window receives a purple outline and the response panel opens beside it.
4. Optionally type a custom question in the panel.
5. Press **Right Arrow** by default, or click **Ask Again**, to analyze the current window state.
6. Use **Esc**, **×**, or **Close** to hide the panel to the tray. The selected window is retained.
7. Left-click the tray icon to restore the same window and panel.
8. To select a different window, right-click the tray icon and choose **Change Window**.

The analysis shortcut is not captured at application startup. Its keyboard hook exists only while the picker or response panel is open and is removed when the panel is hidden.

## Settings and local data

Application data is stored under:

```text
%LOCALAPPDATA%\TheEye
```

- `settings.json`: provider, model, shortcut, analysis mode, history preference, and an optional DPAPI-protected OpenAI key
- `history.json`: window title, custom question, AI response, and timestamp only when history is enabled

History never stores screenshots or extracted window text. Disabling history deletes the existing history file.

## Release build

Create a normal Release build:

```powershell
dotnet build .\TheEye.sln --configuration Release
```

Create a self-contained, single-file `win-x64` build:

```powershell
dotnet publish .\src\TheEye.App\TheEye.App.csproj `
  --configuration Release `
  --runtime win-x64 `
  --self-contained true `
  -p:PublishSingleFile=true `
  -p:EnableCompressionInSingleFile=true `
  --output .\publish\win-x64
```

The executable is created at `publish\win-x64\TheEye.exe` and does not require a separate .NET runtime installation.

## Architecture

See [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md) for component responsibilities and the end-to-end data flow.

```text
src/TheEye.App/
├── Core/             Constants and the AI system prompt
├── Models/           Settings, window, analysis, and history models
├── Native/           Win32 P/Invoke, DPI geometry, and shortcut parsing
├── Services/         Selection, capture, text, AI, settings, history, and tray services
├── Views/            Picker, selection border, response panel, settings, and history
├── AppController.cs  End-to-end workflow coordinator
└── App.xaml.cs       Lifecycle and single-instance coordination
```

The default provider is the local `http://localhost:11434/api/chat` Ollama endpoint. The screenshot is converted to Base64 in memory and sent through the local vision API together with accessible text and the optional custom question. OpenAI uses `POST /v1/responses` with `store: false` when explicitly selected.

The system prompt instructs the model to analyze the selected window, directly answer questions or errors, respond in English, and return plain text without Markdown markers.

Official references: [Ollama Windows](https://docs.ollama.com/windows), [Ollama vision](https://docs.ollama.com/capabilities/vision), [Qwen3-VL](https://ollama.com/library/qwen3-vl%3A8b), and [OpenAI image inputs](https://developers.openai.com/api/docs/guides/images-vision).

## Privacy and security

- Local Ollama analysis requires no API key and does not send screen data to an external service.
- The optional OpenAI key is never embedded in source code and is protected for the current Windows user with DPAPI.
- Screenshots are captured, encoded, and submitted in memory; the byte buffer is cleared after analysis.
- The application captures nothing until the user opens the window picker.
- Local response history is disabled by default.
- The application runs as the current user and does not request administrator privileges.

## Known Windows limitations

- Windows can return a black or empty image for DRM video, secure desktops, some hardware-accelerated windows, or custom GPU surfaces.
- Elevated applications may not expose accessibility data to a normally launched TheEye process.
- Some custom-drawn applications expose no UI Automation text; use **Analyze image and text** in that case.
- A window cannot be captured after it has closed, moved entirely off-screen, or been minimized.

## Removal

Exit TheEye from the tray menu and delete the published application folder. To remove local settings and optional history as well, delete `%LOCALAPPDATA%\TheEye`.
