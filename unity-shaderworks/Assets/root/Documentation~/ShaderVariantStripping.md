# Shader Variant Stripping

Assembly `Saesentsessis.Shaders.Stripping.Editor` (Editor only), namespace `Saesentsessis.Shaders.Stripping`

A framework that lets a package strip its own shaders' variants from player builds. The package describes its shaders'
keywords as **schemas**, reports what its features use through an **`IShaderStrippingSource`**, and stores a
**`ShaderStrippingSettings`** that its users edit on a Project Settings page drawn by **`ShaderStrippingSettingsGui`**.
The stripper does the rest: it runs in every player and asset bundle build, after the render pipeline's own stripping,
and only ever touches the shaders of the schemas a source describes. There is one exception, which a project has to turn
on: [BatchRendererGroup variants](BatchRendererGroupVariants.md), chosen per shader for the whole project.

## Overview

- **Schemas.** A `ShaderKeywordSchema` names one shader and lists its keyword groups (`KeywordGroup`), each with its
  values (`KeywordValue`): one value per keyword of a `multi_compile` / `shader_feature` line, plus the value without
  a keyword for `_` entries. Schemas, groups and values have stable ids, so saved settings survive reordering and
  renames (former ids).
- **Patterns.** A `VariantBits` pattern keeps, per group, a set of values. A variant is kept when one keep pattern
  holds every one of its values; excluded combinations then strip what they match.
- **Modes.**
  - **Automatic** (default): the source reports one keep pattern per feature the build uses, plus the variants of the
    shader variant collections listed in the settings.
  - **Custom**: the user ticks the values to keep, in a default selection and optional overrides per build target and
    per graphics API inside a target.
- **Per platform.** A build makes the rules once per shader and **shader compiler platform** (Vulkan, OpenGL ES 3,
  Direct3D, Metal…). The source sees which platform and graphics APIs it is asked about, so it can keep different
  variants per API.
- **Excluded combinations** apply in both modes and on every platform.
- **Preview, logs and reports.** The settings page counts what a build would keep, per shader compiler platform,
  without building: for the active build target, or in Custom mode for the shown tab's target (and graphics API).
  Each build logs one line per shader and writes a JSON report per source.

> [!IMPORTANT]
> **It fails open.** Whenever something can't be read or trusted (a schema keyword the shader doesn't declare, a
> source that throws, a variant that doesn't fit the schema, an error while stripping a snippet), the stripper keeps
> the variants and says why in the log.
> A build never loses a variant to a mistake it can detect.

## Walkthrough: stripping a renderer feature's shader

The example package, **Glow**, has one URP renderer feature and one shader. The feature has a **Soft Edges** setting,
and the shader feeds its instances through structured buffers or constant buffer windows, picked at runtime (see
[GPU Capabilities](GpuCapabilities.md)).

### 1. The shader's keywords

```hlsl
// Hidden/Example/Glow
#pragma multi_compile_local _ _GLOW_SOFT
#pragma multi_compile_local _GLOW_STRUCTURED _GLOW_CONSTANT _GLOW_CONSTANT_LARGE
```

This shader has 2 × 3 = 6 variants per pass, stage and graphics API. The feature only needs its settings to be
readable from the Editor:

```csharp
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Example.Glow
{
	public sealed class GlowFeature : ScriptableRendererFeature
	{
		[SerializeField] private bool softEdges = true;

		public bool SoftEdges => softEdges;

		public override void Create()
		{
		}

		public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
		{
			// Enqueue the pass that draws the glow.
		}
	}
}
```

### 2. The schema

Describe every keyword group the stripper should understand, in an Editor assembly that references
`Saesentsessis.Shaders.Stripping.Editor`:

