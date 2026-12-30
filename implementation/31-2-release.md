# 31.2 Release 0.7.9 for com.fomoxa.networking 0.13.0

> Step 31.2 of the `unity` repository. Its `implementation/31-2-release.md` describes the change and the checks. The release is `com.fomoxa.networking` 0.13.0, which adds `[NetworkData]` classes, and this package 0.7.9 with `RapierPackage.CoreVersion` "0.13.0". Apart from that constant, the C# code and the native libraries of this package did not change since 0.7.0.

| | Work | Status |
|---|---|:---:|
| 1 | `package.json` 0.7.9, `RapierPackage.CoreVersion` "0.13.0", README | ✅ |
| 2 | CI pinned to the 0.13.0 Core | ✅ |
| 3 | dotnet tests and bench build with that Core | ✅ |
| 4 | Tag `0.7.9` on `main` | ✅ |

## CI

`CORE_COMMIT` is `87c7f8d3adb893f0588d108d0ff6c89907e8bf3b`, the commit tagged `0.13.0` in `fomoxa/com.fomoxa.networking`. Push the Core before this repository, or CI cannot fetch the commit.

## Checks

| Check | Result |
|---|---|
| dotnet tests | 129 of 129 |
| Bench build | 0 warnings, 0 errors |

The Unity checks of this repository did not run, because only a version number changed.
