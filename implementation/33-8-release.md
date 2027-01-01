# 33.8 Release 0.7.11 for com.fomoxa.networking 0.15.0

> Step 33.8 of the `unity` repository. Its `implementation/33-8-release.md` describes the change and the checks. The release is `com.fomoxa.networking` 0.15.0, whose companion packages accept later patches of the same minor version, and this package 0.7.11 with `RapierPackage.CoreVersion` "0.15.0".

| | Work | Status |
|---|---|:---:|
| 1 | `RapierPackage.CheckCore` uses `NetworkRuntime.IsCompatible`, so a 0.15 patch of the Core needs no new version of this package | ✅ |
| 2 | `package.json` 0.7.11, `RapierPackage.CoreVersion` "0.15.0", README | ✅ |
| 3 | The tests, the benchmark and the two-sided check target .NET 10 | ✅ |
| 4 | CI pinned to the 0.15.0 Core | ✅ |
| 5 | Tag `0.7.11` on `main` | ✅ |

## CI

`CORE_COMMIT` is `5a669328157b3e04488dfe2963ebff643d4bbbdc`, the commit tagged `0.15.0` in `fomoxa/com.fomoxa.networking`. Push the Core before this repository, or CI cannot fetch the commit.

## Checks

| Check | Result |
|---|---|
| dotnet tests on .NET 10 | 129 of 129 |
| Bench build on .NET 10 | 0 warnings, 0 errors |
| EditMode tests, Unity 6000.5.7f1 | 64 passed, 1 skipped, 0 failed |

Not run: the two-sided check, the player check and `Tools/rooms-check.sh`. Only the version condition changed in the C# code, and the native libraries did not change.
