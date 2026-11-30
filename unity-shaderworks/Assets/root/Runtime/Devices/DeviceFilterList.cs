using System;
using System.Collections.Generic;
using UnityEngine;

namespace Saesentsessis.Rendering.Devices
{
	/// <summary>
	/// What every device filter list offers without its value type: its rules' names and actions, the rule a device
	/// hits, whether Deny rules apply here, a change notification and a check of the rules. Derive lists from
	/// <see cref="DeviceFilterList{TRule, TValue}"/>; this base lets one inspector serve them all.
	/// </summary>
	public abstract class DeviceFilterList : ScriptableObject
	{
#if UNITY_EDITOR
		private const string ApplyDenyInEditorKey = "Saesentsessis.Rendering.Devices.ApplyDenyInEditor.";

		/// <summary>
		/// Editor only: the cached Apply Deny In Editor state (read once from the project's user settings for an asset).
		/// </summary>
		[NonSerialized] private bool _applyDenyInEditor;

		[NonSerialized] private bool _applyDenyInEditorLoaded;
#endif

		/// <summary>
		/// Raised after the rules or <see cref="ApplyDenyInEditor"/> change: inspector edits (<c>OnValidate</c>),
		/// <see cref="ClearMatchCache"/> and the toggle. An owner that resolved the list once can resolve it again.
		/// </summary>
		public event Action<DeviceFilterList> Changed;

		public abstract int RuleCount { get; }

		/// <summary>
		/// Whether a matched Deny rule turns its owner's effect off in this process: always in players; in the Editor only
		/// with <see cref="ApplyDenyInEditor"/>, so a broad rule ("Intel: Deny") doesn't turn the effect off on the
		/// machine authoring it. Cheap to read: the Editor state is cached.
		/// </summary>
		public bool DenyApplies
		{
			get
			{
#if UNITY_EDITOR
				return ApplyDenyInEditor;
#else
				return true;
#endif
			}
		}

#if UNITY_EDITOR
		/// <summary>
		/// Editor only: apply this list's Deny rules in the Editor too, to preview them. Off by default. Never in the asset
		/// (so never in players): an asset keeps it in the project's user settings (<c>UserSettings/</c>, per machine and
		/// project), a list made in memory only for its lifetime.
		/// </summary>
		public bool ApplyDenyInEditor
		{
			get
			{
				if (_applyDenyInEditorLoaded == false)
				{
					var key = ApplyDenyInEditorSettingsKey;
					_applyDenyInEditor = key != null && UnityEditor.EditorUserSettings.GetConfigValue(key) == "1";
					_applyDenyInEditorLoaded = true;
				}

				return _applyDenyInEditor;
			}
			set
			{
				if (value == ApplyDenyInEditor)
					return;

				_applyDenyInEditor = value;
				var key = ApplyDenyInEditorSettingsKey;
				if (key != null)
					UnityEditor.EditorUserSettings.SetConfigValue(key, value ? "1" : string.Empty);

				Changed?.Invoke(this);
			}
		}

		/// <summary>
		/// The user settings key of an asset (by GUID); null for a list made in memory.
		/// </summary>
		private string ApplyDenyInEditorSettingsKey
		{
			get
			{
				var path = UnityEditor.AssetDatabase.GetAssetPath(this);
				return string.IsNullOrEmpty(path) ? null : ApplyDenyInEditorKey + UnityEditor.AssetDatabase.AssetPathToGUID(path);
			}
		}
#endif

		/// <summary>
		/// The name of the rule at <paramref name="index"/> (may be empty).
		/// </summary>
		public abstract string RuleNameAt(int index);

		public abstract DeviceRuleAction RuleActionAt(int index);

		/// <summary>
		/// The index (0-based) of the first rule <paramref name="device"/> matches; -1 when none does.
		/// </summary>
		public abstract int MatchIndex(in DeviceDescription device);

		/// <summary>
		/// Adds a line to <paramref name="errors"/> for every rule that can't work as written: a malformed text pattern
		/// (it matches no device) or a condition whose class no longer exists. Returns whether it added any.
		/// </summary>
		public abstract bool CollectErrors(List<string> errors);

		/// <summary>
		/// Forgets the cached match of this device and raises <see cref="Changed"/>; call it after changing the rules from
		/// a script.
		/// </summary>
		public void ClearMatchCache()
		{
			ResetMatchCache();
			Changed?.Invoke(this);
		}

		/// <summary>
		/// "rule 3 'Adreno 3xx' of List Name": how logs name the rule at <paramref name="index"/> (0-based).
		/// </summary>
		public string DescribeRule(int index)
		{
			var ruleName = RuleNameAt(index);
			return string.IsNullOrEmpty(ruleName) ? $"rule {index} of {name}" : $"rule {index} '{ruleName}' of {name}";
		}

		/// <summary>
		/// Clears the cached match after inspector edits. A list that declares its own <c>OnValidate</c> must override this
		/// one and call <c>base.OnValidate()</c>.
		/// </summary>
		protected virtual void OnValidate() => ClearMatchCache();

		/// <summary>
		/// Forgets the cached match of this device.
		/// </summary>
		protected abstract void ResetMatchCache();
	}
}
