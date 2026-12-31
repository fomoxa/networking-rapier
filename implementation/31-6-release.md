# 31.6 Release 0.7.10 for com.fomoxa.networking 0.14.0

> Step 31.6 of the `unity` repository. Its `implementation/31-6-release.md` describes the change and the checks. The release is `com.fomoxa.networking` 0.14.0, which adds enums to RPCs, state, messages and collections, and this package 0.7.10 with `RapierPackage.CoreVersion` "0.14.0". Apart from that constant, the C# code and the native libraries of this package did not change since 0.7.0.

| | Work | Status |
|---|---|:---:|
| 1 | `package.json` 0.7.10, `RapierPackage.CoreVersion` "0.14.0", README | ✅ |
| 2 | CI pinned to the 0.14.0 Core | ✅ |
| 3 | dotnet tests and bench build with that Core | ✅ |
| 4 | Tag `0.7.10` on `main` | ✅ |

## CI

`CORE_COMMIT` is `0b92098ab10370f35b32dadc059a6be1e6a7f078`, the commit tagged `0.14.0` in `fomoxa/com.fomoxa.networking`. Push the Core before this repository, or CI cannot fetch the commit.

## Checks

| Check | Result |
|---|---|
| dotnet tests | 129 of 129 |
| Bench build | 0 warnings, 0 errors |

The Unity checks of this repository did not run, because only a version number changed.
