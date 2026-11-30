using System;
using System.Collections.Generic;
using NUnit.Framework;
using Saesentsessis.Rendering.Devices.Editor;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;
#if UNITY_6000_5_OR_NEWER
using Unity.Scripting.LifecycleManagement;
#endif

namespace Saesentsessis.Rendering.Devices.Tests
{
	/// <summary>
	/// First match wins, Deny, exceptions above broader rules, the build-time walk for variant stripping
	/// (<see cref="DeviceFilterList{TRule, TValue}.CollectReachable"/>), serialization of rules and their
	/// <c>[SerializeReference]</c> conditions, the match cache, change notifications and the inspector's helpers.
	/// </summary>
#if UNITY_6000_5_OR_NEWER
	// Statics: the made-up devices and API sets (immutable).
	[NoAutoStaticsCleanup]
#endif
	public class DeviceFilterListTests
	{
		// ---------- Helpers ----------

		private static readonly DeviceDescription Adreno640 = new(GraphicsDeviceType.OpenGLES3, "Qualcomm", "Adreno (TM) 640",
			"OpenGL ES 3.2 V@0502.0", "Xiaomi M2007J20CG", 30, 50, 2048, 6000);

		private static readonly DeviceDescription Adreno618 = new(GraphicsDeviceType.OpenGLES3, "Qualcomm", "Adreno (TM) 618",
			"OpenGL ES 3.2 V@0502.0", "Xiaomi M2007J20CG", 30, 50, 2048, 6000);

		private static readonly DeviceDescription MaliVulkan = new(GraphicsDeviceType.Vulkan, "ARM", "Mali-G77 MC9",
			"Vulkan 1.1.177", "Xiaomi 21081111RG", 33, 50, 4096, 8000);

		private static readonly DeviceDescription MaliGles = new(GraphicsDeviceType.OpenGLES3, "ARM", "Mali-G52 MC2",
			"OpenGL ES 3.2 v1.r49p1", "Xiaomi 25078RA3EE", 35, 50, 1024, 3700);

		private static readonly GraphicsDeviceType[] Android = { GraphicsDeviceType.Vulkan, GraphicsDeviceType.OpenGLES3 };
		private static readonly GraphicsDeviceType[] Gles = { GraphicsDeviceType.OpenGLES3 };
		private static readonly GraphicsDeviceType[] Vulkan = { GraphicsDeviceType.Vulkan };

		private static TestFilterList List(params DeviceRule<TestValue>[] rules)
		{
			var list = ScriptableObject.CreateInstance<TestFilterList>();
			list.name = "Test List";
			list.Rules.AddRange(rules);
			return list;
		}

		private static TextCondition Renderer(string pattern) => new(DeviceTextField.Renderer, pattern);

		private static GraphicsApiCondition Api(params GraphicsDeviceType[] apis) => new(apis);

		private static List<TestValue> Reachable(TestFilterList list, GraphicsDeviceType[] apis, out bool fallsThrough)
		{
			var values = new List<TestValue>();
			list.CollectReachable(apis, values, out fallsThrough);
			return values;
		}

		// ---------- Matching ----------

		[Test]
		public void Match_FirstMatchingRuleWins()
		{
			var list = List(
				DeviceRule<TestValue>.Use("Adreno 640", TestValue.Auto, Renderer("Adreno (TM) 640")),
				DeviceRule<TestValue>.Deny("Adreno 6xx", Renderer("Adreno (TM) 6[0-9][0-9]")),
				DeviceRule<TestValue>.Use("OpenGL ES", TestValue.Constant, Api(GraphicsDeviceType.OpenGLES3)));
			try
			{
				var exception = list.Match(Adreno640);
				Assert.AreEqual(0, exception.Index, "The exception above the broad rule.");
				Assert.IsTrue(exception.HasValue);
				Assert.AreEqual(TestValue.Auto, exception.Value);

				var denied = list.Match(Adreno618);
				Assert.AreEqual(1, denied.Index);
				Assert.IsTrue(denied.Denied);
				Assert.IsFalse(denied.HasValue);
				Assert.AreEqual(default(TestValue), denied.Value, "A Deny rule has no value.");

				var gles = list.Match(MaliGles);
				Assert.AreEqual(2, gles.Index);
				Assert.AreEqual(TestValue.Constant, gles.Value);

				var none = list.Match(MaliVulkan);
				Assert.IsFalse(none.Matched);
				Assert.AreEqual(-1, none.Index);
			}
			finally
			{
				Object.DestroyImmediate(list);
			}
		}

