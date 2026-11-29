using UnityEngine;

namespace Saesentsessis.Rendering.Devices
{
	/// <summary>
	/// What every device filter list offers without its value type: its rules' names and actions, the rule a device
	/// hits, and whether Deny rules apply here. Derive lists from <see cref="DeviceFilterList{TRule, TValue}"/>; this base
	/// lets one inspector serve them all.
	/// </summary>
	public abstract class DeviceFilterList : ScriptableObject
	{
#if UNITY_EDITOR
		private const string ApplyDenyInEditorKey = "Saesentsessis.Rendering.Devices.ApplyDenyInEditor.";
#endif

		public abstract int RuleCount { get; }

		/// <summary>
		/// Whether a matched Deny rule turns its owner's effect off in this process: always in players; in the Editor only
		/// with <see cref="ApplyDenyInEditor"/>, so a broad rule ("Intel: Deny") doesn't turn the effect off on the
		/// machine authoring it.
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
		/// Editor only, stored per machine (not in the asset, so never in players): apply this list's Deny rules in the
		/// Editor too, to preview them. Off by default.
		/// </summary>
		public bool ApplyDenyInEditor
		{
			get => UnityEditor.EditorPrefs.GetBool(ApplyDenyInEditorPrefsKey, false);
			set
			{
				if (value == ApplyDenyInEditor)
					return;

				UnityEditor.EditorPrefs.SetBool(ApplyDenyInEditorPrefsKey, value);
				ClearMatchCache();
			}
		}

		/// <summary>
		/// Per asset; a list made in memory (tests) gets a key per object.
		/// </summary>
		private string ApplyDenyInEditorPrefsKey
		{
			get
			{
				var path = UnityEditor.AssetDatabase.GetAssetPath(this);
				var id = string.IsNullOrEmpty(path) ? "object" + ObjectId : UnityEditor.AssetDatabase.AssetPathToGUID(path);
				return ApplyDenyInEditorKey + id;
			}
		}

		/// <summary>
		/// This object's id as text: its <c>EntityId</c> from 6000.3 on (<c>GetInstanceID</c> is obsolete there, an error
		/// from 6000.7), its instance id before.
		/// </summary>
		private string ObjectId
		{
			get
			{
#if UNITY_6000_3_OR_NEWER
				return GetEntityId().ToString();
#else
				return GetInstanceID().ToString();
#endif
			}
		}
#endif

		/// <summary>
		/// The name of the rule at <paramref name="index"/> (may be empty).
		/// </summary>
		public abstract string RuleNameAt(int index);

		public abstract DeviceRuleAction RuleActionAt(int index);

		/// <summary>
		/// The index of the first rule <paramref name="device"/> matches; -1 when none does.
		/// </summary>
		public abstract int MatchIndex(in DeviceDescription device);

		/// <summary>
		/// Forgets the cached match of this device; call it after changing the rules from a script.
		/// </summary>
		public abstract void ClearMatchCache();

		/// <summary>
		/// "rule 3 'Adreno 3xx' of List Name": how logs name the rule at <paramref name="index"/>.
		/// </summary>
		public string DescribeRule(int index)
		{
			var ruleName = RuleNameAt(index);
			return string.IsNullOrEmpty(ruleName) ? $"rule {index} of {name}" : $"rule {index} '{ruleName}' of {name}";
		}

		protected virtual void OnValidate() => ClearMatchCache();
	}
}
