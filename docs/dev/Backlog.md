# Backlog

Known issues and ideas not scheduled for a release yet. Newest first.

## Ideas

### Runtime manifest of the kept GPU buffer types

- **Asked:** 2026-11-28, while designing per-platform stripping (`docs/dev/PerPlatformStripping.md`, section 6), for Fuluma's GPU buffer types.
  Deferred by the user: the build-time check is enough for now.
- **Problem:** a device that resolves to a stripped buffer type variant draws with Unity's nearest variant (black
  or garbage, no error); Unity has no runtime query for stripped variants.
- **Idea:**
  - In `OnPreprocessBuild`, run the stripping rules for every platform of the build and write which buffer types
    each graphics API keeps into a small asset the player loads (preloaded or under Resources).
  - Fuluma's `GpuBufferTypes.Resolve` refuses a type that wasn't kept and logs one error naming the device.
  - Probably generic in ShaderWorks: kept values per keyword group and platform.
- **Build it when:** a real device reports capabilities outside its API's spec, or runtime changes of `gpuBufferType`
  need it.
