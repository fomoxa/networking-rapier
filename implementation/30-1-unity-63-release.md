# 30.1 Unity 6000.3 as the minimum version, release 0.7.7

> Step 30.1 of the `unity` repository. Its `implementation/30-1-unity-63-release.md` lists the versions and the checks. The release is `com.fomoxa.networking` 0.12.3, which installs on Unity 6000.3 or later, and this package 0.7.7 with `RapierPackage.CoreVersion` "0.12.3". Apart from that constant, the C# code and the native libraries of this package did not change since 0.7.0.

| | Work | Status |
|---|---|:---:|
| 1 | `package.json` 0.7.7 with `"unity": "6000.3"`, `RapierPackage.CoreVersion` "0.12.3", README | ✅ |
| 2 | `Tools/unity-windows-check.sh` and `Tools/player-check.sh` take `UNITY_VERSION` | ✅ |
| 3 | CI pinned to the 0.12.3 Core | ✅ |
| 4 | Unity tests and player check on Unity 6000.3.31f1; dotnet tests and bench build | ✅ |
| 5 | Tag `0.7.7` on `main` | ✅ |

## Scripts

With `UNITY_VERSION` set to another Editor, both scripts use a Windows folder of their own, and `Tools/unity-windows-check.sh` copies nothing back into the repository. The development Editor is still 6000.5.7f1.

`Tools/unity-windows-check.sh` now creates `test-project/Assets` in the Windows copy. The folder is empty, so git does not store it, and in a fresh clone Unity stopped with "Couldn't set project path".

## CI

`CORE_COMMIT` is `f3992374b0c3a422db9db857a9e7a4f31174d0ea`, the commit tagged `0.12.3` in `fomoxa/com.fomoxa.networking`. Push the Core before this repository, or CI cannot fetch the commit.

## Checks

| Check | Result |
|---|---|
| EditMode, Unity 6000.3.31f1 | 65 tests: 64 passed, 1 skipped (`TwoSidedClientCheck`, which needs a server), 0 failed |
| `Tools/player-check.sh windows-il2cpp`, Unity 6000.3.31f1 | PASS, same hashes as `golden.txt` |
| dotnet tests | 129 of 129 |
| Bench build | 0 warnings, 0 errors |

Not run on 6000.3: the two-sided check, the Web, Android and Windows Mono rows of the player check, and `Tools/rooms-check.sh`.
