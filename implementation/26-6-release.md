# 26.6 Release 0.7.4

> Step 26.6 of the `unity` repository. Its `implementation/26-6-release.md` lists the changed files and the command for the full diff. The design is Q426 of `design/open-questions.md` there: `com.fomoxa.networking` 0.12.0 and this package 0.7.4 with `RapierPackage.CoreVersion` "0.12.0". The C# code and the native libraries of this package did not change since 0.7.0. Status: Applied.

| | Work | Status |
|---|---|:---:|
| 1 | `package.json` 0.7.4, `RapierPackage.CoreVersion` "0.12.0", README | ✅ |
| 2 | CI pinned to the 0.12.0 Core | ✅ |
| 3 | dotnet tests and bench build with the 0.12.0 Core | ✅ |
| 4 | Tag `0.7.4` on `main` | ✅ |

## CI

`CORE_COMMIT` is `f899a206bd1eebae492a80927ffd0fb1392495a9`, the commit tagged `0.12.0` in `fomoxa/com.fomoxa.networking`. Push the Core before this repository, or CI cannot fetch the commit.

## Checks

Only `CoreVersion` changed, so the Unity tests, the two-sided check, the player check and `Tools/rooms-check.sh` did not run again (Q426 (1) A). The Core of 0.12.0 adds members to `IServerEntityBackend` and `IClientEntityBackend`, which this package does not implement; the package compiles with it unchanged. The dotnet tests ran with the 0.12.0 Core, as CI runs them. The results are in section 5 of `implementation/26-6-release.md` of the `unity` repository.