```csharp
using Saesentsessis.Shaders.Stripping;

namespace Example.Glow.Editor
{
	internal static class GlowShaderKeywords
	{
		public const int Structured = 0;
		public const int Constant = 1;
		public const int ConstantLarge = 2;

		public static readonly KeywordGroup SoftEdges = new("softEdges", "Soft Edges", new[]
		{
			KeywordValue.None("Off"),
			KeywordValue.Of("_GLOW_SOFT", "On")
		});

		public static readonly KeywordGroup Storage = new("storage", "Instance Storage", new[]
		{
			KeywordValue.Of("_GLOW_STRUCTURED", "Structured Buffers"),
			KeywordValue.Of("_GLOW_CONSTANT", "Constant Buffers (16 KB)"),
			KeywordValue.Of("_GLOW_CONSTANT_LARGE", "Constant Buffers (64 KB)")
		});

		public static readonly ShaderKeywordSchema Glow = new("glow", "Hidden/Example/Glow", "Glow",
			new[] { SoftEdges, Storage });

		public static readonly ShaderKeywordSchema[] Schemas = { Glow };
	}
}
```

- **Ids are what settings store.** Keep a schema's, group's and value's id stable. When one has to change, pass the
  old ids as former ids: `new KeywordGroup("edges", "Soft Edges", values, "softEdges")`,
  `KeywordValue.Of("_GLOW_SMOOTH", "On", "_GLOW_SOFT")`, `new ShaderKeywordSchema(..., groups, "glow")`.
