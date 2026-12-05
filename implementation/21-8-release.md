# 21.8 Release 0.5.0

> Step 21.8 of the `unity` repository. Its `implementation/21-8-release.md` holds the full listings. The design is Q358 of `design/open-questions.md` there: `com.fomoxa.networking` 0.8.0 and this package 0.5.0 with `RapierPackage.CoreVersion` "0.8.0". Since 0.4.1 the package gained the Fomoxa icon on `RapierPhysics` (21.6b) and query poses for lag compensation in `RapierWorld`, `RapierWorld2D` and the native crate (21.7). Status: Applied.

| | Work | Status |
|---|---|:---:|
| 1 | Native libraries of every platform built from `fba1af9` by the workflow `native-libraries` (`8c8ea43`) | ✅ |
| 2 | `package.json` 0.5.0, `RapierPackage.CoreVersion` "0.8.0", README | ✅ |
| 3 | CI pinned to the 0.8.0 Core | ✅ |
| 4 | dotnet tests, Unity tests, two-sided check and player check with the 0.8.0 Core | ✅ |
| 5 | Tag `0.5.0` on `main` | ✅ |

## CI

`CORE_COMMIT` is `7e6ac794c0ace06755e7c6093d0ef18aeeeeda84`, the commit tagged `0.8.0` in `fomoxa/com.fomoxa.networking`. Push the Core before this repository, or CI cannot fetch the commit.

## Checks

The C# code and the native libraries changed, so every check ran again (Q358 (2) A). The results are in the checks section of `implementation/21-8-release.md` of the `unity` repository.