		[Test]
		public void Match_AllConditionsMustHold_NoneMatchesEverything()
		{
			var list = List(
				DeviceRule<TestValue>.Use("Mali on Vulkan", TestValue.PreferStructured, Renderer("Mali-*"), Api(GraphicsDeviceType.Vulkan),
					new NumberCondition(DeviceNumberField.AndroidApiLevel, NumberComparison.GreaterOrEqual, 33)),
				DeviceRule<TestValue>.Use("Everything else", TestValue.Constant));
			try
			{
				Assert.AreEqual(0, list.Match(MaliVulkan).Index);
				Assert.AreEqual(1, list.Match(MaliGles).Index, "Wrong API.");
				Assert.AreEqual(1, list.Match(Adreno640).Index, "Wrong renderer.");
			}
			finally
			{
				Object.DestroyImmediate(list);
			}
		}

		[Test]
		public void Match_NullConditionsAndRules_NeverMatch()
		{
			var rule = DeviceRule<TestValue>.Use("Missing class", TestValue.Constant);
			rule.Conditions.Add(null);
			var list = List(rule, null, DeviceRule<TestValue>.Use("Fallback", TestValue.Auto));
			try
			{
				Assert.AreEqual(2, list.Match(MaliGles).Index);
				Assert.AreEqual(string.Empty, list.RuleNameAt(1));

				var values = Reachable(list, Gles, out var fallsThrough);
				CollectionAssert.AreEqual(new[] { TestValue.Auto }, values, "The null condition can't be reached.");
				Assert.IsFalse(fallsThrough, "The unconditional rule ends the walk.");
			}
			finally
			{
				Object.DestroyImmediate(list);
			}
		}

		[Test]
		public void MatchCurrent_IsCachedUntilCleared()
		{
			var list = List(DeviceRule<TestValue>.Use("Everything", TestValue.Constant));
			try
			{
				Assert.AreEqual(0, list.MatchCurrent().Index);
				list.Rules.Clear();
				Assert.AreEqual(0, list.MatchCurrent().Index, "Cached.");
				list.ClearMatchCache();
				Assert.AreEqual(-1, list.MatchCurrent().Index);
			}
			finally
			{
				Object.DestroyImmediate(list);
			}
		}

		// ---------- Build time ----------

		// The design's example: Android with Vulkan and OpenGL ES, and the rule "Mali on OpenGL ES 3: PreferStructured".
		[Test]
		public void CollectReachable_KeepsWhatEachApiCanHit()
		{
			var list = List(DeviceRule<TestValue>.Use("Mali on OpenGL ES", TestValue.PreferStructured, Renderer("Mali-*"),
				Api(GraphicsDeviceType.OpenGLES3)));
			try
			{
				CollectionAssert.AreEqual(new[] { TestValue.PreferStructured }, Reachable(list, Gles, out var fallsThrough));
				Assert.IsTrue(fallsThrough, "A non-Mali device keeps the owner's default.");

				CollectionAssert.IsEmpty(Reachable(list, Vulkan, out fallsThrough), "The API excludes Vulkan.");
				Assert.IsTrue(fallsThrough);

				CollectionAssert.AreEqual(new[] { TestValue.PreferStructured }, Reachable(list, Android, out fallsThrough));
				Assert.IsTrue(fallsThrough);
			}
			finally
			{
				Object.DestroyImmediate(list);
			}
		}

