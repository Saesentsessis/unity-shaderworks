# BatchRendererGroup Variants

Assembly `Saesentsessis.Shaders.Stripping.Editor` (Editor only), namespace `Saesentsessis.Shaders.Stripping`

`BatchRendererGroup` draws only with shader variants that have the keyword `DOTS_INSTANCING_ON`. Without them it draws
nothing, and a player doesn't log anything about it. Unity decides about these variants with one setting for the whole
project, **Project Settings > Graphics > BatchRendererGroup Variants**: it keeps them for every shader or for none.

ShaderWorks lets you decide **per shader**, and lets **packages ask** for the shaders they draw with.

- [Choosing shaders](#choosing-shaders)
- [What decides about a shader](#what-decides-about-a-shader)
- [For package authors](#for-package-authors)
- [In a build](#in-a-build)
- [Asset bundles](#asset-bundles)
- [BatchRendererGroup and native render passes](#batchrenderergroup-and-native-render-passes)

## Choosing shaders

Open **Project Settings > ShaderWorks > BatchRendererGroup** and turn on **Choose per Shader in Player Builds**. It is
off by default, and while it is off, ShaderWorks changes nothing about these variants.

- **Requested by Packages** lists shaders that installed packages draw with. They are kept unless you untick them.
- **Your Shaders** lists what you ticked or unticked. **Add Shader...** ticks one, **Find All** lists every shader of the
  project and its packages that has such variants.
- **`-`** takes a choice back. That is not the same as unticking: packages and Unity's setting then decide again.
- **Tabs:** choices on **Default** apply to every build target. A choice on a target's own tab comes first there, shader
  by shader.

The choices are stored in `ProjectSettings/ShaderWorks.asset`. Put it under version control with the rest of the project.

> [!TIP]
> **Packages you install can ask for BatchRendererGroup variants, and those are kept automatically.** Every kept variant
> makes the build larger and stays in memory. Look through this page before you build, and untick the shaders of parts you
> don't use. The [log line and the report](#in-a-build) show how many variants each shader costs.

## What decides about a shader

The first of these with an answer:

1. Your choice for the build's target, then your choice on the Default tab.
2. Unity's setting, if it is **Strip All**.
3. A package's request: the variants are kept.
4. Unity's setting.

| Unity's setting | Nobody chose or asked | You ticked it | Only a package asked | You unticked it |
|---|---|---|---|---|
| Keep if Entities Graphics, not installed | stripped | **kept** | **kept** | stripped |
| Keep if Entities Graphics, installed | kept | kept | kept | **stripped** |
| Keep All | kept | kept | kept | **stripped** |
| Strip All | stripped | **kept** | stripped, with a warning | stripped |

Bold: different from a build without ShaderWorks. With **Keep All** (the GPU Resident Drawer needs it), this page is the
way to drop shaders that are never drawn like that.

> [!WARNING]
> **What you untick draws nothing in a player** if a `BatchRendererGroup`, Entities Graphics or the GPU Resident Drawer
> still draws with it. The Editor always has all variants, so check a player.

## For package authors

Implement `IBatchRendererGroupVariantSource` in an Editor assembly, with a public parameterless constructor. Builds and the
settings page find it by themselves.

```csharp
using System.Collections.Generic;
using Saesentsessis.Shaders.Stripping;
using UnityEditor;

namespace Example.Crowd.Editor
{
	internal sealed class CrowdBatchRendererGroupVariants : IBatchRendererGroupVariantSource
	{
		public string DisplayName => "Example Crowd";

		public void CollectShaders(BuildTarget target, List<string> shaderNames)
		{
			// The package draws its crowd differently on the web.
			if (target != BuildTarget.WebGL)
				shaderNames.Add("Example/Crowd");
		}
	}
}
```

- **It is a request.** The user can untick the shader, and Unity's Strip All stands above it too. Your package should
  cope with that, or say in its documentation what is missing then.
- **Ask for as little as possible,** and leave out targets where you don't use it.
- **It is called for every installed build target** and about once a second while the settings page is open, so keep it
  quick and give the same answer for the same settings.
- **The setting is off by default.** If your request isn't kept because of that, each build logs a warning that names your
  package, the shader and both ways out. Mention the setting in your installation instructions.
- **The shader needs the keyword:** `#pragma multi_compile _ DOTS_INSTANCING_ON`, with `#pragma target 4.5`.

## In a build

Unity strips these variants before any script sees them, so they can only be kept by its own setting. If some have to be
kept that it would strip, ShaderWorks switches the setting to **Keep All** when the build starts, strips the variants of
every other shader before they are compiled, and puts the setting back at the end. `GraphicsSettings.asset` isn't changed on
disk. An active build profile with Graphics settings of its own is handled the same way.

After a failed or cancelled build the setting is put back as soon as the Editor responds again, and after a crash at the
next start of the Editor or the next build, if it is necessary.

Each build logs one line:

```
[Shader Stripping] BatchRendererGroup: kept 48 variants of 2 shaders (Example/Crowd: requested by Example Crowd; Game/Trees: ticked), stripped 120 of 14 others.
```

and writes `Logs/ShaderStripping/batch-renderer-group.json` with the decision, the reason and the number of variants of
every shader, and with the chosen or requested shaders that the build didn't contain (`notInBuild`). Both can be turned off on the
settings page. A build that only does what Unity's setting says, or one that reuses the last build's data, logs nothing.

Changed choices reach incremental builds, like [all stripping settings](ShaderVariantStripping.md#7-in-a-build). A
scripts-only build keeps the variants of the build before it.

Warnings:

- A package asks for variants that Unity strips, and the setting is off or Unity's is Strip All.
- Unity's setting can't be found or switched (a Unity version that keeps it elsewhere). The build then does what it says.
- A shader you don't keep has a pass where the keyword is always on. That pass keeps its variants, since nothing would be left.

## Asset bundles

> [!NOTE]
> **Asset bundles and Addressables get what Unity's setting says.** Unity strips their shaders before a script could switch
> it, so the choices on the page don't apply. If a bundle needs BatchRendererGroup variants, set Unity's setting to Keep All
> while you build it.

## BatchRendererGroup and native render passes

Keeping these variants doesn't change how URP's Render Graph merges passes into native render passes, and neither does
drawing with a `BatchRendererGroup` or the GPU Resident Drawer: it looks at targets and pass types, not at what is drawn.

The GPU Resident Drawer's option **GPU Occlusion Culling** does split them: it draws opaque objects in two steps with compute
passes in between, and each split stores and loads the camera's color and depth again. That matters most on the tile-based
GPUs of phones. (Counted with Unity 6000.7, URP 17.7, Forward+, MSAA 4x: 9 native passes without it, 12 with it.)

To get the merged passes back:

1. Leave GPU Occlusion Culling off.
2. Or set the renderer's **Depth Texture Mode** to **Force Prepass**. Only the depth prepass is split then, but all opaque
   geometry is drawn once more.
3. With a `BatchRendererGroup` of your own that culls on the GPU: record the compute pass before the first pass that draws to
   the camera, not between two of them.
