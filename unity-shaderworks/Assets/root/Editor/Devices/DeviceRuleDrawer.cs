using System;
using UnityEditor;
using UnityEngine;

namespace Saesentsessis.Rendering.Devices.Editor
{
	/// <summary>
	/// Draws a <see cref="DeviceRule"/> (and every class derived from it): name, action, the value fields (hidden for
	/// Deny), then the conditions, each with its fields and a remove button, and an Add Condition menu of every
	/// condition class (<see cref="DeviceConditionTypes"/>). A text condition's malformed pattern shows its error.
	/// </summary>
	[CustomPropertyDrawer(typeof(DeviceRule), true)]
	internal sealed class DeviceRuleDrawer : PropertyDrawer
	{
		private const string NameField = "name";
		private const string ActionField = "action";
		private const string ConditionsField = "conditions";
		private const float RemoveButtonWidth = 22f;
		private const string ApiSetTooltip = "The device's graphics API must be one of these; none ticked means any API.";

		private static readonly GUIContent ConditionsLabel = new("Conditions", "All must hold; none means every device.");
		private static readonly GUIContent AddConditionLabel = new("Add Condition");
		private static readonly GUIContent RemoveLabel = new("-", "Remove this condition.");

		private static float Line => EditorGUIUtility.singleLineHeight;

		private static float Spacing => EditorGUIUtility.standardVerticalSpacing;

		/// <summary>
		/// The header label: the rule's name, or "Rule" when it has none, then its action.
		/// </summary>
		internal static string HeaderOf(SerializedProperty rule)
		{
			var name = rule.FindPropertyRelative(NameField).stringValue;
			var action = (DeviceRuleAction)rule.FindPropertyRelative(ActionField).enumValueIndex;
			var verb = action == DeviceRuleAction.Deny ? "Deny" : "Use Value";
			return string.IsNullOrEmpty(name) ? $"Rule: {verb}" : $"{name}: {verb}";
		}

		private static bool IsDeny(SerializedProperty rule)
			=> rule.FindPropertyRelative(ActionField).enumValueIndex == (int)DeviceRuleAction.Deny;

		private static bool IsRuleBaseField(SerializedProperty child)
			=> child.name == NameField || child.name == ActionField || child.name == ConditionsField;

		private static string ConditionTitle(SerializedProperty condition)
		{
			var value = condition.managedReferenceValue;
			return value == null ? "Missing condition class" : DeviceConditionTypes.DisplayName(value.GetType());
		}

		private static string ErrorOf(SerializedProperty condition)
			=> condition.managedReferenceValue is TextCondition text ? text.Error : null;

		private static float ErrorHeight(string error)
			=> error == null ? 0f : EditorStyles.helpBox.CalcHeight(new GUIContent(error), EditorGUIUtility.currentViewWidth - 60f) + Spacing;

		private static float ConditionHeight(SerializedProperty condition)
		{
			var height = Line + Spacing;
			var end = condition.GetEndProperty();
			var child = condition.Copy();
			if (child.NextVisible(true))
			{
				while (SerializedProperty.EqualContents(child, end) == false)
				{
					height += ConditionFieldHeight(condition, child) + Spacing;
					if (child.NextVisible(false) == false)
						break;
				}
			}

			return height + ErrorHeight(ErrorOf(condition));
		}

		/// <summary>
		/// One line for a graphics API set (<see cref="GraphicsApiSetField"/>), else the field's own height.
		/// </summary>
		private static float ConditionFieldHeight(SerializedProperty condition, SerializedProperty field)
			=> GraphicsApiSetField.Handles(condition, field) ? Line : EditorGUI.GetPropertyHeight(field, true);

		public override float GetPropertyHeight(SerializedProperty property, GUIContent label)
		{
			var height = Line;
			if (property.isExpanded == false)
				return height;

			height += Spacing;
			var deny = IsDeny(property);
			var end = property.GetEndProperty();
			var child = property.Copy();
			if (child.NextVisible(true))
			{
				while (SerializedProperty.EqualContents(child, end) == false)
				{
					if (child.name != ConditionsField && (deny == false || IsRuleBaseField(child)))
						height += EditorGUI.GetPropertyHeight(child, true) + Spacing;

					if (child.NextVisible(false) == false)
						break;
				}
			}

			var conditions = property.FindPropertyRelative(ConditionsField);
			height += Line + Spacing;
			for (var i = 0; i < conditions.arraySize; i++)
				height += ConditionHeight(conditions.GetArrayElementAtIndex(i));

			return height + Line + Spacing;
		}