		[Test]
		public void CollectReachable_StopsAtARuleThatCatchesEveryDevice()
		{
			var list = List(
				DeviceRule<TestValue>.Use("Adreno", TestValue.Auto, Renderer("Adreno*")),
				DeviceRule<TestValue>.Use("OpenGL ES", TestValue.Constant, Api(GraphicsDeviceType.OpenGLES3)),
				DeviceRule<TestValue>.Use("After", TestValue.PreferStructured));
			try
			{
				CollectionAssert.AreEqual(new[] { TestValue.Auto, TestValue.Constant }, Reachable(list, Gles, out var fallsThrough));
				Assert.IsFalse(fallsThrough, "Every OpenGL ES device hits rule 1 at the latest.");

				CollectionAssert.AreEqual(new[] { TestValue.Auto, TestValue.PreferStructured }, Reachable(list, Vulkan, out fallsThrough));
				Assert.IsFalse(fallsThrough, "The unconditional last rule.");

				CollectionAssert.AreEqual(new[] { TestValue.Auto, TestValue.Constant, TestValue.PreferStructured },
					Reachable(list, Android, out fallsThrough), "Rule 1 only catches the OpenGL ES half.");
				Assert.IsFalse(fallsThrough);
			}
			finally
			{
				Object.DestroyImmediate(list);
			}
		}

		[Test]
		public void CollectReachable_DenyRulesKeepNothing()
		{
			var list = List(
				DeviceRule<TestValue>.Deny("Adreno 3xx", Renderer("Adreno (TM) 3[0-9][0-9]")),
				DeviceRule<TestValue>.Deny("No OpenGL ES", Api(GraphicsDeviceType.OpenGLES3)));
			try
			{
				CollectionAssert.IsEmpty(Reachable(list, Gles, out var fallsThrough));
				Assert.IsFalse(fallsThrough, "Every OpenGL ES device is denied: nothing draws there.");

				CollectionAssert.IsEmpty(Reachable(list, Vulkan, out fallsThrough));
				Assert.IsTrue(fallsThrough, "Vulkan keeps the owner's default.");
			}
			finally
			{
				Object.DestroyImmediate(list);
			}
		}

		[Test]
		public void CollectReachable_ListsEachValueOnce()
		{
			var list = List(
				DeviceRule<TestValue>.Use("A", TestValue.Constant, Renderer("A*")),
				DeviceRule<TestValue>.Use("B", TestValue.Constant, Renderer("B*")));
			try
			{
				CollectionAssert.AreEqual(new[] { TestValue.Constant }, Reachable(list, Android, out _));
			}
			finally
			{
				Object.DestroyImmediate(list);
			}
		}

		// ---------- Serialization and Editor ----------

		// Instantiate copies through Unity's serializer: the generic rule list, the values and every condition class held
		// by [SerializeReference] must survive it.
		[Test]
		public void Rules_SurviveSerialization()
		{
			var list = List(
				DeviceRule<TestValue>.Use("Mali on Vulkan", TestValue.PreferStructured, Renderer("Mali-*"), Api(GraphicsDeviceType.Vulkan),
					new NumberCondition(DeviceNumberField.AndroidApiLevel, NumberComparison.GreaterOrEqual, 33)),
				DeviceRule<TestValue>.Deny("Adreno 3xx", Renderer("Adreno (TM) 3[0-9][0-9]")));
			var copy = Object.Instantiate(list);
			try
			{
				Assert.AreEqual(2, copy.RuleCount);
				var first = copy.Rules[0];
				Assert.AreEqual("Mali on Vulkan", first.Name);
				Assert.AreEqual(DeviceRuleAction.UseValue, first.Action);
				Assert.AreEqual(TestValue.PreferStructured, first.Value);
				Assert.AreEqual(3, first.Conditions.Count);
				Assert.IsInstanceOf<TextCondition>(first.Conditions[0]);
				Assert.AreEqual("Mali-*", ((TextCondition)first.Conditions[0]).Pattern);
				CollectionAssert.AreEqual(new[] { GraphicsDeviceType.Vulkan }, ((GraphicsApiCondition)first.Conditions[1]).Apis);
				Assert.AreEqual(33, ((NumberCondition)first.Conditions[2]).Value);
				Assert.AreEqual(DeviceRuleAction.Deny, copy.RuleActionAt(1));

				Assert.AreEqual(0, copy.Match(MaliVulkan).Index);
				Assert.AreNotSame(list.Rules[0].Conditions[0], first.Conditions[0], "A copy, not shared references.");
			}
			finally
			{
				Object.DestroyImmediate(copy);
				Object.DestroyImmediate(list);
			}
		}

