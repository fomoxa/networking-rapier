# 29.2 Release 0.7.6

> Step 29.2 of the `unity` repository. Its `implementation/29-2-release.md` lists the versions and the checks. The release is `com.fomoxa.networking` 0.12.2, in which a client that leaves over TCP or WebSocket waits for the server to close, and this package 0.7.6 with `RapierPackage.CoreVersion` "0.12.2". The C# code and the native libraries of this package did not change since 0.7.0.

| | Work | Status |
|---|---|:---:|
| 1 | `package.json` 0.7.6, `RapierPackage.CoreVersion` "0.12.2", README | ✅ |
| 2 | CI pinned to the 0.12.2 Core | ✅ |
| 3 | dotnet tests and bench build with the 0.12.2 Core | ✅ |
| 4 | Tag `0.7.6` on `main` | ✅ |

## CI

`CORE_COMMIT` is `741c05dbb5fbb71d5091f91484b2581e05500169`, the commit tagged `0.12.2` in `fomoxa/com.fomoxa.networking`. Push the Core before this repository, or CI cannot fetch the commit.

## Checks

Only `CoreVersion` changed, so the Unity tests, the two-sided check, the player check and `Tools/rooms-check.sh` did not run again, as in 27.1. The dotnet tests (129 of 129) and the bench build (0 warnings, 0 errors) ran with the Core of the commit above.
