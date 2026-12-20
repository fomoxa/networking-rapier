# 23.7a Release 0.7.1

> Step 23.7a of the `unity` repository. Its `implementation/23-7a-release.md` holds the full listings. The design is Q410 of `design/open-questions.md` there: `com.fomoxa.networking` 0.11.0 and this package 0.7.1 with `RapierPackage.CoreVersion` "0.11.0". The C# code and the native libraries of this package did not change since 0.7.0. Status: Applied.

| | Work | Status |
|---|---|:---:|
| 1 | `package.json` 0.7.1, `RapierPackage.CoreVersion` "0.11.0", README | ✅ |
| 2 | CI pinned to the 0.11.0 Core | ✅ |
| 3 | dotnet tests with the 0.11.0 Core | ✅ |
| 4 | Tag `0.7.1` on `main` | ✅ |

## CI

`CORE_COMMIT` is `8e2fafb92154196d22ea863ac828680bc3464c5d`, the commit tagged `0.11.0` in `fomoxa/com.fomoxa.networking`. Push the Core before this repository, or CI cannot fetch the commit.

## Checks

Only `CoreVersion` changed, so the Unity tests, the two-sided check, the player check and `Tools/rooms-check.sh` did not run again (Q410 (2) A). The dotnet tests ran with the 0.11.0 Core, as CI runs them. The results are in section 5 of `implementation/23-7a-release.md` of the `unity` repository.