		[Test]
		public void SerializedRule_ExposesItsFieldsToTheInspector()
		{
			var list = List(DeviceRule<TestValue>.Use("Mali", TestValue.Constant, Renderer("Mali-*")));
			try
			{
				using var serialized = new SerializedObject(list);
				var rule = serialized.FindProperty("rules").GetArrayElementAtIndex(0);
				Assert.IsNotNull(rule.FindPropertyRelative("value"));
				var condition = rule.FindPropertyRelative("conditions").GetArrayElementAtIndex(0);
				Assert.IsInstanceOf<TextCondition>(condition.managedReferenceValue);
				Assert.AreEqual("Mali: Use Value", DeviceRuleDrawer.HeaderOf(rule));
			}
			finally
			{
				Object.DestroyImmediate(list);
			}
		}

		[Test]
		public void ApiSet_IsOneRowThatTogglesApis()
		{
			var list = List(DeviceRule<TestValue>.Use("APIs", TestValue.Constant, Api(GraphicsDeviceType.Direct3D12)));
			try
			{
				using var serialized = new SerializedObject(list);
				var condition = serialized.FindProperty("rules").GetArrayElementAtIndex(0).FindPropertyRelative("conditions")
					.GetArrayElementAtIndex(0);
				var apis = condition.FindPropertyRelative(GraphicsApiSetField.FieldName);
				Assert.IsTrue(GraphicsApiSetField.Handles(condition, apis));
				Assert.AreEqual("Direct3D12", GraphicsApiSetField.Summary(apis));

				GraphicsApiSetField.Toggle(apis, GraphicsDeviceType.Vulkan);
				Assert.AreEqual("Direct3D12, Vulkan", GraphicsApiSetField.Summary(apis));
				GraphicsApiSetField.Toggle(apis, GraphicsDeviceType.Direct3D12);
				serialized.ApplyModifiedPropertiesWithoutUndo();
				CollectionAssert.AreEqual(new[] { GraphicsDeviceType.Vulkan }, ((GraphicsApiCondition)list.Rules[0].Conditions[0]).Apis);

				GraphicsApiSetField.Toggle(apis, GraphicsDeviceType.Vulkan);
				Assert.AreEqual(GraphicsApiSetField.AnyApiText, GraphicsApiSetField.Summary(apis));

				var name = condition.FindPropertyRelative(GraphicsApiSetField.FieldName).Copy();
				var number = List(DeviceRule<TestValue>.Use("N", TestValue.Auto, new NumberCondition()));
				try
				{
					using var numberObject = new SerializedObject(number);
					var numberCondition = numberObject.FindProperty("rules").GetArrayElementAtIndex(0)
						.FindPropertyRelative("conditions").GetArrayElementAtIndex(0);
					Assert.IsFalse(GraphicsApiSetField.Handles(numberCondition, numberCondition.FindPropertyRelative("value")));
					Assert.IsTrue(GraphicsApiSetField.Handles(condition, name));
				}
				finally
				{
					Object.DestroyImmediate(number);
				}
			}
			finally
			{
				Object.DestroyImmediate(list);
			}
		}

