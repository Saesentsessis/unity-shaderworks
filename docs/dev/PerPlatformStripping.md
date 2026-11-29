# Per-platform variant stripping and device filter lists

Status: **design agreed** (research and decisions 2026-11-28). Done: step 1 (ShaderWorks 0.2.0, 2026-11-29), step 2
(Fuluma `d6adcd0`: capability table, reachable sets, the Custom-mode build check), and the core of section 5
(`Saesentsessis.Rendering.Devices`, 2026-11-30, branch `dev/device_filter_list`; guide `Documentation~/DeviceFilterLists.md`).
Left: Fuluma's list, its runtime deny and stripping through the list (step 3). Fuluma
(`Saesentsessis/Fuluma`) is the first source and drives the requirements. Context in Fuluma's repository:
`docs/dev/GpuBufferTypes.md` (GPU buffer types, the ShaderWorks bullet), `docs/dev/VariantStripping.md` (today's
stripping), `docs/dev/Backlog.md` ("Per-GPU targeting asset"). In this repository: `docs/dev/Backlog.md` (the runtime
manifest), `docs/dev/DeviceMatching/` (the matcher benchmark).

## 1. Why

Today every graphics API of a build keeps every GPU buffer type variant: structured, 16 KB constant and 64 KB constant
(`FulumaShaderStrippingSource.GpuBufferTypes`). That is 3× the spot light variants of a feature, per graphics API, even
where a type can never be picked:

- D3D11 binds exactly 64 KB constant buffers, and WebGPU guarantees 64 KB uniform bindings, so the 16 KB window is
  unreachable there.
- WebGL 2 has no storage buffers, so the structured variants are unreachable there.
- Metal and D3D12 always have vertex storage buffers, so under `Auto` the constant variants are unreachable there.
- OpenGL Core always binds uniform blocks and `Auto` prefers them there, so the structured variants are unreachable.

## 2. What Unity gives (checked in the installed Editors with Cecil, 2026-11-28)

- **`ShaderCompilerData.shaderCompilerPlatform` and `ShaderCompilerData.buildTarget`** exist in 2022.3, 6000.3 and
  6000.7.
- **One snippet can hold several platforms.** `ShaderState.Process` already counts per platform run.
- **`ShaderCompilerPlatform` values:**
  - 2022.3: `D3D` (4), `GLES3x`, `Metal`, `OpenGLCore`, `Vulkan`, `Switch`, consoles.
  - 6000.0 adds `WebGPU` and `Switch2`.
  - 6000.7.0b4 adds `D3D12` (28), with `D3D11` as an alias of 4. 6000.3.16f1 has no `D3D12`.
- **`D3D` covers D3D11 and D3D12** until `D3D12` exists, so before 6000.7 the D3D12 player shares D3D11's variants.
- **`GLES3x` covers OpenGL ES 3.x and WebGL 2.** Unity's renderer list says `gles3` is "OpenGL ES 3.x, WebGL 2.0". Only
  `buildTarget == WebGL` tells them apart.
- **`PlayerSettings.GetGraphicsAPIs(target)`** gives the build's APIs (URP uses it the same way).
  `GetUseDefaultGraphicsAPIs` exists too.
- **`ShaderUtil.GetPassKeywords(shader, pass, stage, platform)`** exists in 2022.3+. Today `ShaderState` caches pass
  layouts without the platform. Unity allows `#pragma` inside `#if SHADER_API_MOBILE` / `SHADER_API_DESKTOP` (2022.3
  manual), so a pass's keywords can differ per platform. Layouts should be keyed by platform too.
- **URP strips per platform the same way.** `ShaderScriptableStripper` reads `shaderCompilerPlatform` (`isGLDevice`,
  foveated rendering).