- **Value order is free.** Values are stored by keyword, so inserting a value doesn't shift saved choices.
- **A group can hold up to 64 values**, and a schema up to 256 values in total (`VariantBits.Capacity`). Those
  limits are far above what shaders use (a `multi_compile` line has 2 to 6 values; 256 values allow over 10³⁸
  combinations). What a large schema makes slow is the settings page's preview (see
  [Previewing from code](#previewing-from-code)); builds only check the variants Unity hands them.
- **Unlisted keywords are left alone.** Keywords of the shader that no group lists don't take part: their variants
  are kept or stripped on the listed groups alone.

> [!WARNING]
> **Every listed keyword must exist in the shader.** If the shader doesn't declare one of the schema's keywords
> (renamed in the shader but not in the schema), the build keeps every variant of that shader and logs which keyword
> is missing.

### 3. The settings

Store a `ShaderStrippingSettings` wherever the package keeps its project settings, typically a
`ScriptableSingleton` under `ProjectSettings/`:

```csharp
using Saesentsessis.Shaders.Stripping;
using UnityEditor;
using UnityEngine;

namespace Example.Glow.Editor
{
	[FilePath("ProjectSettings/GlowSettings.asset", FilePathAttribute.Location.ProjectFolder)]
	internal sealed class GlowProjectSettings : ScriptableSingleton<GlowProjectSettings>
	{
		[SerializeField] private ShaderStrippingSettings stripping = new();

		public ShaderStrippingSettings Stripping => stripping ??= new ShaderStrippingSettings();

		public void SaveSettings() => Save(true);

		private void OnEnable()
		{
			// Editable, so Undo can record it.
			hideFlags &= ~HideFlags.NotEditable;
		}
	}
}
```

The settings are plain serializable data: mode, Automatic options, Custom selections, exclusions, and the log and
report toggles. Each build reads them.

### 4. The source

`IShaderStrippingSource` connects the schemas, the settings and the features. The stripper finds every implementation
with a public parameterless constructor and creates its own instances for each build.

```csharp
using System.Collections.Generic;
using Example.Glow;
using Saesentsessis.Shaders.Stripping;
using UnityEditor;
using UnityEditor.Rendering;
using UnityEngine.Rendering.Universal;

namespace Example.Glow.Editor
{
	internal sealed class GlowStrippingSource : IShaderStrippingSource
	{
		public string Id => "com.example.glow";

		public string DisplayName => "Glow";

		public IReadOnlyList<ShaderKeywordSchema> Schemas => GlowShaderKeywords.Schemas;

		public ShaderStrippingSettings Settings => GlowProjectSettings.instance.Stripping;

		public void CollectAutomaticPatterns(StrippingContext context, ShaderKeywordSchema schema,
			List<VariantBits> patterns, List<string> sourceNames)
		{
			if (schema != GlowShaderKeywords.Glow)
				return;

			foreach (var asset in context.PipelineAssets)
			{
				if (asset is not UniversalRenderPipelineAsset universal)
					continue;

				foreach (var renderer in RendererDataOf(universal))
				{
					if (renderer == null)
						continue;

					foreach (var feature in renderer.rendererFeatures)
					{
						if (feature is not GlowFeature glow || (glow.isActive == false && context.CountInactiveSources == false))
							continue;

						var pattern = schema.AllValues;
						pattern = schema.WithValue(pattern, GlowShaderKeywords.SoftEdges, glow.SoftEdges ? 1 : 0);
						pattern = schema.WithValues(pattern, GlowShaderKeywords.Storage, StorageValues(context));

						if (patterns.Contains(pattern) == false)
							patterns.Add(pattern);

						sourceNames.Add($"{AssetDatabase.GetAssetPath(renderer)} > {glow.name}");
					}
				}
			}
		}

		/// <summary>
		/// The storages a device of the context's graphics APIs can pick at runtime.
		/// </summary>
		private static ulong StorageValues(StrippingContext context)
		{
			var constant = (1UL << GlowShaderKeywords.Constant) | (1UL << GlowShaderKeywords.ConstantLarge);

			// WebGL 2 (OpenGL ES 3 shaders on the WebGL target) has no structured buffers; every other API may have them,
			// WebGPU on the same target included.
			var webGl2 = context.Target == BuildTarget.WebGL && context.CompilerPlatform == ShaderCompilerPlatform.GLES3x;
			return webGl2 ? constant : constant | (1UL << GlowShaderKeywords.Structured);
		}

		/// <summary>
		/// The asset's renderers: the public <c>rendererDataList</c> from Unity 6000.0, the serialized list before.
		/// </summary>
		private static ScriptableRendererData[] RendererDataOf(UniversalRenderPipelineAsset asset)
		{
#if UNITY_6000_0_OR_NEWER
			return asset.rendererDataList.ToArray();
#else
			using var serialized = new SerializedObject(asset);
			var list = serialized.FindProperty("m_RendererDataList");
			if (list == null || list.isArray == false)
				return System.Array.Empty<ScriptableRendererData>();

			var renderers = new ScriptableRendererData[list.arraySize];
			for (var i = 0; i < renderers.Length; i++)
				renderers[i] = list.GetArrayElementAtIndex(i).objectReferenceValue as ScriptableRendererData;

			return renderers;
#endif
		}
	}
}
```

- **`context.PipelineAssets`** are the render pipeline assets the build uses: those of the quality levels active for
  the target, and the Graphics settings' default one where a level has none.
- **Start from `schema.AllValues`**, then narrow each group the feature decides: `WithValue` for one value,
  `WithValues` for a set (bit *i* = value *i*), `WithKeyword` by keyword.
- **Patterns are combined per feature.** A variant is kept if one feature's pattern accepts all its values: two
  features with different settings keep their own combinations, not every mix of them.
- **`CountInactiveSources`** is the settings' **Count Inactive Features** option, for projects that turn features on
  from scripts.

> [!NOTE]
> **Fail-open rules for patterns:**
> - **No patterns and no names:** nothing in the build uses the shader, so every variant is kept.
> - **Names without patterns:** the named features use the shader but draw nothing on this platform (for example a
>   feature turned off on that graphics API), so every variant there is stripped on purpose. The log and the report
>   say so.

### 5. Per graphics API

Builds call `CollectAutomaticPatterns` once per shader and compiler platform. The context then tells the source:

| Property           | During a build                                                                                                    | Previews of a whole target |
|--------------------|-------------------------------------------------------------------------------------------------------------------|----------------------------|
| `CompilerPlatform` | The platform the variants are compiled for (`Vulkan`, `GLES3x`, `D3D`, `Metal`…).                                 | `None`                     |
| `GraphicsApis`     | The build's graphics APIs that compile for it, from the target's Player Settings (Direct3D 11 and 12 share `D3D` before Unity 6000.7). | Empty                      |
| `Target`           | The build target.                                                                                                 | The build target           |
| `TargetName`       | The target's name for per-target settings (`Standalone`, `Android`, `iPhone`, `WebGL`…).                          | The same                   |

Treat empty `GraphicsApis` as "any API". `GraphicsApiPlatforms` maps APIs to platforms
(`TryGetCompilerPlatform`, `GraphicsApisOf(target, platform)`, `TargetNameOf(target)`).

> [!NOTE]
> **OpenGL ES 3 and WebGL 2 share one compiler platform** (`GLES3x`). Only `context.Target` tells them apart. The
> WebGL target can also build WebGPU, a platform of its own.

### 6. The Project Settings page

Draw the settings with `ShaderStrippingSettingsGui` on the package's own page:

```csharp
using System.Collections.Generic;
using Saesentsessis.Shaders.Stripping;
using UnityEditor;
using UnityEngine.UIElements;

namespace Example.Glow.Editor
{
	internal sealed class GlowSettingsProvider : SettingsProvider
	{
		[SettingsProvider]
		private static SettingsProvider Create() => new GlowSettingsProvider();

		private readonly ShaderStrippingSettingsGui _strippingGui = new();
		private readonly GlowStrippingSource _source = new();

		private GlowSettingsProvider()
			: base("Project/Glow", SettingsScope.Project, new HashSet<string> { "Glow", "Shader", "Stripping" })
		{
		}

		public override void OnActivate(string searchContext, VisualElement rootElement)
		{
			Undo.undoRedoPerformed += OnUndoRedo;
			_strippingGui.MarkPreviewStale();
		}

		public override void OnDeactivate() => Undo.undoRedoPerformed -= OnUndoRedo;

		public override void OnGUI(string searchContext)
		{
			var settings = GlowProjectSettings.instance;
			if (_strippingGui.Draw(settings, settings.Stripping, _source))
				settings.SaveSettings();
		}

		private void OnUndoRedo()
		{
			GlowProjectSettings.instance.SaveSettings();
			_strippingGui.MarkPreviewStale();
			Repaint();
		}
	}
}
```

The page shows the mode, the Automatic options, the Custom selections as tabs, the excluded combinations, the log and
report toggles, and a preview. `Draw` records every change for Undo on the object passed as `owner` and returns
whether anything changed, so the caller saves.

### 7. In a build

Each build logs one line per shader:

```
[Shader Stripping] Glow: kept 12 of 24 variants of Hidden/Example/Glow (Automatic; for Assets/Settings/URP_Renderer.asset > Glow)
```

and writes `Logs/ShaderStripping/com.example.glow.json`. The report lists, per shader, the mode, the totals, each
compiler platform's graphics APIs, users and reasons, and one row per pass, stage and platform. Platforms have the
same names on every Editor version (`D3D`, `GLES3x`, `Vulkan`…), and entries are sorted, so the reports of two builds
diff cleanly.

Warnings, each logged once per build:
- a platform where every variant is kept, and why;
- a pass, stage and platform where every variant was stripped, unless nothing draws with the shader there;
- an error while stripping a snippet (its variants are then kept as they are).

**Incremental builds.** Unity reuses the last player build's data while nothing in it changed, and then strips nothing: no
line, no report, the same variants as before. Settings in `ProjectSettings/` don't count as a change for Unity, so
ShaderWorks watches them. After a change of any package's stripping settings, of a listed shader variant collection, of a
schema or of a package's version, the next player build packs its data again and strips again:

```
[Shader Stripping] The stripping settings changed since the last build: Unity packs the player's data again.
```

Compiled shaders still come from Unity's shader cache. The first build after installing ShaderWorks 0.2.2 packs its data
again too.

> [!NOTE]
> **Asset bundles are not covered.** After changing stripping settings, rebuild bundles that contain the shaders yourself
> (`BuildAssetBundleOptions.ForceRebuildAssetBundle`, or a clean Addressables build).

## Custom mode

Custom keeps every combination of the ticked values. Settings store what is **denied**, so a value a package adds
later is kept until someone unticks it.

- **Default selection:** applies to every build target and graphics API without an override.
- **Target overrides:** replace the default for one build target (`Standalone`, `Android`…).
- **Graphics API overrides:** replace the target's selection for one API inside it (`Android > Vulkan`).
- **The most specific selection applies.** When one compiler platform serves two overridden APIs (Direct3D 11 and 12
  before Unity 6000.7), the union of both selections is kept.
- **Import from Automatic** fills the shown tab with what Automatic would keep for its target (and API). It is
  disabled on a tab whose target isn't installed, or whose API this Editor doesn't map to a compiler platform.
- **Unmapped APIs.** An override for a graphics API the Editor doesn't map (an API of another Editor version) applies
  to the target's platforms that have no mapped API, together with the target's own selection.
- **Dedicated server builds** use the `Standalone` selections.

From code:

```csharp
var settings = GlowProjectSettings.instance.Stripping;
settings.Mode = StrippingMode.Custom;

// Every target: no soft edges.
settings.DefaultSelection.Deny(GlowShaderKeywords.Glow, 0, 1);

// Android: also no structured buffers on OpenGL ES 3.
var gles = settings.AddOverride("Android", "OpenGLES3");
gles.Deny(GlowShaderKeywords.Glow, 1, GlowShaderKeywords.Structured);

settings.RemoveOverride("Android", "OpenGLES3");
```

`AddOverride` starts the override as a copy of the selection it replaces. Targets are stored by
`GraphicsApiPlatforms.TargetNameOf` names and APIs by `GraphicsDeviceType` names. An override for a target or API
this Editor doesn't know is kept and never applies.

> [!WARNING]
> **Custom mode follows the ticks, not the features.** A variant the runtime needs but the selection strips is missing
> from the player. With Unity's **Strict shader variant matching** off (the default), the player draws with the
> nearest variant instead, silently. Turn it on in test builds to see the error shader and an error instead.

## Excluded combinations

An exclusion picks a value for some groups (Any for the others) and strips every variant that has all of them, in
both modes and on every platform:

```csharp
// Soft edges never with 64 KB windows.
var exclusion = settings.AddExclusion(GlowShaderKeywords.Glow);
exclusion.SetValue(GlowShaderKeywords.Glow, 0, 1);
exclusion.SetValue(GlowShaderKeywords.Glow, 1, GlowShaderKeywords.ConstantLarge);
```

An exclusion only applies to passes and stages that declare every group it picks, so a group a pass doesn't have
never makes it strip that pass. An exclusion that picks nothing, or a value that no longer exists, strips nothing.

## Shader variant collections

In Automatic mode, every variant listed in the settings' shader variant collections is kept as well: setups the
build's render pipeline assets don't show, such as pipeline assets assigned from scripts. A collection that can't be
read keeps every variant and logs why.

## Previewing from code

```csharp
var preview = StrippingPreview.Create(source, settings, settings.Mode, GlowShaderKeywords.Glow, BuildTarget.Android);
Debug.Log($"{preview.Counts.Kept} of {preview.Counts.Variants} kept, for {string.Join(", ", preview.SourceNames)}");
```

A preview counts every pass's keyword combinations against the same rules a build uses, without compiling anything
(Burst jobs, on the main thread):

- **Passes with up to 65,536 variants are enumerated**, one combination at a time: about 15–75 ns per variant
  (measured on an i5-11400F), so a few milliseconds.
- **Larger passes are counted from their patterns**, without visiting the variants: microseconds to milliseconds with
  a handful of patterns, whatever the number of variants.
- **Patterns that overlap in many ways** (dozens of features, each fixing only a few groups) can't be counted that way
  quickly; such a pass is enumerated instead, up to about 67 million variants (about 2 s). Past that, the preview
  reports the pass as too large to count (`Error`) instead of freezing the page.

`KeepEverythingReason`, `StripsEverything` and `Error` say when it isn't a plain count.

`Counts` has one variant per combination of a pass's keywords. `StageCounts` counts each stage the passes have (vertex,
fragment, then geometry, hull and domain) over the keywords that stage declares: a group declared with
`multi_compile_fragment` multiplies the fragment stage's count and not the vertex stage's, as in a build, which compiles
and strips every stage on its own. The settings page shows them as a "Per stage" line.