		[Test]
		public void ApiSet_OffersOnlyCurrentApis()
		{
			var apis = GraphicsApiSetField.SelectableApis;
			CollectionAssert.Contains(apis, GraphicsDeviceType.Vulkan);
			CollectionAssert.Contains(apis, GraphicsDeviceType.OpenGLES3);
			CollectionAssert.DoesNotContain(apis, GraphicsDeviceType.Null);
			foreach (var api in apis)
			{
				var field = typeof(GraphicsDeviceType).GetField(api.ToString());
				Assert.IsFalse(field != null && field.IsDefined(typeof(System.ObsoleteAttribute), false), api.ToString());
			}
		}

		[Test]
		public void ConditionMenu_OffersTheBuiltInConditions()
		{
			CollectionAssert.IsSubsetOf(new[] { typeof(GraphicsApiCondition), typeof(NumberCondition), typeof(TextCondition) },
				DeviceConditionTypes.All);
			Assert.AreEqual("Graphics API", DeviceConditionTypes.DisplayName(typeof(GraphicsApiCondition)));
			Assert.AreEqual("Text", DeviceConditionTypes.DisplayName(typeof(TextCondition)));
			Assert.IsFalse(DeviceConditionTypes.IsOffered(typeof(IDeviceCondition)));
		}

		[Test]
		public void Inspector_DescribesWhatThisDeviceHits()
		{
			var list = List(DeviceRule<TestValue>.Deny("Adreno 3xx", Renderer("Adreno (TM) 3[0-9][0-9]")),
				DeviceRule<TestValue>.Use("Mali", TestValue.Constant, Renderer("Mali-*")));
			var adreno320 = new DeviceDescription(GraphicsDeviceType.OpenGLES3, "Qualcomm", "Adreno (TM) 320", "OpenGL ES 3.0",
				"samsung SGH-M919", 29, 35, 512, 2000);
			try
			{
				Assert.IsFalse(list.ApplyDenyInEditor, "Off by default.");
				StringAssert.Contains("is denied by rule 0 'Adreno 3xx' of Test List in players",
					DeviceFilterListEditor.DescribeMatch(list, adreno320, out var type));
				Assert.AreEqual(MessageType.Warning, type);
				Assert.IsFalse(list.DenyApplies, "Deny applies in players only.");

				list.ApplyDenyInEditor = true;
				Assert.IsTrue(list.DenyApplies);
				StringAssert.Contains("here too", DeviceFilterListEditor.DescribeMatch(list, adreno320, out _));

				StringAssert.Contains("matches rule 1 'Mali'", DeviceFilterListEditor.DescribeMatch(list, MaliGles, out type));
				Assert.AreEqual(MessageType.Info, type);
				StringAssert.Contains("matches no rule", DeviceFilterListEditor.DescribeMatch(list, Adreno640, out _));
			}
			finally
			{
				Object.DestroyImmediate(list);
			}
		}

		// ---------- Audit follow-ups ----------

		[Test]
		public void DefaultMatch_IsNotAMatch()
		{
			var match = default(DeviceFilterMatch<TestValue>);
			Assert.IsFalse(match.Matched);
			Assert.IsFalse(match.HasValue);
			Assert.IsFalse(match.Denied);
			Assert.AreEqual(-1, match.Index);
			Assert.AreEqual(-1, DeviceFilterMatch<TestValue>.None.Index);

			var first = new DeviceFilterMatch<TestValue>(0, false, TestValue.Constant);
			Assert.IsTrue(first.HasValue);
			Assert.AreEqual(0, first.Index);
			Assert.AreEqual(TestValue.Constant, first.Value);
		}

