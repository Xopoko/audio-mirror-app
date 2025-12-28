# Contributing to AudioMirror

Thanks for taking the time to contribute.

## Development setup
- Windows 10 2004+ or Windows 11
- .NET 8 SDK
- Visual Studio 2022 (recommended)

Build and run:
```bash
dotnet restore AudioMirror.App.sln
dotnet build AudioMirror.App.sln -c Release
dotnet run --project AudioMirror.App
```

## Code style
- Follow the `.editorconfig` rules.
- Keep UI strings consistent with the current language (English).

## Logs
Runtime logs are written to `%LOCALAPPDATA%\AudioMirror\logs\AudioMirror.log`.

## Submitting changes
- For significant changes, open an issue first to discuss scope.
- Keep PRs focused and include a short test note.
