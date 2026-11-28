# Device filter matcher benchmark

The measurement behind the matcher decision in `../PerPlatformStripping.md` (section 8, "Matcher measurement"):
regular expressions against a custom wildcard matcher, for device filter text conditions (vendor, GPU name, driver
string, device model). Kept for re-runs; not part of the package and not compiled here.

## Files

| File | What it is |
|---|---|
| `Resources/DeviceMatchingCases.json` | 12 devices (4 captured from real hardware, 8 representative) and 15 rules, each in regex and wildcard form, with the devices it must match. |
| `IStringPattern.cs`, `WildcardPattern.cs`, `RegexPattern.cs` | The two matchers behind one interface (the wildcard one is the prototype of the chosen matcher). |
| `DeviceMatchingCases.cs`, `DeviceMatchingDevice.cs`, `DeviceMatchingRule.cs` | The JSON's types. |
| `AllocationCounter.cs` | Managed allocations between two points. It self-tests each method with a known allocation: `GC.GetAllocatedBytesForCurrentThread` returns 0 under Unity's Boehm GC, so the Editor uses the `GC Allocated In Frame` profiler counter and players the heap's growth with the GC disabled. |
| `DeviceMatchingBenchmark.cs` | Validates every case, then times (with `Stopwatch.GetTimestamp`) and counts allocations: first build and first match in a process, then warm builds and matches, best and median of 5. Players run it with `-fulumaMatcherBenchmark` (`[DeviceMatch]` log lines, then quit). |
| `Editor/DeviceMatchingTools.cs` | `RunBenchmarkFromCommandLine` (Editor run) and `BuildSizeVariantFromCommandLine` (release Android IL2CPP ARM64 player with `none`, `wildcard`, `regex` or `both` matchers, at a managed stripping level). |
| `dm_sizes.sh`, `dm_apk_sizes.py` | Builds the size variants and compares `libil2cpp.so`, the metadata and the APK against `none`. |
| `dm_phone.sh` | Runs the installed `both` player on one phone, a few rounds, and prints the results. |

## Running

1. Copy the `.cs` files and `Resources/` into a dev project's `Assets/` (any folder; `Editor/DeviceMatchingTools.cs`
   into an `Editor` folder). The runtime files compile only in the Editor or with the defines
   `FULUMA_MATCHER_WILDCARD` / `FULUMA_MATCHER_REGEX`, which the size builds pass.
2. Editor: `Unity.exe -batchmode -nographics -projectPath <project> -executeMethod
   DeviceMatchingTools.RunBenchmarkFromCommandLine -matcherOut <file>` (close the project in the Editor first).
3. Sizes: `PROJECT=<project> SCENE=<scene in it> dm_sizes.sh` (Git Bash). It backs up and restores the project's
   ProjectSettings; the players land in `<project>/Builds/DeviceMatching/`.
4. Phones: `adb install -r <project>/Builds/DeviceMatching/Minimal_both.apk`, check that nothing covers the app, then
   `ANDROID_SERIAL=<serial> dm_phone.sh <label> 3`.

> [!NOTE]
> The 2026-11-28 numbers come from Fuluma's dev project (Unity 6000.7.0b4, its benchmark scene, application id
> `com.saesentsessis.fuluma.profiling`). The scripts now default to `com.saesentsessis.devicematching`; pass `PKG`
> and `-matcherAppId` to reuse another id.