		[Test]
		public void IsDeniedHere_NeedsADenyThatApplies()
		{
			var list = List(DeviceRule<TestValue>.Deny("Mali", Renderer("Mali-*")));
			try
			{
				var match = list.Match(MaliGles);
				Assert.IsTrue(match.Denied);
				Assert.IsFalse(list.IsDeniedHere(match), "Deny rules apply in players only.");
				list.ApplyDenyInEditor = true;
				Assert.IsTrue(list.IsDeniedHere(match));
				Assert.IsFalse(list.IsDeniedHere(list.Match(Adreno640)), "No rule matched.");
			}
			finally
			{
				Object.DestroyImmediate(list);
			}
		}

		// Lists made in memory keep the toggle in a field: another list starts off, and nothing is written to the user's
		// preferences or the project's settings.
		[Test]
		public void ApplyDenyInEditor_InMemory_IsPerListAndRaisesChanged()
		{
			var first = List();
			var second = List();
			try
			{
				var changes = 0;
				first.Changed += _ => changes++;
				first.ApplyDenyInEditor = true;
				first.ApplyDenyInEditor = true;
				Assert.AreEqual(1, changes, "Raised once, for the change.");
				Assert.IsTrue(first.DenyApplies);
				Assert.IsFalse(second.ApplyDenyInEditor);
			}
			finally
			{
				Object.DestroyImmediate(first);
				Object.DestroyImmediate(second);
			}
		}

		[Test]
		public void ClearMatchCache_RaisesChanged()
		{
			var list = List(DeviceRule<TestValue>.Use("Everything", TestValue.Constant));
			try
			{
				DeviceFilterList changed = null;
				list.Changed += source => changed = source;
				list.ClearMatchCache();
				Assert.AreSame(list, changed);
			}
			finally
			{
				Object.DestroyImmediate(list);
			}
		}

		// An inspector edit applies through a SerializedObject, which calls OnValidate: the cached match follows the edit.
		[Test]
		public void InspectorEdit_ClearsTheCachedMatch()
		{
			var list = List(DeviceRule<TestValue>.Use("Everything", TestValue.Constant));
			try
			{
				Assert.AreEqual(TestValue.Constant, list.MatchCurrent().Value);
				var changes = 0;
				list.Changed += _ => changes++;

				using var serialized = new SerializedObject(list);
				serialized.FindProperty("rules").GetArrayElementAtIndex(0).FindPropertyRelative("value").intValue =
					(int)TestValue.PreferStructured;
				serialized.ApplyModifiedProperties();

				Assert.AreEqual(TestValue.PreferStructured, list.MatchCurrent().Value);
				Assert.Greater(changes, 0);
			}
			finally
			{
				Object.DestroyImmediate(list);
			}
		}

		[Test]
		public void CollectReachable_AnyApi_TreatsApiConditionsAsMaybe()
		{
			var list = List(
				DeviceRule<TestValue>.Use("OpenGL ES", TestValue.Constant, Api(GraphicsDeviceType.OpenGLES3)),
				DeviceRule<TestValue>.Use("Everything", TestValue.PreferStructured));
			try
			{
				foreach (var apis in new[] { null, new GraphicsDeviceType[0] })
				{
					CollectionAssert.AreEqual(new[] { TestValue.Constant, TestValue.PreferStructured },
						Reachable(list, apis, out var fallsThrough));
					Assert.IsFalse(fallsThrough, "The unconditional rule ends the walk.");
				}
			}
			finally
			{
				Object.DestroyImmediate(list);
			}
		}

		[Test]
		public void CollectReachable_MalformedPattern_IsNeverReachable()
		{
			var list = List(DeviceRule<TestValue>.Use("Broken", TestValue.Constant, Renderer("Mali-G[5")));
			try
			{
				CollectionAssert.IsEmpty(Reachable(list, Gles, out var fallsThrough));
				Assert.IsTrue(fallsThrough);
			}
			finally
			{
				Object.DestroyImmediate(list);
			}
		}