		public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
		{
			EditorGUI.BeginProperty(position, label, property);
			var row = new Rect(position.x, position.y, position.width, Line);
			// The list passes the rule's index as the label: "2   Adreno 3xx: Deny".
			property.isExpanded = EditorGUI.Foldout(row, property.isExpanded, $"{label.text}   {HeaderOf(property)}", true);
			if (property.isExpanded == false)
			{
				EditorGUI.EndProperty();
				return;
			}

			EditorGUI.indentLevel++;
			row.y += Line + Spacing;
			row = DrawRuleFields(row, property);
			row = DrawConditions(row, property.FindPropertyRelative(ConditionsField));
			EditorGUI.indentLevel--;
			EditorGUI.EndProperty();
		}

		/// <summary>
		/// Name, action, and (for Use Value) every other field: the value of <see cref="DeviceRule{TValue}"/> and whatever
		/// a derived rule adds.
		/// </summary>
		private static Rect DrawRuleFields(Rect row, SerializedProperty rule)
		{
			var deny = IsDeny(rule);
			var end = rule.GetEndProperty();
			var child = rule.Copy();
			if (child.NextVisible(true) == false)
				return row;

			while (SerializedProperty.EqualContents(child, end) == false)
			{
				if (child.name != ConditionsField && (deny == false || IsRuleBaseField(child)))
				{
					row.height = EditorGUI.GetPropertyHeight(child, true);
					EditorGUI.PropertyField(row, child, true);
					row.y += row.height + Spacing;
				}

				if (child.NextVisible(false) == false)
					break;
			}

			return row;
		}

		private static Rect DrawConditions(Rect row, SerializedProperty conditions)
		{
			row.height = Line;
			EditorGUI.LabelField(row, ConditionsLabel, EditorStyles.boldLabel);
			row.y += Line + Spacing;

			EditorGUI.indentLevel++;
			for (var i = 0; i < conditions.arraySize; i++)
			{
				var condition = conditions.GetArrayElementAtIndex(i);
				if (DrawCondition(ref row, condition))
				{
					conditions.DeleteArrayElementAtIndex(i);
					conditions.serializedObject.ApplyModifiedProperties();
					GUIUtility.ExitGUI();
				}
			}

			EditorGUI.indentLevel--;

			row.height = Line;
			var button = EditorGUI.IndentedRect(row);
			button.width = Mathf.Min(button.width, 140f);
			if (GUI.Button(button, AddConditionLabel, EditorStyles.miniPullDown))
				ShowAddMenu(conditions);

			row.y += Line + Spacing;
			return row;
		}

		/// <summary>
		/// One condition: a title row with the remove button, its fields, its error. Returns whether to remove it.
		/// </summary>
		private static bool DrawCondition(ref Rect row, SerializedProperty condition)
		{
			row.height = Line;
			var title = new Rect(row.x, row.y, row.width - RemoveButtonWidth - 2f, Line);
			EditorGUI.LabelField(title, ConditionTitle(condition), EditorStyles.miniBoldLabel);
			var remove = GUI.Button(new Rect(row.xMax - RemoveButtonWidth, row.y, RemoveButtonWidth, Line), RemoveLabel,
				EditorStyles.miniButton);
			row.y += Line + Spacing;

			EditorGUI.indentLevel++;
			var end = condition.GetEndProperty();
			var child = condition.Copy();
			if (child.NextVisible(true))
			{
				while (SerializedProperty.EqualContents(child, end) == false)
				{
					row.height = ConditionFieldHeight(condition, child);
					if (GraphicsApiSetField.Handles(condition, child))
						GraphicsApiSetField.Draw(row, child, new GUIContent(child.displayName, ApiSetTooltip));
					else
						EditorGUI.PropertyField(row, child, true);

					row.y += row.height + Spacing;
					if (child.NextVisible(false) == false)
						break;
				}
			}

			var error = ErrorOf(condition);
			if (error != null)
			{
				row.height = ErrorHeight(error) - Spacing;
				EditorGUI.HelpBox(EditorGUI.IndentedRect(row), error, MessageType.Error);
				row.y += row.height + Spacing;
			}

			EditorGUI.indentLevel--;
			return remove;
		}

		private static void ShowAddMenu(SerializedProperty conditions)
		{
			var menu = new GenericMenu();
			var target = conditions.Copy();
			foreach (var type in DeviceConditionTypes.All)
			{
				var conditionType = type;
				menu.AddItem(new GUIContent(DeviceConditionTypes.DisplayName(type)), false, () =>
				{
					target.serializedObject.Update();
					var index = target.arraySize;
					target.InsertArrayElementAtIndex(index);
					target.GetArrayElementAtIndex(index).managedReferenceValue = Activator.CreateInstance(conditionType);
					target.serializedObject.ApplyModifiedProperties();
				});
			}

			if (DeviceConditionTypes.All.Count == 0)
				menu.AddDisabledItem(new GUIContent("No condition classes"));

			menu.ShowAsContext();
		}
	}
}
