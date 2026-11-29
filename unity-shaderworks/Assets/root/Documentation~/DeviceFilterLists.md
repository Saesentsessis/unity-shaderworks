# Device Filter Lists

Assembly `Saesentsessis.Rendering.Devices` (runtime) and `Saesentsessis.Rendering.Devices.Editor` (its inspector),
namespace `Saesentsessis.Rendering.Devices`

An asset that picks a value per device, or turns an effect off on it, in the spirit of Unity's Vulkan device filter
lists: an ordered list of rules, each a set of conditions on the device (graphics API, GPU vendor and name, driver
version, device model, Android API level, shader level, memory) and an action. The first rule whose conditions all
hold decides. A device no rule matches gets the owner's own default.

Use it for drivers that are broken or slow with one code path, and for devices too weak for an effect. The same list
tells variant stripping which values a build's graphics APIs can reach.

## Overview

- **A rule** has a name (for logs), an action and its conditions:
  - **Use Value:** the device gets the rule's value.
  - **Deny:** the owner turns its effect off on the device (the value is ignored).
  - **Conditions:** all must hold; a rule without conditions matches every device.
- **First match wins.** Put exceptions above the rule they except: "Adreno (TM) 640: Use Value" above "Adreno (TM)
  6[0-9][0-9]: Deny" keeps the 640 drawing.
- **Built-in conditions:**
  - `GraphicsApiCondition`: the device's API is one of a set (an empty set means every API).
  - `TextCondition`: a text field matches a wildcard pattern (below).
  - `NumberCondition`: a number field compares to a value (`=`, `≠`, `<`, `≤`, `>`, `≥`). A range takes two
    conditions in one rule.
- **Your own conditions:** a `[Serializable]` class implementing `IDeviceCondition`, with a public parameterless
  constructor. Rules hold conditions by `[SerializeReference]`, and the inspector's Add Condition menu lists every such
  class.
- **The device:** `DeviceDescription.Current` reads `SystemInfo` once per process. Build one by hand to test rules for
  devices you don't have.

### Text patterns

Case-insensitive, matching the whole string:

| Syntax | Matches |
|---|---|
| `*` | any run of characters, also none |
| `?` | one character |
| `[0-9]`, `[a-fx]` | one character of the class (ranges and single characters) |
| `a\|b` | either alternative, each a whole pattern |
| `\*` | the next character itself |

Examples: `Adreno (TM) 6[0-9][0-9]`, `Mali-G5[0-9]|Mali-G5[0-9] M[CP]*`, `*v1.r3[0-9]p*` (a Mali driver), `samsung
SM-A*`. A malformed pattern (an unclosed class, a reversed range) matches no device, and the inspector shows why.

> [!NOTE]
> Numbers with ranges (Adreno 6xx and up, Android API 29 and up) are often clearer as a `NumberCondition` on the
> device's numbers than as a text pattern. The GPU name has no number field: match it as text.

### Deny in the Editor

Deny rules apply in players only. A broad rule ("Intel: Deny" for weak laptops) would otherwise turn the effect off on
the machine authoring it. The list's inspector says whether this machine's GPU is denied, and **Apply Deny In
Editor** (stored per machine, never in the asset) previews it. Read `DeviceFilterList.DenyApplies` in your code:
always true in players, the toggle in the Editor.

## Example: a list for a setting

Declare a concrete list for your value type and give it a menu item:

```csharp
using Saesentsessis.Rendering.Devices;
using UnityEngine;

public enum GlowQuality { High, Low }

[CreateAssetMenu(menuName = "Glow/Glow Device Filter List")]
public sealed class GlowDeviceFilterList : DeviceFilterList<DeviceRule<GlowQuality>, GlowQuality>
{
}
```

Reference the list where the setting lives, and match it once when the effect starts. The device doesn't change while
the player runs, so `MatchCurrent` caches the answer:

```csharp
using Saesentsessis.Rendering.Devices;
using UnityEngine;

public sealed class Glow : MonoBehaviour
{
    [SerializeField] private GlowQuality quality = GlowQuality.High;
    [SerializeField] private GlowDeviceFilterList deviceFilter;

    private void OnEnable()
    {
        var resolved = quality;
        if (deviceFilter != null)
        {
            var match = deviceFilter.MatchCurrent();
            if (match.Denied && deviceFilter.DenyApplies)
            {
                Debug.Log($"Glow is off on this device: {deviceFilter.DescribeRule(match.Index)}.");
                enabled = false;
                return;
            }

            if (match.HasValue)
                resolved = match.Value;
        }

        // ... start the effect with `resolved`.
    }
}
```

A device that matches a Deny rule in the Editor without Apply Deny In Editor gets `match.Denied` true and
`DenyApplies` false: the effect keeps its own default there.

## Example: rules from code and tests

`DeviceRule<TValue>.Use` and `DeviceRule<TValue>.Deny` build rules; build devices by hand to check them:

