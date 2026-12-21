# 25.4 Release 0.7.3

> Step 25.4 of the `unity` repository. Its `implementation/25-4-release.md` lists the changed files and the command for the full diff. The design is Q419 of `design/open-questions.md` there: `com.fomoxa.networking` 0.11.2 and this package 0.7.3 with `RapierPackage.CoreVersion` "0.11.2". The C# code and the native libraries of this package did not change since 0.7.0. Status: Applied.

| | Work | Status |
|---|---|:---:|
| 1 | `package.json` 0.7.3, `RapierPackage.CoreVersion` "0.11.2", README | ✅ |
| 2 | CI pinned to the 0.11.2 Core | ✅ |
| 3 | dotnet tests with the 0.11.2 Core | ✅ |
| 4 | Tag `0.7.3` on `main` | ✅ |

## CI

`CORE_COMMIT` is `d6425a7525c765c0b0bbd9acb2c8a2ad41986daa`, the commit tagged `0.11.2` in `fomoxa/com.fomoxa.networking`. Push the Core before this repository, or CI cannot fetch the commit.

## Checks

Only `CoreVersion` changed, so the Unity tests, the two-sided check, the player check and `Tools/rooms-check.sh` did not run again (Q419 (1) A). The dotnet tests ran with the 0.11.2 Core, as CI runs them. The results are in section 5 of `implementation/25-4-release.md` of the `unity` repository.