```csharp
foreach (var stage in preview.StageCounts)
    Debug.Log($"{stage.Stage}: {stage.Counts.Kept} of {stage.Counts.Variants} kept");
```

> [!NOTE]
> **Stage-specific keywords depend on the graphics API.** Each stage counts what Unity declares for it on the platform.
> On Direct3D a `multi_compile_fragment` group stays out of the vertex stage. On Vulkan and OpenGL ES 3 (Unity 2022.3)
> the vertex stage declares it too, so only the fragment stage's count drops there; a `multi_compile_vertex` group
> still stays out of the fragment stage. Preview one platform to see its own numbers.

> [!NOTE]
> **Previews multiply by passes and graphics APIs.** The settings page counts every pass once per graphics API of the
> active build target (an Android target with Vulkan and OpenGL ES 3 counts twice), on Layout after a change.

## Limits

- Stripping only affects player and asset bundle builds; the Editor always has every variant.
- Variants that Unity strips itself never reach the stripper. For `DOTS_INSTANCING_ON` see
  [BatchRendererGroup Variants](BatchRendererGroupVariants.md).
- A script that switches a keyword at runtime to a stripped variant gets Unity's own behaviour (the nearest variant,
  or the error shader with strict matching). Keep such variants with Custom mode, an Automatic pattern or a shader
  variant collection.
