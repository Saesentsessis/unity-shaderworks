using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
#if UNITY_6000_5_OR_NEWER
using Unity.Scripting.LifecycleManagement;
#endif

namespace Saesentsessis.Rendering.Devices.Editor
{
	/// <summary>
	/// A <see cref="GraphicsApiCondition"/>'s API set as one dropdown row ("Direct3D12, Vulkan", or "Any graphics API"
	/// when empty) whose menu ticks APIs on and off, instead of Unity's nested list with its own header and buttons.
	/// </summary>
#if UNITY_6000_5_OR_NEWER
	// Statics: the selectable APIs, read once from the enum (immutable).
	[NoAutoStaticsCleanup]
#endif
	internal static class GraphicsApiSetField
	{
		/// <summary>
		/// The serialized name of <see cref="GraphicsApiCondition"/>'s set.
		/// </summary>
		public const string FieldName = "apis";

		public const string AnyApiText = "Any graphics API";

		private static GraphicsDeviceType[] s_selectable;

		/// <summary>
		/// Every <see cref="GraphicsDeviceType"/> a device can run, in declaration order: obsolete values (Direct3D 9,
		/// OpenGL ES 2…) and <c>Null</c> (no graphics device) left out.
		/// </summary>
		public static IReadOnlyList<GraphicsDeviceType> SelectableApis
		{
			get
			{
				if (s_selectable != null)
					return s_selectable;

				var apis = new List<GraphicsDeviceType>();
				foreach (var member in typeof(GraphicsDeviceType).GetFields(BindingFlags.Public | BindingFlags.Static))
				{
					var api = (GraphicsDeviceType)member.GetValue(null);
					if (api != GraphicsDeviceType.Null && member.IsDefined(typeof(ObsoleteAttribute), false) == false
					                                   && apis.Contains(api) == false)
						apis.Add(api);
				}

				return s_selectable = apis.ToArray();
			}
		}

		/// <summary>
		/// Whether <paramref name="property"/> is a graphics API condition's set (drawn as one row here).
		/// </summary>
		public static bool Handles(SerializedProperty condition, SerializedProperty property)
			=> property.name == FieldName && property.isArray && condition.managedReferenceValue is GraphicsApiCondition;

		/// <summary>
		/// The set's APIs joined with ", ", or <see cref="AnyApiText"/> when empty.
		/// </summary>
		public static string Summary(SerializedProperty apis)
		{
			if (apis.arraySize == 0)
				return AnyApiText;

			var names = new string[apis.arraySize];
			for (var i = 0; i < names.Length; i++)
				names[i] = ((GraphicsDeviceType)apis.GetArrayElementAtIndex(i).intValue).ToString();

			return string.Join(", ", names);
		}

		public static bool Contains(SerializedProperty apis, GraphicsDeviceType api) => IndexOf(apis, api) >= 0;

		/// <summary>
		/// Adds <paramref name="api"/> to the set, or removes it (every copy) when it's there. Doesn't apply the change.
		/// </summary>
		public static void Toggle(SerializedProperty apis, GraphicsDeviceType api)
		{
			if (IndexOf(apis, api) >= 0)
			{
				for (var index = IndexOf(apis, api); index >= 0; index = IndexOf(apis, api))
					apis.DeleteArrayElementAtIndex(index);

				return;
			}

			apis.InsertArrayElementAtIndex(apis.arraySize);
			apis.GetArrayElementAtIndex(apis.arraySize - 1).intValue = (int)api;
		}

		/// <summary>
		/// The menu's APIs: <see cref="SelectableApis"/>, then the ones the set holds that aren't among them (an API this
		/// Editor marks obsolete, or doesn't know), so they can be unticked too.
		/// </summary>
		public static List<GraphicsDeviceType> MenuApis(SerializedProperty apis)
		{
			var menu = new List<GraphicsDeviceType>(SelectableApis);
			for (var i = 0; i < apis.arraySize; i++)
			{
				var api = (GraphicsDeviceType)apis.GetArrayElementAtIndex(i).intValue;
				if (menu.Contains(api) == false)
					menu.Add(api);
			}

			return menu;
		}

		public static void Draw(Rect row, SerializedProperty apis, GUIContent label)
		{
			label = EditorGUI.BeginProperty(row, label, apis);
			var field = EditorGUI.PrefixLabel(row, label);
			if (EditorGUI.DropdownButton(field, new GUIContent(Summary(apis)), FocusType.Keyboard))
				ShowMenu(field, apis.Copy());

			EditorGUI.EndProperty();
		}

		private static int IndexOf(SerializedProperty apis, GraphicsDeviceType api)
		{
			for (var i = 0; i < apis.arraySize; i++)
			{
				if (apis.GetArrayElementAtIndex(i).intValue == (int)api)
					return i;
			}

			return -1;
		}

		private static void ShowMenu(Rect field, SerializedProperty apis)
		{
			var menu = new GenericMenu();
			menu.AddItem(new GUIContent(AnyApiText), apis.arraySize == 0, () =>
			{
				apis.serializedObject.Update();
				apis.ClearArray();
				apis.serializedObject.ApplyModifiedProperties();
			});
			menu.AddSeparator(string.Empty);

			foreach (var api in MenuApis(apis))
			{
				var selected = api;
				menu.AddItem(new GUIContent(api.ToString()), Contains(apis, api), () =>
				{
					apis.serializedObject.Update();
					Toggle(apis, selected);
					apis.serializedObject.ApplyModifiedProperties();
				});
			}

			menu.DropDown(field);
		}
	}
}
