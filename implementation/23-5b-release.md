# 23.5b Release 0.7.0

> Step 23.5b of the `unity` repository. Its `implementation/23-5b-release.md` holds the full listings. The design is Q404 of `design/open-questions.md` there: `com.fomoxa.networking` 0.10.0 and this package 0.7.0 with `RapierPackage.CoreVersion` "0.10.0". Since 0.6.0 prefabs on a console server declare joints in shared code (`SetPrefabJoints`, `PrefabJoint`, `PrefabJoint2D`) and Unity compares them with the prefab (23.2), native ray and shape casts return the index of the hit collider (23.3), and joints are described per axis, break by force and torque, report breaks and convert `ConfigurableJoint` (23.4). Status: Applied.

| | Work | Status |
|---|---|:---:|
| 1 | Native libraries of every platform built from `7c76f11` by the workflow `native-libraries` | ✅ |
| 2 | `package.json` 0.7.0, `RapierPackage.CoreVersion` "0.10.0", README | ✅ |
| 3 | CI pinned to the 0.10.0 Core | ✅ |
| 4 | dotnet tests, Unity tests, two-sided check and player check with the 0.10.0 Core | ✅ |
| 5 | Tag `0.7.0` on `main` | ✅ |

## CI

`CORE_COMMIT` is `5e077a52977816ee49ecb081aae971ee8ed6ab87`, the commit tagged `0.10.0` in `fomoxa/com.fomoxa.networking`. Push the Core before this repository, or CI cannot fetch the commit.
