# Credits

Every third-party asset in this repository is listed here with its author, source and license.
Nothing is added to `Assets/` without a row in this table.

| Asset | Path | Author | Source | License |
|---|---|---|---|---|
| — | — | — | — | — |

## Rules for adding assets

- Allowed: CC0, CC BY (with attribution here), OFL for fonts, original work.
- Not allowed: assets without an explicit license, "free for personal use", scans or redraws of published games.
- Unity Asset Store assets cannot be redistributed: keep them in `Assets/ThirdPartyPrivate/`, which is ignored by git.

## Libraries

Precompiled libraries shipped in `Packages/com.lighthouses.core/Plugins/`. License texts are in the `Licenses/` folder next to them.

| Library | Version | Author | Source | License |
|---|---|---|---|---|
| Arch | 3.2.0 | genaray | https://github.com/genaray/Arch | Apache-2.0 |
| Arch.LowLevel | 1.1.5 | genaray | https://github.com/genaray/Arch.Extended | Apache-2.0 |
| ZeroAllocJobScheduler (`Schedulers.dll`) | 2.0.1 | genaray | https://github.com/genaray/ZeroAllocJobScheduler | Apache-2.0 |
| Collections.Pooled | 2.0.0-preview.27 | Joel Mueller | https://github.com/jtmueller/Collections.Pooled | MIT |
| CommunityToolkit.HighPerformance | 8.2.2 | .NET Foundation and Contributors | https://github.com/CommunityToolkit/dotnet | MIT |
| Microsoft.Extensions.ObjectPool | 7.0.0 | Microsoft | https://github.com/dotnet/aspnetcore | MIT |
| System.Runtime.CompilerServices.Unsafe | 6.0.0 | Microsoft | https://github.com/dotnet/runtime | MIT |

Libraries that are not in this repository: the package managers download them.

| Library | Version | Author | Source | License |
|---|---|---|---|---|
| Newtonsoft.Json | 13.0.2 | James Newton-King | https://github.com/JamesNK/Newtonsoft.Json | MIT |

Unity gets it from the package `com.unity.nuget.newtonsoft-json` 3.2.2 (the wrapper is under the Unity Companion License), `dotnet/` gets it from NuGet.