		[Test]
		public void CollectReachable_AppendsToValues()
		{
			var list = List(
				DeviceRule<TestValue>.Use("A", TestValue.Constant, Renderer("A*")),
				DeviceRule<TestValue>.Use("B", TestValue.PreferStructured, Renderer("B*")));
			try
			{
				var values = new List<TestValue> { TestValue.Constant };
				list.CollectReachable(Gles, values, out _);
				CollectionAssert.AreEqual(new[] { TestValue.Constant, TestValue.PreferStructured }, values,
					"Appended, each value once, also against what the list already held.");
				Assert.Throws<ArgumentNullException>(() => list.CollectReachable(Gles, null, out _));
			}
			finally
			{
				Object.DestroyImmediate(list);
			}
		}

		// A stored action outside the enum (a hand-edited asset, a value added later) gives a value at runtime; the build
		// must keep that value's variants too.
		[Test]
		public void UnknownAction_AgreesBetweenMatchAndCollectReachable()
		{
			var rule = DeviceRule<TestValue>.Use("Odd", TestValue.Constant, Renderer("Mali-*"));
			rule.Action = (DeviceRuleAction)2;
			var list = List(rule);
			try
			{
				Assert.IsTrue(list.Match(MaliGles).HasValue);
				CollectionAssert.AreEqual(new[] { TestValue.Constant }, Reachable(list, Gles, out _));
			}
			finally
			{
				Object.DestroyImmediate(list);
			}
		}

		[Test]
		public void CollectErrors_ReportsMalformedPatternsAndMissingClasses()
		{
			var broken = DeviceRule<TestValue>.Use("Broken", TestValue.Constant, Renderer("Mali-G[5"));
			broken.Conditions.Add(null);
			var list = List(DeviceRule<TestValue>.Use("Fine", TestValue.Auto, Renderer("Mali-*")), broken);
			try
			{
				var errors = new List<string>();
				Assert.IsTrue(list.CollectErrors(errors));
				Assert.AreEqual(2, errors.Count, string.Join("\n", errors));
				StringAssert.Contains("rule 1 'Broken'", errors[0]);
				StringAssert.Contains("condition 1", errors[1]);

				errors.Clear();
				list.Rules.RemoveAt(1);
				Assert.IsFalse(list.CollectErrors(errors));
			}
			finally
			{
				Object.DestroyImmediate(list);
			}
		}

		[Test]
		public void NullConditionArrays_AreAccepted()
		{
			Assert.AreEqual(0, DeviceRule<TestValue>.Use("x", TestValue.Auto, null).Conditions.Count);
			Assert.AreEqual(0, DeviceRule<TestValue>.Deny("x", null).Conditions.Count);
			Assert.AreEqual(0, new GraphicsApiCondition(null).Apis.Count);
		}

		// Unity's default add copies the last rule, [SerializeReference] conditions included; the inspector's add starts a
		// clean rule instead.
		[Test]
		public void AddingARule_InTheInspector_StartsEmpty()
		{
			var list = List(DeviceRule<TestValue>.Deny("Mali", Renderer("Mali-*")));
			try
			{
				using var serialized = new SerializedObject(list);
				DeviceFilterListEditor.AddRule(serialized.FindProperty("rules"));
				serialized.ApplyModifiedPropertiesWithoutUndo();

				Assert.AreEqual(2, list.RuleCount);
				Assert.AreEqual(string.Empty, list.Rules[1].Name);
				Assert.AreEqual(DeviceRuleAction.UseValue, list.Rules[1].Action);
				Assert.AreEqual(0, list.Rules[1].Conditions.Count);
				Assert.AreEqual(1, list.Rules[0].Conditions.Count, "The rule above keeps its condition.");
				Assert.AreEqual("Mali-*", ((TextCondition)list.Rules[0].Conditions[0]).Pattern);
			}
			finally
			{
				Object.DestroyImmediate(list);
			}
		}

