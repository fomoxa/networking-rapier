# 30.3 Release 0.7.8 for com.fomoxa.networking 0.12.4

> Step 30.3 of the `unity` repository. Its `implementation/30-3-quickstart-urp.md` describes the change and the checks. The release is `com.fomoxa.networking` 0.12.4, which only changes the material of the Quickstart sample, and this package 0.7.8 with `RapierPackage.CoreVersion` "0.12.4". Apart from that constant, the C# code and the native libraries of this package did not change since 0.7.0.

| | Work | Status |
|---|---|:---:|
| 1 | `package.json` 0.7.8, `RapierPackage.CoreVersion` "0.12.4", README | ✅ |
| 2 | CI pinned to the 0.12.4 Core | ✅ |
| 3 | dotnet tests and bench build with that Core | ✅ |
| 4 | Tag `0.7.8` on `main` | ✅ |

## CI

`CORE_COMMIT` is `5636324cdd07923bd53af48e1b9f61ed8a47115b`, the commit tagged `0.12.4` in `fomoxa/com.fomoxa.networking`. Push the Core before this repository, or CI cannot fetch the commit.

## Checks

| Check | Result |
|---|---|
| dotnet tests | 129 of 129 |
| Bench build | 0 warnings, 0 errors |

The Unity checks of this repository did not run, because only a version number changed.