- **Shader-side gating is not an option.** Conditional pragmas only accept `SHADER_API_MOBILE` / `SHADER_API_DESKTOP`
  (2022.3 manual; the 6000.3 manual no longer lists the limits), not `SHADER_API_GLES3` or `SHADER_API_D3D11`. Too
  coarse: GLES and Vulkan are both mobile.

## 3. ShaderWorks: rules per compiler platform

**Proposal (non-breaking for sources):**
- `StrippingContext` gains `CompilerPlatform` (`ShaderCompilerPlatform`) and `GraphicsApis` (the build's
  `GraphicsDeviceType`s that compile for that platform, from `GetGraphicsAPIs(target)`; for `D3D` before 6000.7 both
  D3D11 and D3D12 if enabled).
- `IShaderStrippingSource.CollectAutomaticPatterns` keeps its signature. A source that ignores the new properties
  behaves exactly as today.
- `ShaderState` keeps rules per platform (`Dictionary<ShaderCompilerPlatform, StrippingRules>`), created on the
  platform's first run, so the source is asked once per shader and platform.
- Pass layouts are keyed `(subshader, pass, stage, platform)` and read with the platform overload of `GetPassKeywords`.
- **Custom mode gets per-platform overrides** (section 5c); exclusions stay platform-independent.
- **Report:** per-platform `keptFor` (the snippets are already per platform). The log summary stays per shader with
  the totals.
- **Preview:** one line per graphics API of the active build target ("Vulkan: keeps N of M; OpenGL ES 3: …"), built
  from the same per-platform context.
- **Helper for sources:** `StrippingContext.GraphicsApisOf(target, platform)` (public, static), so tests and previews
  can build contexts without a build.

Alternative considered: a second interface (`IPlatformStrippingSource`). Rejected because the context change is
smaller and there is only one source.

## 4. Fuluma: which buffer types a feature can reach on an API

**Principle:** stripping must never keep less than the runtime can pick. So the reachable set is computed by running
the runtime's own `GpuBufferTypes.Resolve` over every capability combination the API allows, not by a second rule
table that could drift from it.

- **Capability table per `GraphicsDeviceType`** (internal, next to `GpuBufferTypes`). Each of three capabilities is
  **Never / Maybe / Always** on that API: structured buffers in vertex shaders (≥ 5), constant buffers (binding at an
  offset, ≥ 16 KB), the 64 KB window.
- **Reachable storages** = `Resolve(setting, capabilities)` for every combination of the Maybe bits (at most 8), plus
  the window sizes that combination allows.
- **Unknown or new APIs** (consoles, future enums) are Maybe everywhere, which keeps everything (fail open).

**Table, spec-guaranteed entries only** (the user's choice, section 8). "Saved" is what `Auto` strips compared with
today:

| API | Structured (≥ 5 in vertex) | Constant | 64 KB window | Auto keeps | Saved |
|---|---|---|---|---|---|
| OpenGL ES 3 (Android) | Maybe (Adreno yes, Mali no) | Maybe (the S4 reports none) | Maybe (16 KB min) | everything | nothing |
| WebGL 2 | **Never** | Always (core) | Maybe (16 KB min) | constant 16 + 64 | structured |
| OpenGL Core | Maybe (4.3+; macOS GL 4.1 has none) | Always (core since 3.1) | Maybe | constant 16 + 64 | structured |
| Vulkan | Maybe (spec minimum is 4 per stage) | Always | Maybe (16 KB min) | everything | nothing |
| Direct3D 11 | Maybe (feature level 10 hardware) | Always | **Always** (4096 rows) | structured + constant 64 | 16 KB |
| Direct3D 12 | Always (feature level 11 minimum) | Always | Always | structured | both constant |
| Metal | Always | Always | Maybe (what Unity reports is unverified) | structured | both constant |
| WebGPU | Maybe (compatibility mode) | Always | **Always** (64 KB default minimum) | everything but 16 KB | 16 KB |
| Switch, consoles | Maybe | Maybe | Maybe | everything | nothing |

- D3D11 and D3D12 share the `D3D` compiler platform before 6000.7, so there D3D12 keeps D3D11's set (structured +
  constant 64).
