# 20.5 Release 0.4.1

> Step 20.5 of the `unity` repository. Its `implementation/20-5-release.md` holds the full listings. The design is Q345 of `design/open-questions.md` there: `com.fomoxa.networking` 0.7.0 and this package 0.4.1 with `RapierPackage.CoreVersion` "0.7.0". The C# code and the native libraries of this package did not change since 0.4.0. Status: Applied.

| | Work | Status |
|---|---|:---:|
| 1 | `package.json` 0.4.1, `RapierPackage.CoreVersion` "0.7.0", README | ✅ |
| 2 | CI pinned to the 0.7.0 Core | ✅ |
| 3 | dotnet tests with the 0.7.0 Core | ✅ |
| 4 | Tag `0.4.1` on `main` | ✅ |

## CI

`CORE_COMMIT` is `8994d12775b96aabed4901cf1af8da26cbe365d0`, the commit tagged `0.7.0` in `fomoxa/com.fomoxa.networking`. Push the Core before this repository, or CI cannot fetch the commit.

## Checks

Only `CoreVersion` changed, so the Unity tests, the two-sided check, the player check and `Tools/rooms-check.sh` did not run again (Q345 (3) A). The dotnet tests ran with the 0.7.0 Core, as CI runs them. The results are in section 5 of `implementation/20-5-release.md` of the `unity` repository.
