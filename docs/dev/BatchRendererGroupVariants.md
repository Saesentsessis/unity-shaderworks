# BatchRendererGroup variants per shader: why it works the way it does

What users and package authors need is in `Documentation~/BatchRendererGroupVariants.md`. This page keeps the measurements and decisions behind it (2027-01-01).

## The problem

- `BatchRendererGroup` draws only with variants that have `DOTS_INSTANCING_ON`. Without them it draws nothing, and a player doesn't say so (measured, Unity 6000.7).
- Unity decides with one project-wide setting, `m_BrgStripping` in `GraphicsSettings.asset`: 0 `KeepIfEntitiesGraphics` (default), 1 `StripAll`, 2 `KeepAll`.
- It strips in its built-in step, before `IPreprocessShaders`. A script never sees the variants that are gone.

## Ways tried

| Way | Result |
|---|---|
| In `OnProcessShader`, copy an entry, enable the keyword and add it | The build succeeds, but ordinary renderers with the shader turn black. Apparently the copy shares its keyword set with the original. `shaderRequirements` can't be changed either |
| Keep All only during the build, and strip the other shaders in `OnProcessShader` | Works. Nothing is compiled that isn't kept |

## What the switch has to cope with

Measured with Windows players on 2022.3.62f3, 6000.0.85f2, 6000.3.31f1 and 6000.7.1f1, the same on all four unless noted:

- **Unity saves changed project settings at the start of a build.** A switched value therefore lands in `GraphicsSettings.asset`, and the restored one doesn't get written by itself. So the loaded object is changed and its dirty flag cleared (`EditorUtility.ClearDirty`): the build uses the loaded value, and the file is never written.
- **Unity then doesn't notice the switch** and reuses the player data of a build without it. `StrippingKey` covers that: everything that decides is in it, with Unity's setting from before the switch. Without the quiet way, Unity notices by itself.
- **Incremental builds stay incremental:** the second and third build in a row reuse the data.
- **Failed builds** have no callback after them. `EditorApplication.delayCall` comes once the Editor updates again, and `EditorApplication.quitting` covers command-line builds that exit right away.
- **Build profiles** (6000.3 and 6000.7; not in 6000.0): with Graphics settings of its own, the active profile's value is the one a build uses, in both directions. They are a sub-asset with the same property name, so they are found without reflection. `EditorGraphicsSettings.batchRendererGroupShaderStrippingMode` (missing in 2022.3) gives the value in use, and the switch checks against it.
- `AssetDatabase.SaveAssetIfDirty` does nothing for project settings; only `SaveAssets` writes them.

The record in `Library/ShaderWorks/BatchRendererGroupStripping.json` covers what is left: another script saves the settings during the build, and then the Editor crashes.

## Checked

- **Drawing** (`BatchRendererGroup` cloths in Direct3D 12 players, 2022.3, 6000.3, 6000.7): a package's request alone gives the same picture as ordinary drawing; Keep All with the shader unticked draws nothing, and everything else looks the same.
- **Editor killed during a build** whose switched setting another script had saved (6000.7): put back at the next start, and by a command-line build that came first. Failed command-line build with an immediate exit: nothing left behind.
- **Build profile** on Strip All, project on the default (6000.7): the profile's value is switched and put back, both files unchanged.

## Decisions (user, 2027-01-01)

1. A settings page of its own, not a part of `ShaderStrippingSettingsGui`: that one is drawn per package and edits the package's settings, while this choice is about the whole project.
2. Unity on Strip All: a ticked shader is kept, a package's request alone is not, and the build warns.
3. `IBatchRendererGroupVariantSource` apart from `IShaderStrippingSource`: a package can need one without the other, and a new member would break existing sources. Names say "BatchRendererGroup", never "instancing", which reads like Unity's ordinary GPU instancing.
4. Requested shaders are kept without a click once the setting is on. The docs have a tip about larger builds.
5. The setting is off by default, since it changes a project setting during builds and strips shaders of others. Off, nothing changes but a warning if a package's request isn't met.

Only choices are stored, never results, so that packages added later and changes of Unity's setting take effect by themselves.

## Left out

- **Asset bundles.** Unity has stripped a bundle's first shader before any callback comes. A public scope for build scripts (`using (...KeepForBuild(target))`) would be possible.
- **Graphics APIs.** Choices are per build target only.
