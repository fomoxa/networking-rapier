# 27.1 Release 0.7.5

> Step 27.1 of the `unity` repository. Its `implementation/27-1-fomoxac-024.md` lists the repositories of the release and the checks. The release is `com.fomoxa.networking` 0.12.1, which bundles `fomoxac` 0.2.4, and this package 0.7.5 with `RapierPackage.CoreVersion` "0.12.1". The C# code and the native libraries of this package did not change since 0.7.0.

| | Work | Status |
|---|---|:---:|
| 1 | `package.json` 0.7.5, `RapierPackage.CoreVersion` "0.12.1", README | ✅ |
| 2 | CI pinned to the 0.12.1 Core | ✅ |
| 3 | dotnet tests and bench build with the 0.12.1 Core | ✅ |
| 4 | Tag `0.7.5` on `main` | ⬜ |

## CI

`CORE_COMMIT` is `3f0e3397d5ee657bce92cf9f89f114785d11917a`, the commit to be tagged `0.12.1` in `fomoxa/com.fomoxa.networking`. Push the Core before this repository, or CI cannot fetch the commit.

## Checks

Only `CoreVersion` changed, so the Unity tests, the two-sided check, the player check and `Tools/rooms-check.sh` did not run again, as in 26.6. The dotnet tests (129 of 129) and the bench build (0 warnings, 0 errors) ran with the Core of the commit above.
