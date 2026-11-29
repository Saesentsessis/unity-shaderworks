using System.Collections.Generic;
using NUnit.Framework;
using Saesentsessis.Rendering.Devices.Editor;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Saesentsessis.Rendering.Devices.Tests
{
	/// <summary>
	/// First match wins, Deny, exceptions above broader rules, the build-time walk for variant stripping
	/// (<see cref="DeviceFilterList{TRule, TValue}.CollectReachable"/>), serialization of rules and their
	/// <c>[SerializeReference]</c> conditions, the match cache and the inspector's helpers.
	/// </summary>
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
			Assert.AreEqual("Graphics Api", DeviceConditionTypes.DisplayName(typeof(GraphicsApiCondition)));
			Assert.IsFalse(DeviceConditionTypes.IsOffered(typeof(IDeviceCondition)));
		}

		[Test]
		public void Inspector_DescribesWhatThisDeviceHits()
		{
			var list = List(DeviceRule<TestValue>.Deny("Adreno 3xx", Renderer("Adreno (TM) 3[0-9][0-9]")),
				DeviceRule<TestValue>.Use("Mali", TestValue.Constant, Renderer("Mali-*")));
			var adreno320 = new DeviceDescription(GraphicsDeviceType.OpenGLES3, "Qualcomm", "Adreno (TM) 320", "OpenGL ES 3.0",
				"samsung SGH-M919", 29, 35, 512, 2000);
			var applied = list.ApplyDenyInEditor;
			try
			{
				list.ApplyDenyInEditor = false;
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
				list.ApplyDenyInEditor = applied;
				Object.DestroyImmediate(list);
			}
		}
	}
}
