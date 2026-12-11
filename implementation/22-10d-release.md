# 22.10d Release 0.6.0

> Step 22.10d of the `unity` repository. Its `implementation/22-10d-release.md` holds the full listings. The design is Q386 of `design/open-questions.md` there: `com.fomoxa.networking` 0.9.0 and this package 0.6.0 with `RapierPackage.CoreVersion` "0.9.0". Since 0.5.0 the native worlds can disable bodies, ignore collisions between two bodies and report bounding boxes (22.5b, 22.5c), `RapierScenes` implements `WorldOf`, `WorldOf2D`, the contact watch and `CollectTouching` of `IPhysicsScenes` (22.5d, 22.5e), and `RapierPhysics` implements `WorldOf`, `WorldOf2D`, `ObjectOf` and `ForgetBodies` of `NetworkPhysics` (22.5c, 22.6b). Status: Applied.

| | Work | Status |
|---|---|:---:|
| 1 | Native libraries of every platform built from `d6323e9` by the workflow `native-libraries` | ✅ |
| 2 | `package.json` 0.6.0, `RapierPackage.CoreVersion` "0.9.0", README | ✅ |
| 3 | CI pinned to the 0.9.0 Core | ✅ |
| 4 | `checks/rooms` imports `Fomoxa.Networking`, where `NetworkManager`, `NetworkObject` and `NetworkCollision` moved in 0.9.0 | ✅ |
| 5 | dotnet tests, Unity tests, two-sided check, player check and rooms check with the 0.9.0 Core | ✅ |
| 6 | Tag `0.6.0` on `main` | ✅ |

## CI

`CORE_COMMIT` is `1513814694d4206683e9e99a70a0e8b26b7992ba`, the commit tagged `0.9.0` in `fomoxa/com.fomoxa.networking`. Push the Core before this repository, or CI cannot fetch the commit.

## Checks

The C# code and the native libraries changed, so every check ran again (Q386 (4) A). The results are in the checks section of `implementation/22-10d-release.md` of the `unity` repository.
