using UnityEditor;
using UnityEditorInternal;
using UnityEngine;

namespace Saesentsessis.Rendering.Devices.Editor
{
	/// <summary>
	/// The inspector of every <see cref="DeviceFilterList"/>: the rules as a reorderable list (order decides: first match
	/// wins), each drawn by <see cref="DeviceRuleDrawer"/>, then which rule this machine's GPU hits and the Apply Deny In
	/// Editor toggle.
	/// </summary>
	[CustomEditor(typeof(DeviceFilterList), true)]
	internal sealed class DeviceFilterListEditor : UnityEditor.Editor
	{
		private const string RulesField = "rules";

		private static readonly GUIContent RulesLabel = new("Rules", "First match wins: put exceptions above the rule they except.");
		private static readonly GUIContent ApplyDenyLabel = new("Apply Deny In Editor",
			"Deny rules only apply in players, so a broad rule doesn't turn the effect off on the machine authoring it. " +
			"Tick to preview them here (stored per machine, never in the asset).");

		/// <summary>
		/// What this machine's GPU hits, in words: the rule and its action, and whether a Deny applies here.
		/// </summary>
		internal static string DescribeMatch(DeviceFilterList list, in DeviceDescription device, out MessageType type)
		{
			var index = list.MatchIndex(device);
			var gpu = $"This machine's GPU ({device.Renderer}, {device.Api})";
			if (index < 0)
			{
				type = MessageType.Info;
				return $"{gpu} matches no rule: the owner's default applies.";
			}

			if (list.RuleActionAt(index) == DeviceRuleAction.UseValue)
			{
				type = MessageType.Info;
				return $"{gpu} matches {list.DescribeRule(index)}: it gets the rule's value.";
			}

			type = MessageType.Warning;
			return list.DenyApplies
				? $"{gpu} is denied by {list.DescribeRule(index)}, here too (Apply Deny In Editor)."
				: $"{gpu} is denied by {list.DescribeRule(index)} in players.";
		}

		private ReorderableList _rules;

		public override void OnInspectorGUI()
		{
			serializedObject.Update();
			DrawPropertiesExcluding(serializedObject, "m_Script", RulesField);
			RulesList().DoLayoutList();
			serializedObject.ApplyModifiedProperties();

			var list = (DeviceFilterList)target;
			EditorGUILayout.Space();
			EditorGUILayout.HelpBox(DescribeMatch(list, DeviceDescription.Current, out var type), type);
			EditorGUI.BeginChangeCheck();
			var apply = EditorGUILayout.Toggle(ApplyDenyLabel, list.ApplyDenyInEditor);
			if (EditorGUI.EndChangeCheck())
				list.ApplyDenyInEditor = apply;
		}

		private ReorderableList RulesList()
		{
			if (_rules != null && _rules.serializedProperty.serializedObject == serializedObject)
				return _rules;

			var rules = serializedObject.FindProperty(RulesField);
			_rules = new ReorderableList(serializedObject, rules, true, true, true, true)
			{
				drawHeaderCallback = rect => EditorGUI.LabelField(rect, RulesLabel),
				elementHeightCallback = index =>
					EditorGUI.GetPropertyHeight(rules.GetArrayElementAtIndex(index), true) + EditorGUIUtility.standardVerticalSpacing,
				drawElementCallback = (rect, index, _, _) =>
				{
					var rule = rules.GetArrayElementAtIndex(index);
					rect.xMin += 10f;
					rect.y += 1f;
					rect.height = EditorGUI.GetPropertyHeight(rule, true);
					EditorGUI.PropertyField(rect, rule, new GUIContent($"{index}"), true);
				}
			};

			return _rules;
		}
	}
}