- Android with both Vulkan and GLES saves nothing under Auto. It saves only through the device filter list (a rule
  "OpenGL ES 3: Constant" makes GLES keep constant only) or an explicit feature value.

Read "Auto keeps" with the fallback in mind:
- Auto on Vulkan keeps the constant variants because a device with 4 vertex storage buffers falls back to them.
- `PreferStructured` keeps both types wherever structured is Maybe.
- `Constant` keeps only constant variants, on every API.

**The other Fuluma group that depends on the API is the depth input attachment** (6000.6+,
`supportsDepthAttachmentAsInputAttachment`). Which APIs report it is not measured. A row in the same table
(Never/Maybe) could strip those two variants on D3D, GL and WebGL once measured. Not part of the first step.

**The light buffer's 3.5 SubShader** (loads instead of gathers) is unreachable where every device supports target
4.5 (Metal, Vulkan). It is 6 variants: not worth a SubShader-level rule now.

## 5. Device filter list (from the backlog entry, decisions so far)

Recap of what the user decided (2026-11-27):
- A generic, optional asset in the spirit of `VulkanDeviceFilterLists`, referenced per feature next to `gpuBufferType`.
- An ordered list of rules: all set fields must match (AND), first match wins.
- Null means URP's platform rule.
- Stripping reads it.

**Proposed semantics:**
- **The list only refines `Auto`.** An explicit `PreferStructured` or `Constant` on the feature wins over the list
  (question 2).
- **A rule's value is a `GpuBufferType`.**
  - `Auto` in a rule means "the platform rule". It is useful as an exception placed before a broader rule (for example
    "Adreno 6xx: Auto" above "OpenGL ES 3: PreferStructured").
  - The value still goes through `Resolve`, so a device that lacks the type falls back as today. `Constant` on a device
    without constant buffers draws nothing, as the feature setting does.
- **Conditions** (from the backlog list):
  - graphics API mask;
  - vendor, GPU name, `graphicsDeviceVersion` and device model patterns;
  - an Android API level comparator;
  - shader level and memory comparators.
- **Where it resolves:** once per pass creation (`FulumaSpotLightRenderPass.Create`). `SystemInfo` doesn't change
  while the player runs, so the result can be cached per list.

**Stripping with a list, per compiler platform:**
- A rule **can apply** on a platform when its API mask is empty or contains one of `context.GraphicsApis`. The other
  conditions can't be decided at build time, so they count as "may match".
- Reachable values = the value of every rule that can apply, plus the feature's own rule (Auto's platform rule) unless
  an earlier rule that can apply has **only** an API mask covering every API of the platform. Such a rule catches
  every device, so nothing after it is reachable.
- Each reachable value then goes through the capability table of section 4.
- Example:
  - Android with Vulkan + GLES and the list "Mali on OpenGL ES 3: PreferStructured":
    - GLES keeps constant (Auto) plus structured (the rule).
    - Vulkan keeps what Auto keeps, because the rule's mask excludes Vulkan.
  - Without the rule, GLES keeps no structured variants.

