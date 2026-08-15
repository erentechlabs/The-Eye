# TheEye architecture

## Design goals

The MVP targets Windows 10/11, keeps dependencies small, avoids global shortcut effects while the picker and panel are hidden, never writes screenshots to disk, and uses fully local AI by default. It therefore combines .NET 8 WPF, Ollama, Windows UI Automation, and direct Win32 P/Invoke without requiring a third-party desktop or OCR package.

## Components

| Component | Responsibility |
|---|---|
| `App` | Single-instance coordination, WPF lifecycle, and last-resort exception handling |
| `AppController` | Coordinates tray, selection, capture/text, AI, history, and panel workflows |
| `WindowSelectionService` | Validates the HWND under the transparent picker and owns the session-only keyboard hook |
| `WindowCaptureService` | DWM bounds, `PrintWindow`, visible-area fallback, and in-memory PNG encoding |
| `AccessibilityTextService` | Extracts and deduplicates UI Automation text with a fixed timeout |
| `OllamaAnalysisService` | Local text/vision requests, model responses, and connection errors |
| `OpenAiAnalysisService` | Optional Responses API requests, multimodal input, and friendly error mapping |
| `SettingsService` | Atomic JSON settings and DPAPI protection for an optional API key |
| `HistoryService` | Opt-in local history limited to 100 entries without screenshots or extracted text |
| WPF views | Picker overlay, click-through border, always-on-top response panel, settings, and history |

## User flow

```mermaid
flowchart LR
    A["Click tray icon"] --> B["Picker overlay and keyboard hook"]
    B --> C["Click a window"]
    C --> D["Validate HWND and DWM bounds"]
    D --> E["Hide picker; show border and panel"]
    E --> F["Analysis shortcut or Ask Again"]
    F --> G["UI Automation text"]
    F --> H["In-memory window PNG"]
    G --> I["Local Ollama or optional OpenAI"]
    H --> I
    I --> J["Plain English response"]
    J --> F
    J --> K["Esc or Close hides panel; retain HWND"]
    K --> L["Tray click restores the same HWND"]
    L --> F
```

## Security boundaries

1. The default Ollama provider requires no API key and communicates only with localhost.
2. The optional OpenAI key is accepted only in Settings and protected for the current Windows user with DPAPI.
3. Screenshot conversion to PNG and Base64 happens in memory; no temporary image file is created.
4. OpenAI requests use `store: false`.
5. History is opt-in and excludes the source screenshot and extracted window text.
6. The transparent picker and keyboard hook exist only during an open interaction session.
7. The panel and selection border are briefly hidden before fallback screen capture.

## Error and cancellation model

- Each analysis owns its own `CancellationTokenSource`.
- Esc cancels an active request and hides the panel while retaining a valid selected HWND.
- UI Automation extraction runs on a dedicated STA thread and is limited to five seconds.
- Network, authentication, quota, model, and server failures are mapped to concise English messages.
- The selected HWND and visible bounds are validated before every analysis.

## Extension points

- Add a Windows OCR implementation beside `AccessibilityTextService` through a future text-extractor interface.
- Add other local or remote vision providers through `IAnalysisService`.
- Replace JSON history with an encrypted SQLite store.
- Add MSIX packaging and an optional startup registration layer.
