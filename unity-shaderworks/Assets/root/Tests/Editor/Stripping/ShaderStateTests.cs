using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Rendering;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.TestTools;

namespace Saesentsessis.Shaders.Stripping.Tests
{
	/// <summary>
	/// The build path (<see cref="ShaderState"/>) on plain-data variants: per-platform runs, rules and layouts per
	/// platform, in-place removal, fail-open cases, warnings, report entries and the summary line.
	/// </summary>
#if UNITY_6000_5_OR_NEWER
	// Immutable: test data.
	[Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
	public class ShaderStateTests
	{
		private const ShaderCompilerPlatform Vulkan = ShaderCompilerPlatform.Vulkan;
		private const ShaderCompilerPlatform Gles = ShaderCompilerPlatform.GLES3x;
		private const string A = "_TEST_A";
		private const string B = "_TEST_B";
		private const string Soft = "_TEST_SOFT";

		private static readonly ShaderKeywordSchema Schema = StrippingTestShader.Schema;
		private static readonly SnippetInfo Vertex = new("Both", ShaderType.Vertex, 0, 0);
		private static readonly SnippetInfo Fragment = new("Both", ShaderType.Fragment, 0, 0);

		private static ShaderState State(IShaderStrippingSource source, ShaderStrippingSettings settings)
			=> new(source, settings, Schema, new StrippingContext(BuildTarget.Android, Array.Empty<RenderPipelineAsset>(), false));

		private static void Process(ShaderState state, TestVariantSet set, in SnippetInfo snippet, TestLog log)
		{
			var variants = new TestVariants(set);
			state.Process(ref variants, snippet, null, log);
		}

		/// <summary>
		/// Custom mode keeping exactly the given values of the type group (soft: both).
		/// </summary>
		private static ShaderStrippingSettings CustomKeepingType(params int[] typeValues)
		{
			var settings = new ShaderStrippingSettings { Mode = StrippingMode.Custom };
			for (var v = 0; v < StrippingTestShader.Type.Count; v++)
			{
				if (typeValues.Contains(v) == false)
					settings.DefaultSelection.Deny(Schema, 0, v);
			}

			return settings;
		}

		private static VariantBits TypePattern(int value) => Schema.WithValue(Schema.AllValues, StrippingTestShader.Type, value);

		[Test]
		public void OnePlatform_KeepsTheMatchingVariantsInOrder()
		{
			var settings = CustomKeepingType(StrippingTestShader.TypeA);
			var state = State(new ConfigurableTestSource(Schema), settings);
			var set = new TestVariantSet().Add(0, Vulkan, A).Add(1, Vulkan, B).Add(2, Vulkan, A, Soft);
			var log = new TestLog();

			Process(state, set, Fragment, log);

			CollectionAssert.AreEqual(new[] { 0, 2 }, set.Ids);
			Assert.AreEqual(3, state.Counts.Variants);
			Assert.AreEqual(2, state.Counts.Kept);
			Assert.AreEqual(0, state.Counts.Unrecognized);
			CollectionAssert.IsEmpty(log.Warnings);
		}

		[Test]
		public void TwoPlatformRuns_UseEachPlatformsRules_AndAskTheSourceOncePerPlatform()
		{
			var source = new ConfigurableTestSource(Schema);
			source.Keep(Vulkan, TypePattern(StrippingTestShader.TypeB));
			source.DrawNothing(Gles);
			var state = State(source, source.Settings);
			var log = new TestLog();

			var first = new TestVariantSet().Add(0, Vulkan, A).Add(1, Vulkan, B).Add(2, Gles, A).Add(3, Gles, B);
			Process(state, first, Fragment, log);
			var second = new TestVariantSet().Add(4, Vulkan, B).Add(5, Gles, B);
			Process(state, second, Vertex, log);

			CollectionAssert.AreEqual(new[] { 1 }, first.Ids);
			CollectionAssert.AreEqual(new[] { 4 }, second.Ids);
			Assert.AreEqual(1, source.Calls[Vulkan]);
			Assert.AreEqual(1, source.Calls[Gles]);
			CollectionAssert.IsEmpty(log.Warnings, "Nothing draws on GLES on purpose; Vulkan keeps some.");

			var entry = state.CreateReportEntry();
			Assert.AreEqual(4, entry.snippets.Count, "Two stages x two platforms.");
			var glesFragment = entry.snippets.Single(row => row.platform == "GLES3x" && row.stage == "Fragment");
			Assert.AreEqual(2, glesFragment.variants);
			Assert.AreEqual(0, glesFragment.kept);
		}

		[Test]
		public void NonContiguousPlatforms_AreSeparateRuns_SummedPerPlatform()
		{
			var state = State(new ConfigurableTestSource(Schema), CustomKeepingType(StrippingTestShader.TypeA));
			var set = new TestVariantSet().Add(0, Vulkan, A).Add(1, Gles, A).Add(2, Vulkan, B).Add(3, Vulkan, A);

			Process(state, set, Fragment, new TestLog());

			CollectionAssert.AreEqual(new[] { 0, 1, 3 }, set.Ids);
			var rows = state.CreateReportEntry().snippets;
			Assert.AreEqual(2, rows.Count);
			var vulkan = rows.Single(row => row.platform == "Vulkan");
			Assert.AreEqual(3, vulkan.variants);
			Assert.AreEqual(2, vulkan.kept);
		}

		[Test]
		public void APlatformWhoseSourceThrows_KeepsEverything_BesideOneThatStrips()
		{
			var source = new ConfigurableTestSource(Schema);
			source.Throw(Vulkan);
			source.Keep(Gles, TypePattern(StrippingTestShader.TypeA));
			var state = State(source, source.Settings);
			var log = new TestLog();
			var set = new TestVariantSet().Add(0, Vulkan, A).Add(1, Vulkan, B).Add(2, Gles, A).Add(3, Gles, B);

			// The rules log the source's exception before keeping everything.
			LogAssert.Expect(LogType.Exception, new Regex("Test source failure"));
			Process(state, set, Fragment, log);

			CollectionAssert.AreEqual(new[] { 0, 1, 2 }, set.Ids);
			Assert.AreEqual(1, log.Warnings.Count);
			StringAssert.Contains("for Vulkan", log.Warnings[0]);
			StringAssert.Contains(nameof(InvalidOperationException), log.Warnings[0]);

			var entry = state.CreateReportEntry();
			StringAssert.StartsWith("Vulkan: ", entry.keptEverythingBecause);
			Assert.IsNotEmpty(entry.platforms.Single(platform => platform.platform == "Vulkan").keptEverythingBecause);
			Assert.IsEmpty(entry.platforms.Single(platform => platform.platform == "GLES3x").keptEverythingBecause);
		}

		[Test]
		public void NothingDrawsAnywhere_StripsEverything_WithoutAWarning()
		{
			var source = new ConfigurableTestSource(Schema);
			source.DrawNothing(Vulkan);
			source.DrawNothing(Gles);
			var state = State(source, source.Settings);
			var log = new TestLog();
			var set = new TestVariantSet().Add(0, Vulkan, A).Add(1, Gles, B);

			Process(state, set, Fragment, log);

			CollectionAssert.IsEmpty(set.Ids);
			CollectionAssert.IsEmpty(log.Warnings);
			Assert.IsTrue(state.CreateReportEntry().platforms.All(platform => platform.strippedEverything));
		}

		[Test]
		public void ACustomSelectionStrippingAPlatformRun_WarnsForThatRun()
		{
			var state = State(new ConfigurableTestSource(Schema), CustomKeepingType());
			var log = new TestLog();
			var set = new TestVariantSet().Add(0, Vulkan, A).Add(1, Gles, B);

			Process(state, set, Fragment, log);

			CollectionAssert.IsEmpty(set.Ids);
			Assert.AreEqual(2, log.Warnings.Count, "One per platform run.");
			StringAssert.Contains("on Vulkan", log.Warnings[0]);
			StringAssert.Contains("on GLES3x", log.Warnings[1]);
			StringAssert.Contains("pass 'Both' (Fragment)", log.Warnings[0]);
		}

		[Test]
		public void UnrecognizedVariants_AreKeptAndCounted_EvenWhereNothingDraws()
		{
			var source = new ConfigurableTestSource(Schema);
			source.Keep(Vulkan, TypePattern(StrippingTestShader.TypeNone));
			source.DrawNothing(Gles);
			var state = State(source, source.Settings);

			// Two values of one group on: no single value of the schema describes it.
			var set = new TestVariantSet().Add(0, Vulkan, A, B).Add(1, Vulkan, A).Add(2, Gles, A, B).Add(3, Gles);
			Process(state, set, Fragment, new TestLog());

			CollectionAssert.AreEqual(new[] { 0, 2 }, set.Ids);
			Assert.AreEqual(2, state.Counts.Unrecognized);
			Assert.AreEqual(2, state.Counts.Kept);
		}

		[Test]
		public void APassWithoutTheSchemasGroups_IsKeptByAnyPattern_AndStrippedWhereNothingDraws()
		{
			var source = new ConfigurableTestSource(Schema);
			source.Keep(Vulkan, TypePattern(StrippingTestShader.TypeB));
			source.DrawNothing(Gles);
			var state = State(source, source.Settings);
			var set = new TestVariantSet { Declared = (_, _) => Array.Empty<string>() }.Add(0, Vulkan).Add(1, Gles);

			Process(state, set, Fragment, new TestLog());

			CollectionAssert.AreEqual(new[] { 0 }, set.Ids);
		}

		[Test]
		public void AnExclusion_OnlyAppliesToStagesThatDeclareEveryGroupItPicks()
		{
			var settings = new ShaderStrippingSettings { Mode = StrippingMode.Custom };
			var exclusion = settings.AddExclusion(Schema);
			exclusion.SetValue(Schema, 0, StrippingTestShader.TypeA);
			exclusion.SetValue(Schema, 1, 1);
			var state = State(new ConfigurableTestSource(Schema), settings);

			// The vertex stage doesn't declare the soft keyword.
			string[] Declared(SnippetInfo snippet, ShaderCompilerPlatform platform)
				=> snippet.Stage == ShaderType.Vertex ? new[] { A, B } : new[] { A, B, Soft };

			var vertex = new TestVariantSet { Declared = Declared }.Add(0, Vulkan, A);
			Process(state, vertex, Vertex, new TestLog());
			var fragment = new TestVariantSet { Declared = Declared }.Add(1, Vulkan, A, Soft).Add(2, Vulkan, A);
			Process(state, fragment, Fragment, new TestLog());

			CollectionAssert.AreEqual(new[] { 0 }, vertex.Ids);
			CollectionAssert.AreEqual(new[] { 2 }, fragment.Ids);
		}

		[Test]
		public void Layouts_AreReadOncePerPassStageAndPlatform_AndDifferPerPlatform()
		{
			var state = State(new ConfigurableTestSource(Schema), CustomKeepingType(StrippingTestShader.TypeB));

			// GLES doesn't declare the type group: its variants aren't judged on it.
			string[] Declared(SnippetInfo snippet, ShaderCompilerPlatform platform)
				=> platform == Gles ? new[] { Soft } : new[] { A, B, Soft };

			var first = new TestVariantSet { Declared = Declared }.Add(0, Vulkan, A).Add(1, Gles, A);
			Process(state, first, Fragment, new TestLog());
			var second = new TestVariantSet { Declared = Declared }.Add(2, Vulkan, B).Add(3, Gles, A);
			Process(state, second, Fragment, new TestLog());
			var third = new TestVariantSet { Declared = Declared }.Add(4, Vulkan, B);
			Process(state, third, Vertex, new TestLog());

			CollectionAssert.AreEqual(new[] { 1 }, first.Ids);
			CollectionAssert.AreEqual(new[] { 2, 3 }, second.Ids);
			Assert.AreEqual(2, first.Lookups.Count, "Vulkan and GLES, fragment.");
			Assert.AreEqual(0, second.Lookups.Count, "Both cached.");
			Assert.AreEqual(1, third.Lookups.Count, "A new stage.");
		}

		[Test]
		public void AKeywordLookupThatThrows_LeavesTheListUntouched()
		{
			var state = State(new ConfigurableTestSource(Schema), CustomKeepingType(StrippingTestShader.TypeA));
			var set = new TestVariantSet { ThrowOn = Gles }.Add(0, Vulkan, B).Add(1, Vulkan, A).Add(2, Gles, B);

			Assert.Throws<InvalidOperationException>(() => Process(state, set, Fragment, new TestLog()));

			CollectionAssert.AreEqual(new[] { 0, 1, 2 }, set.Ids, "Every variant is decided before the list changes.");
			Assert.AreEqual(0, state.Counts.Variants);
		}

		[Test]
		public void AnEmptySnippet_ChangesNothing()
		{
			var source = new ConfigurableTestSource(Schema);
			var state = State(source, source.Settings);
			var set = new TestVariantSet();

			Process(state, set, Fragment, new TestLog());

			Assert.AreEqual(0, state.Counts.Variants);
			CollectionAssert.IsEmpty(source.Calls);
		}

		[Test]
		public void CompilerDataVariants_TruncateAndMove_OnAListAndOnAnotherIList()
		{
			var slots = new Dictionary<PassLayout, LocalKeyword[]>();

			var list = new List<ShaderCompilerData>(new ShaderCompilerData[5]);
			var onList = new CompilerDataVariants(null, list, slots);
			onList.Move(4, 1);
			onList.Truncate(2);
			Assert.AreEqual(2, list.Count);

			var collection = new Collection<ShaderCompilerData>(new List<ShaderCompilerData>(new ShaderCompilerData[5]));
			var onCollection = new CompilerDataVariants(null, collection, slots);
			onCollection.Truncate(3);
			Assert.AreEqual(3, collection.Count, "The RemoveAt path.");
			onCollection.Truncate(3);
			Assert.AreEqual(3, collection.Count);
		}

		[Test]
		public void ReportEntry_SortsPlatformsByStableNames_AndListsUsersOnce()
		{
			var source = new ConfigurableTestSource(Schema);
			source.KeepEverywhere(TypePattern(StrippingTestShader.TypeA));
			source.DrawNothing(ShaderCompilerPlatform.D3D);
			var state = State(source, source.Settings);
			var set = new TestVariantSet().Add(0, Vulkan, A).Add(1, ShaderCompilerPlatform.D3D, A).Add(2, Gles, B);

			Process(state, set, Fragment, new TestLog());
			var entry = state.CreateReportEntry();

			CollectionAssert.AreEqual(new[] { "D3D", "GLES3x", "Vulkan" }, entry.platforms.Select(platform => platform.platform).ToArray());
			CollectionAssert.AreEqual(new[] { "feature" }, entry.keptFor);
			Assert.IsTrue(entry.platforms[0].strippedEverything);
			Assert.IsFalse(entry.platforms[1].strippedEverything);
			Assert.AreEqual(StrippingMode.Automatic.ToString(), entry.mode);
			Assert.AreEqual(3, entry.variants);
			Assert.AreEqual(1, entry.kept);
		}

		[Test]
		public void Summary_JoinsRemarksAsSentences()
		{
			var entry = new ShaderStrippingReport.ShaderEntry
			{
				shader = "Hidden/Test",
				mode = "Automatic",
				variants = 10,
				kept = 4,
				unrecognized = 2,
				keptEverythingBecause = "Vulkan: the source failed"
			};
			entry.keptFor.Add("feature");
			entry.platforms.Add(new ShaderStrippingReport.PlatformEntry { platform = "GLES3x", strippedEverything = true });

			var summary = StrippingSession.FormatSummary("Test", entry);

			Assert.AreEqual("[Shader Stripping] Test: kept 4 of 10 variants of Hidden/Test (Automatic; for feature). " +
			                "Nothing stripped on Vulkan: the source failed. " +
			                "Nothing draws with it on GLES3x, so every variant it recognized there was stripped. " +
			                "2 variants didn't fit the schema and were kept.", summary);
			StringAssert.DoesNotContain("..", summary);

			var plain = new ShaderStrippingReport.ShaderEntry { shader = "Hidden/Test", mode = "Custom", variants = 2, kept = 2 };
			Assert.AreEqual("[Shader Stripping] Test: kept 2 of 2 variants of Hidden/Test (Custom)", StrippingSession.FormatSummary("Test", plain));
		}
	}
}
