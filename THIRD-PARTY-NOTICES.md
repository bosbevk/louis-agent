# Third-party notices

> **Reference.** The parts of louis-agent that someone else wrote, and the licence each one keeps. The repo's own
> [LICENSE](LICENSE) (MIT) covers only what the copyright holder wrote; everything below stays under
> its own licence, and its notice goes with it.

Why this file exists: the sites and the review web app run as Blazor WebAssembly, so their DLLs are downloaded into every
visitor's browser. That counts as handing the code out, and MIT, BSD and Apache all ask that their notice travels with
it ([ADR 0016](src/docs/adr/0016-licence-all-rights-reserved.md)). The exact version of each package is in the `.csproj`
that references it; the full licence texts are at the links.

## NuGet packages

| Package | Licence | Copyright holder |
|---|---|---|
| Anthropic | [MIT](https://licenses.nuget.org/MIT) | Anthropic |
| DocumentFormat.OpenXml | [MIT](https://licenses.nuget.org/MIT) | Microsoft |
| dotenv.net | [MIT](https://github.com/bolorundurowb/dotenv.net/blob/master/LICENSE) | Winner-Timothy Bolorunduro |
| ExcelDataReader | [MIT](https://licenses.nuget.org/MIT) | ExcelDataReader developers |
| Markdig | [BSD-2-Clause](https://licenses.nuget.org/BSD-2-Clause) | Alexandre Mutel |
| Microsoft.AspNetCore.Components.Web, .WebAssembly, .WebAssembly.Server, .WebAssembly.DevServer | [MIT](https://licenses.nuget.org/MIT) | Microsoft |
| Microsoft.AspNetCore.Identity.EntityFrameworkCore, .Authentication.Google, .Authentication.MicrosoftAccount, .Authentication.OpenIdConnect, .Components.Authorization, Microsoft.EntityFrameworkCore.SqlServer, System.Security.Cryptography.Pkcs (the accounts) | [MIT](https://licenses.nuget.org/MIT) | Microsoft |
| Microsoft.Extensions.AI, .AI.OpenAI | [MIT](https://licenses.nuget.org/MIT) | Microsoft |
| Microsoft.Extensions.FileProviders.Composite, .Embedded | [MIT](https://licenses.nuget.org/MIT) | Microsoft |
| ModelContextProtocol, ModelContextProtocol.AspNetCore, ModelContextProtocol.Core | [Apache-2.0](https://licenses.nuget.org/Apache-2.0) | ModelContextProtocol authors |
| MongoDB.Driver | [Apache-2.0](https://licenses.nuget.org/Apache-2.0) | MongoDB Inc. |
| Net.Codecrete.QrCodeGenerator | [MIT](https://licenses.nuget.org/MIT) | Manuel Bleichenbacher |
| OllamaSharp | [MIT](https://github.com/awaescher/OllamaSharp/blob/main/LICENSE) | Andreas Wäscher |
| OpenTelemetry, OpenTelemetry.Exporter.OpenTelemetryProtocol | [Apache-2.0](https://licenses.nuget.org/Apache-2.0) | OpenTelemetry Authors |
| PdfPig | [Apache-2.0](https://licenses.nuget.org/Apache-2.0) | UglyToad |
| PuppeteerSharp | [MIT](https://licenses.nuget.org/MIT) | Darío Kondratiuk |
| Serilog.Extensions.Logging, Serilog.Sinks.Console, .File, .OpenTelemetry | [Apache-2.0](https://licenses.nuget.org/Apache-2.0) | Serilog Contributors |
| Spectre.Console, Spectre.Console.Ansi (the terminal's chat) | [MIT](https://licenses.nuget.org/MIT) | Patrik Svensson, Phil Scott, Nils Andresen, Cédric Luthi |
| YamlDotNet | [MIT](https://licenses.nuget.org/MIT) | Antoine Aubry |

The .NET runtime and base class library that ship with each app are Microsoft's, under the
[MIT licence](https://github.com/dotnet/runtime/blob/main/LICENSE.TXT). The test projects' packages (NUnit, bUnit and
the like) and the Sass compiler the build runs (AspNetCore.SassCompiler, which carries Dart Sass) are only used to
build and test, and are never handed out: an app ships the CSS the build made, not the compiler.

## Loaded by the web pages

The pages fetch these from Google Fonts at run time, so no copy is in the repo.

| What | Licence | Where |
|---|---|---|
| Fonts: IBM Plex Mono, VT323 (the code-review app alone) | [SIL OFL 1.1](https://openfontlicense.org) | Google Fonts, linked from the app's `index.html` |
| Fonts: Geist, Geist Mono (the card pages of `src/tools/LouisAgent.FilmExport`, drawn on our own machine) | [SIL OFL 1.1](https://openfontlicense.org) | Google Fonts, linked from those pages |

## Copied into the code

A few pieces of someone else's work are kept in the repo. The scripts, styles and fonts in `LouisAgent.Web` are served
by the apps that use them and go into its package. Geist, Geist Mono and Google Sans were taken from Google Fonts on
2026-12-24, only the parts with the Latin letters, the extended Latin ones and the signs file trees are drawn with. Each
font's folder holds its licence.

| What | Licence | Where |
|---|---|---|
| Bootstrap 5.3.3, its styles and its script bundle (every web app) | [MIT](https://github.com/twbs/bootstrap/blob/v5.3.3/LICENSE) · The Bootstrap Authors, 2011-2024 | `src/web/LouisAgent.Web/wwwroot/lib/bootstrap/` |
| Popper 2.11.8, inside Bootstrap's script bundle | [MIT](https://github.com/floating-ui/floating-ui/blob/v2.11.8/LICENSE.md) · Federico Zivolo, 2019 | `src/web/LouisAgent.Web/wwwroot/lib/bootstrap/` |
| highlight.js 11.11.2 (the review web app, the starter and louis-agent.dev) | [BSD-3-Clause](https://github.com/highlightjs/highlight.js/blob/11.11.2/LICENSE) · Ivan Sagalaev, 2006 | `src/web/LouisAgent.Web/wwwroot/lib/highlight/` |
| Geist and Geist Mono, the fonts every site's words and code are set in | [SIL OFL 1.1](src/web/LouisAgent.Web/wwwroot/fonts/geist/OFL.txt) · Copyright 2024 The Geist Project Authors ([geist-font](https://github.com/vercel/geist-font)) | `src/web/LouisAgent.Web/wwwroot/fonts/geist/`, `.../fonts/geist-mono/` |
| Google Sans, the sign-in button's font | [SIL OFL 1.1](src/web/LouisAgent.Web/wwwroot/fonts/google-sans/OFL.txt) · Copyright 2025 The Google Sans Project Authors ([googlesans](https://github.com/googlefonts/googlesans)) | `src/web/LouisAgent.Web/wwwroot/fonts/google-sans/` |
| Bodoni Moda, Cormorant Garamond, Gloock, Hanken Grotesk, Josefin Sans, Jost and Lora, the showroom's faces | SIL OFL 1.1 · each family's authors, named in its `OFL.txt` | `src/web/LouisAgent.Web/wwwroot/fonts/showroom/` |
| Tabler Icons: the path data of the icons the docs' diagrams draw on their cards and a page draws as its line icons | [MIT](src/web/LouisAgent.Diagrams.Engine/Icons/LICENSE-tabler-icons.txt) · Paweł Kuna | `src/web/LouisAgent.Diagrams.Engine/Icons/IconPaths.cs` |

## Container images

The Docker images build on others' images (Microsoft's .NET and Aspire dashboard images, MongoDB, Chromium's
headless shell, SearXNG and Ollama, named in `demos/louis-agent/docker/images/` and the compose files). Each keeps its own licence; we run them, we don't ship
them inside our code.

---
[Docs index](src/docs/README.md) · Related: [LICENSE](LICENSE) · [ADR 0016](src/docs/adr/0016-licence-all-rights-reserved.md)
