# Contributing

Bug reports, translations and pull requests are welcome in English or Turkish.

## Layout

| Folder | Contents |
| --- | --- |
| `windows/` | C# and WPF app. `Shell` is the edge panel, `Island` is Ada, then `Calculator`, `Devices`, `Usage`, `Interface` and `Checks` |
| `macos/` | Swift package with SwiftUI and AppKit. Tests are in `Tests/IsolettaTests` |
| `docs/` | The website, plain HTML and CSS |
| `scripts/` | Checks used by the build and release workflows |

## Build and check

**Windows**, with the .NET 10 SDK:

```powershell
dotnet run --project windows      # run from source
./windows/package.ps1             # package, then run every check
```

**macOS 13 or later**, with Xcode 15 or later:

```bash
swift test --package-path macos
bash macos/package.sh
```

Packages are written to `dist/`. If you change the website or a Markdown file, also run `python scripts/check_docs.py`.

## Text

The interface is in Turkish and English. Write both at the call site:

```csharp
Label(Tr("Hızlı not", "Quick note"))
```

Never compare against displayed text. Use an enum or a flag instead.

## Pull requests

Keep one topic per pull request. Describe what you checked and on which system. For visual changes, add a before and after image without personal data.