```csharp
var list = ScriptableObject.CreateInstance<GlowDeviceFilterList>();
list.Rules.Add(DeviceRule<GlowQuality>.Use("Adreno 640", GlowQuality.High,
    new TextCondition(DeviceTextField.Renderer, "Adreno (TM) 640")));
list.Rules.Add(DeviceRule<GlowQuality>.Deny("Adreno 3xx and 4xx",
    new TextCondition(DeviceTextField.Renderer, "Adreno (TM) [34][0-9][0-9]")));
list.Rules.Add(DeviceRule<GlowQuality>.Use("Old Android", GlowQuality.Low,
    new GraphicsApiCondition(GraphicsDeviceType.OpenGLES3),
    new NumberCondition(DeviceNumberField.AndroidApiLevel, NumberComparison.Less, 29)));

var s4 = new DeviceDescription(GraphicsDeviceType.OpenGLES3, "Qualcomm", "Adreno (TM) 320",
    "OpenGL ES 3.0 V@127.0", "samsung SGH-M919", androidApiLevel: 29, shaderLevel: 35,
    graphicsMemoryMb: 512, systemMemoryMb: 2000);
Debug.Assert(list.Match(s4).Denied);
```

After changing a list's rules from a script at runtime, call `ClearMatchCache()`.

## Example: stripping what a build can't reach

At build time only a device's graphics API is known. `CollectReachable` walks the rules for a set of APIs (those of
one shader compiler platform, for example) and returns the values some device of them may get:

```csharp
var values = new List<GlowQuality>();
deviceFilter.CollectReachable(new[] { GraphicsDeviceType.OpenGLES3 }, values, out var fallsThrough);
if (fallsThrough)
    values.Add(ownDefault);   // some device matches no rule

// Keep the variants of every value in `values`. No values and no fall-through: every device is denied, keep none.
```

- A rule **can apply** when none of its conditions says `Never` for those APIs. Text and number conditions can't be
  decided before the device runs, so they count as "may match".
- A rule that matches **every** device of those APIs (only API conditions covering them all, or no conditions) ends
  the walk: nothing after it is reachable, and the owner's default isn't either.
- Deny rules add no value.

> [!WARNING]
> Keep every value `CollectReachable` returns. A device that resolves to a stripped variant draws with the nearest
> variant left, without an error; Unity's Strict Shader Variant Matching player setting shows such misses in test
> builds.

## Reference

### `DeviceFilterList<TRule, TValue>` (and its base `DeviceFilterList`)

| Member | Description |
|---|---|
| `Rules` | The rules, first match wins (`List<TRule>`). |
| `Match(in DeviceDescription)` | The first matching rule as a `DeviceFilterMatch<TValue>`. |
| `MatchCurrent()` | `Match` for this device, cached for the process. |
| `ClearMatchCache()` | Forgets the cached match (after changing rules at runtime; inspector edits clear it). |
| `CollectReachable(apis, values, out fallsThrough)` | Build time: the values devices of `apis` can get, and whether some may match no rule. |
| `MatchIndex(in DeviceDescription)` | The first matching rule's index, or -1. |
| `RuleCount`, `RuleNameAt(i)`, `RuleActionAt(i)` | The rules without their value type (inspectors, logs). |
| `DescribeRule(i)` | "rule 3 'Adreno 3xx' of List Name", for logs. |
| `DenyApplies` | Whether Deny rules turn effects off here: always in players, Apply Deny In Editor in the Editor. |
| `ApplyDenyInEditor` | Editor only, per machine: preview Deny rules in the Editor. |

### `DeviceFilterMatch<TValue>`

| Member | Description |
|---|---|
| `Index` | The matching rule's index; -1 when none matched. |
| `Matched` | A rule matched. |
| `Denied` | The matching rule is a Deny rule. |
| `HasValue`, `Value` | A Use Value rule matched, and its value. |
| `None` | No rule matched. |

### Rules

| Member | Description |
|---|---|
| `DeviceRule<TValue>.Use(name, value, conditions)` | A rule giving matching devices `value`. |
| `DeviceRule<TValue>.Deny(name, conditions)` | A rule denying matching devices. |
| `Name`, `Action`, `Value`, `Conditions` | The rule's parts; `Conditions` is the list it holds by `[SerializeReference]`. |
| `Matches(in DeviceDescription)`, `Reach(apis)` | Whether every condition holds; what a build can tell about them. |
| `IDeviceRule<TValue>` | What a list needs from a rule, for rule classes of your own. |
| `DeviceRuleAction` | `UseValue`, `Deny`. |

### Conditions

| Member | Description |
|---|---|
| `IDeviceCondition` | `Matches(in DeviceDescription)` and `Reach(apis)` (`ConditionReach`: `Never`, `Maybe`, `Always`). |
| `GraphicsApiCondition(apis)` | The device's API is one of `Apis` (empty: every API). The only condition a build can decide. |
| `TextCondition(field, pattern)` | `DeviceTextField`: `Vendor`, `Renderer` (the GPU name), `Version` (API and driver), `Model`. `Error` says what's wrong with a malformed pattern. |
| `NumberCondition(field, comparison, value)` | `DeviceNumberField`: `AndroidApiLevel`, `ShaderLevel`, `GraphicsMemoryMb`, `SystemMemoryMb`; `NumberComparison`: `Equal`, `NotEqual`, `Less`, `LessOrEqual`, `Greater`, `GreaterOrEqual`. |

### `DeviceDescription`

| Member | Description |
|---|---|
| `Current` | This device, read from `SystemInfo` once per process. |
| `new DeviceDescription(api, vendor, renderer, version, model, androidApiLevel, shaderLevel, graphicsMemoryMb, systemMemoryMb)` | A device built by hand. |
| `TextOf(field)`, `NumberOf(field)` | A field by its enum. |
| `AndroidApiLevelOf(operatingSystem)` | The API level in an Android `SystemInfo.operatingSystem` string ("… / API-33 (…)"); 0 when it names none. |