		[Test]
		public void RemovingACondition_RemovesExactlyThatOne()
		{
			var list = List(DeviceRule<TestValue>.Use("Three", TestValue.Constant, Renderer("A*"), Api(GraphicsDeviceType.Vulkan),
				new NumberCondition()));
			try
			{
				using var serialized = new SerializedObject(list);
				var conditions = serialized.FindProperty("rules").GetArrayElementAtIndex(0).FindPropertyRelative("conditions");
				conditions.DeleteArrayElementAtIndex(1);
				serialized.ApplyModifiedPropertiesWithoutUndo();

				var left = list.Rules[0].Conditions;
				Assert.AreEqual(2, left.Count);
				Assert.IsInstanceOf<TextCondition>(left[0]);
				Assert.IsInstanceOf<NumberCondition>(left[1]);
			}
			finally
			{
				Object.DestroyImmediate(list);
			}
		}

		// The drawer's height follows what it draws: collapsed is one line, a Deny rule hides the value, a message adds a box.
		[Test]
		public void RuleDrawer_HeightFollowsWhatItDraws()
		{
			var list = List(
				DeviceRule<TestValue>.Use("Use", TestValue.Constant, Renderer("Mali-*")),
				DeviceRule<TestValue>.Deny("Deny", Renderer("Mali-*")),
				DeviceRule<TestValue>.Use("Broken", TestValue.Constant, Renderer("Mali-G[5")));
			try
			{
				using var serialized = new SerializedObject(list);
				var rules = serialized.FindProperty("rules");
				var drawer = new DeviceRuleDrawer();
				var use = rules.GetArrayElementAtIndex(0);
				var deny = rules.GetArrayElementAtIndex(1);
				var broken = rules.GetArrayElementAtIndex(2);

				use.isExpanded = false;
				Assert.AreEqual(EditorGUIUtility.singleLineHeight, drawer.GetPropertyHeight(use, GUIContent.none));

				use.isExpanded = deny.isExpanded = broken.isExpanded = true;
				var useHeight = drawer.GetPropertyHeight(use, GUIContent.none);
				Assert.Less(drawer.GetPropertyHeight(deny, GUIContent.none), useHeight, "The value is hidden for Deny.");
				Assert.Greater(drawer.GetPropertyHeight(broken, GUIContent.none), useHeight, "The error box.");

				var condition = broken.FindPropertyRelative("conditions").GetArrayElementAtIndex(0);
				Assert.IsNotNull(DeviceRuleDrawer.MessageOf(condition, out var type));
				Assert.AreEqual(MessageType.Error, type);
			}
			finally
			{
				Object.DestroyImmediate(list);
			}
		}

		[Test]
		public void ApiSet_MenuKeepsStoredApisItDoesNotOffer()
		{
			var list = List(DeviceRule<TestValue>.Use("APIs", TestValue.Constant,
				Api((GraphicsDeviceType)9999, GraphicsDeviceType.Vulkan, GraphicsDeviceType.Vulkan)));
			try
			{
				using var serialized = new SerializedObject(list);
				var apis = serialized.FindProperty("rules").GetArrayElementAtIndex(0).FindPropertyRelative("conditions")
					.GetArrayElementAtIndex(0).FindPropertyRelative(GraphicsApiSetField.FieldName);

				CollectionAssert.Contains(GraphicsApiSetField.MenuApis(apis), (GraphicsDeviceType)9999);
				GraphicsApiSetField.Toggle(apis, GraphicsDeviceType.Vulkan);
				Assert.IsFalse(GraphicsApiSetField.Contains(apis, GraphicsDeviceType.Vulkan), "Every copy removed.");
				GraphicsApiSetField.Toggle(apis, (GraphicsDeviceType)9999);
				Assert.AreEqual(0, apis.arraySize);
			}
			finally
			{
				Object.DestroyImmediate(list);
			}
		}
	}
}
