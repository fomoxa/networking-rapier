# 24.4 Release 0.7.2

> Step 24.4 of the `unity` repository. Its `implementation/24-4-release.md` lists the changed files and the command for the full diff. The design is Q417 of `design/open-questions.md` there: `com.fomoxa.networking` 0.11.1 and this package 0.7.2 with `RapierPackage.CoreVersion` "0.11.1". The C# code and the native libraries of this package did not change since 0.7.0. Status: Applied.

| | Work | Status |
|---|---|:---:|
| 1 | `package.json` 0.7.2, `RapierPackage.CoreVersion` "0.11.1", README | ✅ |
| 2 | CI pinned to the 0.11.1 Core | ✅ |
| 3 | dotnet tests with the 0.11.1 Core | ✅ |
| 4 | Tag `0.7.2` on `main` | ✅ |

## CI

`CORE_COMMIT` is `5dba9358862d7811f9cb2d1362bb953c4464ab40`, the commit tagged `0.11.1` in `fomoxa/com.fomoxa.networking`. Push the Core before this repository, or CI cannot fetch the commit.

## Checks

Only `CoreVersion` changed, so the Unity tests, the two-sided check, the player check and `Tools/rooms-check.sh` did not run again (Q417 (1) A). The dotnet tests ran with the 0.11.1 Core, as CI runs them. The results are in section 5 of `implementation/24-4-release.md` of the `unity` repository.