- Unity 6000.5+: the statics analyzer (UAL0010) asks for a cleanup attribute on types with static fields, such as a
  schema class. Mark immutable ones `[NoAutoStaticsCleanup]` under `#if UNITY_6000_5_OR_NEWER`.

## Reference

| Type                         | Description                                                                                                                                                                          |
|------------------------------|--------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------|
| `IShaderStrippingSource`     | What a package implements: `Id`, `DisplayName`, `Schemas`, `Settings`, `CollectAutomaticPatterns(context, schema, patterns, sourceNames)`.                                           |
| `IBatchRendererGroupVariantSource` | How a package asks for the BatchRendererGroup variants of its shaders: [BatchRendererGroup Variants](BatchRendererGroupVariants.md#for-package-authors). |
| `ShaderKeywordSchema`        | One shader's keyword groups, with id, shader name, display name and former ids; `AllValues`, `WithValue`, `WithValues`, `WithKeyword`, `FromKeywords`, `GetValues`, `TryFindKeyword`. |
| `KeywordGroup`               | One `multi_compile` / `shader_feature` line: id, display name, values (at most 64), former ids.                                                                                     |
| `KeywordValue`               | One value of a group: `Of(keyword, displayName, formerKeywords)` or `None(displayName)` for `_`.                                                                                      |
| `VariantBits`                | A 256-bit pattern: per group, the values it keeps. Built through the schema's helpers.                                                                                              |
| `StrippingContext`           | What a build uses: `Target`, `TargetName`, `PipelineAssets`, `CountInactiveSources`, `CompilerPlatform`, `GraphicsApis`; `ForPlatform`; static `GetPipelineAssets(target)`.          |
| `GraphicsApiPlatforms`       | `TryGetCompilerPlatform(api, out platform)`, `GraphicsApisOf(target, platform)`, `TargetNameOf(target)`.                                                                              |
| `ShaderStrippingSettings`    | `Mode`, `CountInactiveSources`, `Collections`, `Exclusions`, `LogSummary`, `WriteReport`, `DefaultSelection`, `CustomOverrides`, `SelectionFor`, `FindOverride`, `AddOverride`, `RemoveOverride`, `GetCustomPattern`, `AddExclusion`. |
| `CustomSelection`            | One set of ticked values: `Target`, `GraphicsApi`, `IsDefault`, `IsDenied`, `Deny`, `Keep`, `GetPattern`, `SetPattern`, `CopyFrom`.                                                    |
| `ExcludedCombination`        | Picked values per group: `GetValue`, `SetValue`, `TryGetPattern`.                                                                                                                    |
| `StrippingMode`              | `Automatic`, `Custom`.                                                                                                                                                               |
| `ShaderStrippingSettingsGui` | `Draw(owner, settings, source)` (returns whether anything changed), `MarkPreviewStale()`.                                                                                             |
| `StrippingPreview`           | `Create(source, settings, mode, schema, target)`; `Counts`, `StageCounts`, `SourceNames`, `KeptValues`, `KeepEverythingReason`, `StripsEverything`, `Error`.                           |
| `StageVariantCounts`         | `Stage`, `Counts`.                                                                                                                                                                   |
| `VariantCounts`              | `Variants`, `Kept`, `Unrecognized`.                                                                                                                                                  |