**Generic core, shape** (runtime assembly in ShaderWorks; conditions and rules are interfaces, so new kinds plug
in later; user's request, 2026-11-28):

```csharp
public readonly struct DeviceDescription      // Current from SystemInfo; built by hand in tests
{
	GraphicsDeviceType Api; string Vendor, Renderer, Version, Model;
	int AndroidApiLevel, ShaderLevel, GraphicsMemoryMb, SystemMemoryMb;
}

public enum ConditionReach { Never, Maybe, Always }

public interface IDeviceCondition
{
	bool Matches(in DeviceDescription device);

	// Build time: can it hold on a device of one of these graphics APIs? Always only when it holds on every such
	// device (an API mask covering them all); conditions on strings or numbers say Maybe.
	ConditionReach Reach(IReadOnlyList<GraphicsDeviceType> apis);
}

public interface IDeviceRule<out TValue>
{
	IReadOnlyList<IDeviceCondition> Conditions { get; }   // all must match (AND); none = every device
	TValue Value { get; }
}
```

- **Built-in conditions:**
  - `GraphicsApiCondition` (a set of APIs).
  - `TextCondition` (a field: vendor, renderer, version or model; a pattern compiled on first use behind
    `IStringPattern`, so the syntax decision stays inside it).
  - `NumberCondition` (a field: Android API level, shader level, graphics or system memory; a comparator and a
    value).
- **Rules:**
  - A rule stores its conditions as `[SerializeReference] List<IDeviceCondition>`, so a new condition type needs no
    change to the list or the inspector's add menu (`TypeCache`).
  - Fuluma's rule is a concrete class, `GpuBufferTypeRule : IDeviceRule<GpuBufferType>`. 2022.3's `SerializeReference`
    can't hold generic instances, and serialized concrete classes avoid that.
- **The list:** `DeviceFilterList<TRule, TValue> : ScriptableObject where TRule : IDeviceRule<TValue>`.
  - It holds `[SerializeField] List<TRule>`.
  - `TryMatch(in DeviceDescription, out TValue, out int index)`: the first rule whose conditions all match.
  - `CollectReachable(apis, List<TValue>, out bool fallsThrough)`: the stripping side of section 5.
  - Editor: which rule the Editor's own GPU matches.
- Fuluma's `GpuBufferTypeFilterList : DeviceFilterList<GpuBufferTypeRule, GpuBufferType>`.

### 5b. Deny rules (design agreed with the user, 2026-11-28)

**What a deny rule does:** on a matching device the feature draws nothing. Its pass is never created, so no GPU
buffers, culling or uploads exist for it. For broken drivers and devices too weak for the effect.

**In the list:**
- **One ordered list, first match wins, as before.** A rule has an action: **Use Value** (today's rules) or **Deny**
  (no value).
- **Exceptions go above the rule they except.** Example: "Adreno (TM) 640: Use Value Auto" above "Adreno (TM)
  6[0-9][0-9]: Deny" keeps the 640 drawing.
- Unity's lists use separate allow and deny lists instead; one ordered list keeps a single reading: "which rule does
  this device hit".
- **Deny applies whatever the feature's `gpuBufferType`.** Use Value rules still only refine `Auto` (decision of
  section 8).
- With an explicit value, the first matching rule still decides (user, 2026-11-28). A matched Use Value rule means "draw, with the
  feature's own value", and stops there. Skipping value rules under explicit values would break the exception pattern
  above.

**Generic core:**
- `public enum DeviceRuleAction { UseValue, Deny }`; `IDeviceRule<TValue>` gains `DeviceRuleAction Action { get; }`.
  `Value` is ignored for Deny.
- `Match(in DeviceDescription)` returns a `DeviceFilterMatch<TValue>` (readonly struct): `Index` (−1 = no rule
  matched), `Denied`, `Value`.
- The list caches the result of `DeviceDescription.Current`, which can't change while a player runs. `OnValidate`
  clears the cache in the Editor.
- Stripping: `CollectReachable(apis, values, out fallsThrough)` leaves Deny rules out of `values`. A Deny rule whose
  conditions are only an API mask covering every API of the platform ends the walk like a catch-all value rule.
  `values` empty and `fallsThrough` false means "draws nothing on this platform".

**Fuluma, runtime:**
- `FulumaRenderFeature.Create` matches the list first. When denied:
  - It creates no pass; `AddRenderPasses` already skips a missing or uncreated pass.
  - It logs **one info line**, not a warning (the user asked for it): "[Fuluma] Fake lights are off on this device:
    rule 3 'Adreno 3xx' of <list>".
- **Public read-only state for scripts** (so a game can fall back, for example to more real lights):
  - `FulumaRenderFeature.DeniedOnThisDevice` (bool) and `DeviceRuleIndex` (int, −1 = no rule).
  - `ActiveGpuBufferType` returns `None` while denied.
- **Untouched:**
  - The light store and its components keep their CPU data and registrations. Nothing draws them, and turning the
    deny off in the Editor needs no re-registration.
  - `LinkedFakeLightSystem` keeps polling (small). A denied feature doesn't acquire a mirror, so no GPU memory.
- Inspector status boxes (`RegistrationStatus`) add "denied on this device by rule N" for renderers whose feature is
  denied.

**Editor** (user, 2026-11-28: deny applies in players only):
- A broad rule ("Intel: Deny" for weak laptops) would otherwise turn the effect off on the machine authoring it.
  Use Value rules apply in the Editor too, since they only change how data reaches the shader, not the picture.
- The list and feature inspectors say "this machine's GPU is denied by rule N in players".
- An Editor-only toggle on the list, **Apply Deny In Editor** (default off, not serialized into players), previews it.

**Stripping:**
- A Deny rule keeps no variant.
- If every Fuluma feature of a build is denied on a platform, the source reports "used, but draws nothing here" for
  that platform. Every variant of both shaders is stripped there.
- ShaderWorks today treats "no keep pattern" as "nothing in the build uses it" and keeps everything (fail open). It
  needs a distinction:
  - No source names: nothing uses it, keep everything (as today).
  - Source names with no patterns: used, draws nothing, strip everything. The report and log say why.
  - `ShaderState`'s "every variant was stripped" warning stays silent in that case.
- A shader with no variants on an API is never bound there: a denied feature doesn't touch its shaders, and
  `AssignDefaultShaders` only assigns references. To verify in a player build.

**Later, if needed:** partial downgrades (clip boxes off, a light buffer scale cap, fewer lights) would be fields of
the rule's value. Rule values are already per list type, and conditions are already pluggable, so actions can stay
the enum.

### 5c. Custom mode per platform (user's request, 2026-11-28: like Unity's build profiles)

**Shape:**
- **A default selection** (today's ticks) plus **optional per-platform overrides**, as Unity's per-platform settings
  and build profiles do.
- An override replaces the default selection as a whole (texture-importer style "Override for Android"). Per-group
  inheritance would make the grid hard to read.
- **Exclusions stay global** and apply on top, in both modes.

**Keys** (user, 2026-11-28: build target, optionally a graphics API inside it; no build profile level):
- **Build target** (`NamedBuildTarget.TargetName`: Standalone, Android, iOS, WebGL…). Exists in 2022.3.
- **Optionally a graphics API inside it** (Android > Vulkan, Android > OpenGL ES 3). The most specific match wins.
  When one compiler platform covers two overridden APIs (D3D11 and D3D12 before 6000.7), the union is kept (fail
  open).

**Storage:**
- `ShaderStrippingSettings` keeps `denied` as the default selection.
- It gains `List<CustomOverride>`: `{string target, string graphicsApi ("" = the whole target),
  List<DeniedValues> denied}`, stored by name like every other id. An override for a target or API this Editor
  doesn't know is kept and ignored, as unknown ids are today.
- `GetCustomPattern(schema)` becomes `GetCustomPattern(schema, context)`. `StrippingRules` already receives the
  per-platform context (section 3).

**GUI:**
- A tab row: **Default**, then one tab per installed build target (`BuildPipeline.IsBuildTargetSupported`). A target
  tab has the "Override for <target>" toggle and, when on, its own grid.
- Inside, an API row from the target's graphics APIs, with the same toggle.
- **Import from Automatic** fills the shown tab from what Automatic keeps for that target (and API).
- The preview shows the shown tab's counts.

## 6. Risk: a device that resolves to a stripped variant

- Unity has no runtime query for "was this variant stripped".
- With strict variant matching off (the default), a missing variant draws with Unity's nearest match. Here that is
  another buffer type's code reading unbound data: black or garbage, no error.
- Ways to get there:
  - An Always in the capability table that a real device breaks (spec-only entries make this unlikely).
  - A Custom selection, per platform since section 5c, that strips a buffer type the runtime picks there.
  - A script changing `gpuBufferType` at runtime (Automatic follows the build-time settings).
- Mitigations, in order of cost:
  1. **Only use Always where the API guarantees it.** D3D11's 64 KB and Metal's limits are spec-level. WebGL's Never
     is spec-level.
  2. **A build-time check (decided, user, 2026-11-28; built with per-platform Custom mode):**
     - For each platform and graphics API of the build, compare the buffer types the features can resolve to (the
       capability table, the device filter list) with what the stripping keeps there.
     - When a selection strips one the runtime can pick, log a warning naming the platform, the API, the buffer type
       and the feature.
     - It reuses the reachable sets of section 4 and costs nothing at runtime.
  3. **Docs:** for test builds, Unity's Strict Shader Variant Matching player setting shows the error shader and logs
     an error for a missing variant instead of drawing the nearest one.
  4. **A build manifest (not now, user, 2026-11-28; in this repository's `docs/dev/Backlog.md`):**
     - The stripping source writes, per graphics API, which storages it kept into a small asset the player loads.
     - `Resolve` then refuses a storage that wasn't kept and logs one error naming the device, instead of drawing
       garbage.
     - The manifest has to be computed before the shaders compile (in `OnPreprocessBuild`, from the same rules), so
       it can ship as a preloaded asset.

## 7. Order of work (proposed)

1. ShaderWorks: platform in the context, per-platform rules and layouts, per-platform preview and report, tests (its
   own version, 0.2.0).
2. Fuluma: capability table + reachable sets from `Resolve`; `GpuBufferTypes(feature, context)`; stripping tests per
   API (counts for D3D11, GLES, WebGL, Vulkan).
3. Device filter list core and Fuluma's list, its inspector, then stripping through it (section 5).
4. Later, low priority: overview page and inspector hint (backlog), depth input attachment row.

Per-platform Custom mode (section 5c) belongs to step 1. Its build-time check (section 6) spans steps 1 and 2.

## 8. Decisions (user, 2026-11-28)

- **Table strictness:** spec-guaranteed entries only. Always/Never only where the API guarantees it (D3D 64 KB,
  Metal, WebGL without storage buffers); everything else is Maybe. Vulkan keeps every buffer type under Auto.
- **List scope:** the device filter list only refines `Auto`. An explicit `PreferStructured` / `Constant` on the
  feature wins.
- **Core home:** a runtime assembly in ShaderWorks, beside the stripper.
- **Matching syntax:** the custom wildcard matcher of section 9 (user, 2026-11-28, after the measurement below). No
  `System.Text.RegularExpressions` in the runtime.

### Matcher measurement (2026-11-28)

Setup:
- Measured in Fuluma's dev project (Unity 6000.7.0b4); code and scripts in `docs/dev/DeviceMatching/` (README there).
- Cases: `docs/dev/DeviceMatching/Resources/DeviceMatchingCases.json`.
  - 12 devices: 15C, 11T, S4 and RTX 3060 captured, 8 representative.
  - 15 rules over vendor, GPU name, driver string and device model, each in regex and wildcard form with the devices
    it must match.
  - Both matchers give every expected match and no other, in the Editor and on both phones.
- Harness: `DeviceMatchingBenchmark` (timing with `Stopwatch.GetTimestamp`, best and median of 5; builds × 200,
  matches × 2000 passes of 180).
  - Players run it with `-fulumaMatcherBenchmark`. The Editor runs it through
    `DeviceMatchingTools.RunBenchmarkFromCommandLine`.
  - Release players come from `DeviceMatchingTools.BuildSizeVariantFromCommandLine` (IL2CPP ARM64, defines
    `FULUMA_MATCHER_WILDCARD` / `FULUMA_MATCHER_REGEX`).
- Allocations:
  - `GC.GetAllocatedBytesForCurrentThread` returns 0 under Unity's Boehm GC.
  - The Editor uses the `GC Allocated In Frame` profiler counter.
  - Players use the heap's growth with the GC disabled, which only sees whole heap blocks (8–16 KB) for single runs.

**Player size** (release, Android IL2CPP ARM64, the benchmark scene; deltas against the same build without either
matcher):

| Stripping | Matcher | libil2cpp.so | zipped | metadata | APK |
|---|---|---|---|---|---|
| Minimal (project default) | wildcard | +33 KB | +12 KB | +6 KB | +16 KB |
| Minimal | regex | +28 KB | +11 KB | +5 KB | +15 KB |
| High | wildcard | +37 KB | +14 KB | +18 KB | +22 KB |
| High | regex | **+319 KB** | **+93 KB** | +54 KB | **+117 KB** |

- The deltas include the harness (JSON loading, timing), the same in both builds.
- At Minimal, Regex is already in the player, so it costs nothing extra.
- At High, Regex adds about 280 KB of native code (about 80 KB zipped, 95 KB of APK) over the wildcard matcher.

**Speed and allocations** (wildcard / regex; phone values are the range of 3 runs):

| | Editor (Mono, i5-11400F) | 15C (Mali-G52 phone, IL2CPP) | 11T (G77 phone, IL2CPP) |
|---|---|---|---|
| First build of the 15 patterns in a process | 1.5 / 0.8 ms (JIT; the Editor already used Regex) | 1.5–1.9 / **8.6–10.8 ms** | 1.3–2.0 / **4.8–6.8 ms** |
| Its garbage | 17 KB / 69 KB | 16 KB / 107–111 KB | 16 KB / 111 KB |
| First match pass (180 matches) | 0.25 / 0.36 ms | 0.05–0.06 / 0.31–0.34 ms | 0.04–0.06 / 0.17–0.29 ms |
| Build, warm, per pattern | 2.3 / 17 µs | 8.2–8.8 / 48–50 µs | 5.0–6.5 / 17–20 µs |
| Garbage per pattern | 1.1 / 4.6 KB | 1.2–1.3 / 5.3–5.6 KB | 1.3 / 5.5–5.6 KB |
| Match, warm | 67 / 167 ns | 212 / 522 ns | 73 / 205 ns |
| Garbage per match | 0 / ~1.6 B | 0 / 1.4–1.8 B | 0 / 1.4–2.3 B |

**Reading:**
- A list is matched once per pass creation, so per-match speed doesn't matter.
- What a game pays is the first build in the process: on the 15C about 10 ms and 110 KB of garbage with regex, against
  about 2 ms and 16 KB with wildcards.
- The wildcard's first build is mostly IL2CPP's first-call setup. A parser that writes arrays directly, without
  `List<T>`, would cut its 1.2 KB per pattern.
- Every case in the file fits the wildcard syntax. Ranges of numbers belong in the number conditions anyway.

## 9. Wildcard matcher (chosen)

- Case-insensitive; compiled once when the list loads.
- `*` (any run), `?` (one character), `[0-9]` / `[a-f]` character classes, `|` between whole alternatives.
- Matched with the usual two-pointer wildcard algorithm (linear in practice, no backtracking blow-up).
- Numbers that need ranges (Adreno 6xx, Android API ≥ 29, Mali driver r38+) go through the comparator fields, not
  the pattern.

## 10. Open questions

None: deny rules (section 5b), per-platform Custom mode (section 5c) and the stripped-variant risk (section 6: a
build-time check now, the manifest in the backlog) are decided.
