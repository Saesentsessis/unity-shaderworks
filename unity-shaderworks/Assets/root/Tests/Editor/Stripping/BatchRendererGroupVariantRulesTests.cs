using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace Saesentsessis.Shaders.Stripping.Tests
{
	/// <summary>
	/// What decides about a shader's BatchRendererGroup variants: every combination of Unity's setting, the user's choice and
	/// packages' requests.
	/// </summary>
#if UNITY_6000_5_OR_NEWER
	// Immutable: test data.
	[Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
	public class BatchRendererGroupVariantRulesTests
	{
		private const string Shader = "Test/Shader";
		private const string Package = "Test Package";
		private const string Android = "Android";

		// Without visible types: the package's are internal.
		private const int Default = (int)BatchRendererGroupVariantMode.KeepIfEntitiesGraphics;
		private const int StripAll = (int)BatchRendererGroupVariantMode.StripAll;
		private const int KeepAll = (int)BatchRendererGroupVariantMode.KeepAll;
		private const int Untouched = (int)BatchRendererGroupVariantChoice.None;
		private const int Ticked = (int)BatchRendererGroupVariantChoice.Keep;
		private const int Unticked = (int)BatchRendererGroupVariantChoice.Strip;

		private static readonly SortedDictionary<string, string> NoRequests = new();
		private static readonly SortedDictionary<string, string> Requests = new(StringComparer.Ordinal) { [Shader] = Package };

		private static BatchRendererGroupVariantRules Rules(BatchRendererGroupVariantSettings settings, int mode, bool entitiesGraphics,
			bool requested, string target = Android)
			=> new(settings, target, (BatchRendererGroupVariantMode)mode, entitiesGraphics, requested ? Requests : NoRequests);

		private static BatchRendererGroupVariantSettings Choosing(int choice, string target = BatchRendererGroupVariantSettings.AllTargets)
		{
			var settings = new BatchRendererGroupVariantSettings();
			settings.Choose(target, Shader, (BatchRendererGroupVariantChoice)choice);
			return settings;
		}

		[TestCase(Default, false, Untouched, false, false, "Unity's setting")]
		[TestCase(Default, false, Untouched, true, true, "requested by Test Package")]
		[TestCase(Default, false, Ticked, false, true, "ticked")]
		[TestCase(Default, false, Ticked, true, true, "ticked")]
		[TestCase(Default, false, Unticked, false, false, "unticked")]
		[TestCase(Default, false, Unticked, true, false, "unticked")]
		[TestCase(Default, true, Untouched, false, true, "Unity's setting")]
		[TestCase(Default, true, Untouched, true, true, "requested by Test Package")]
		[TestCase(Default, true, Ticked, false, true, "ticked")]
		[TestCase(Default, true, Ticked, true, true, "ticked")]
		[TestCase(Default, true, Unticked, false, false, "unticked")]
		[TestCase(Default, true, Unticked, true, false, "unticked")]
		[TestCase(KeepAll, false, Untouched, false, true, "Unity's setting")]
		[TestCase(KeepAll, false, Untouched, true, true, "requested by Test Package")]
		[TestCase(KeepAll, false, Ticked, false, true, "ticked")]
		[TestCase(KeepAll, false, Ticked, true, true, "ticked")]
		[TestCase(KeepAll, false, Unticked, false, false, "unticked")]
		[TestCase(KeepAll, false, Unticked, true, false, "unticked")]
		[TestCase(StripAll, false, Untouched, false, false, "Unity's setting")]
		[TestCase(StripAll, false, Untouched, true, false, "requested by Test Package, but Unity's setting is Strip All")]
		[TestCase(StripAll, false, Ticked, false, true, "ticked")]
		[TestCase(StripAll, false, Ticked, true, true, "ticked")]
		[TestCase(StripAll, false, Unticked, false, false, "unticked")]
		[TestCase(StripAll, false, Unticked, true, false, "unticked")]
		public void Of_EveryCombination(int mode, bool entitiesGraphics, int choice, bool requested, bool keep, string reason)
		{
			var decision = Rules(Choosing(choice), mode, entitiesGraphics, requested).Of(Shader);

			Assert.AreEqual(keep, decision.Keep);
			Assert.AreEqual(reason, decision.Describe());
			Assert.AreEqual(requested ? Package : null, decision.RequestedBy);
		}

		[Test]
		public void Of_StripAllWithEntitiesGraphics_StaysStripAll()
		{
			Assert.IsFalse(Rules(Choosing(Untouched), StripAll, true, false).UnityKeeps);
			Assert.IsFalse(Rules(Choosing(Untouched), StripAll, true, true).Of(Shader).Keep);
		}

		[TestCase(Ticked, Unticked)]
		[TestCase(Unticked, Ticked)]
		public void Of_TheTargetsChoice_ComesBeforeTheOneForAllTargets(int forTarget, int forAll)
		{
			var settings = Choosing(forAll);
			settings.Choose(Android, Shader, (BatchRendererGroupVariantChoice)forTarget);

			var decision = Rules(settings, Default, false, true).Of(Shader);
			Assert.AreEqual(forTarget == Ticked, decision.Keep);
			Assert.AreEqual(BatchRendererGroupVariantReason.ChosenForTarget, decision.Reason);

			decision = Rules(settings, Default, false, true, "Standalone").Of(Shader);
			Assert.AreEqual(forAll == Ticked, decision.Keep, "Another target.");
			Assert.AreEqual(BatchRendererGroupVariantReason.ChosenForAllTargets, decision.Reason);
		}

		[Test]
		public void Of_AChoiceForAnotherTarget_DoesNotCount()
		{
			var rules = Rules(Choosing(Ticked, Android), Default, false, false, "Standalone");

			Assert.IsFalse(rules.Of(Shader).Keep);
			Assert.IsEmpty(rules.NamedShaders);
			Assert.IsFalse(rules.DiffersFromUnity);
		}

		[Test]
		public void Of_ShaderNames_AreCaseSensitive()
			=> Assert.IsFalse(Rules(Choosing(Ticked), Default, false, false).Of(Shader.ToUpperInvariant()).Keep);

		// A build changes Unity's setting only if that would strip something that has to be kept.
		[TestCase(Default, false, Untouched, false, false, false)]
		[TestCase(Default, false, Unticked, false, false, false)]
		[TestCase(Default, false, Ticked, false, true, true)]
		[TestCase(Default, false, Untouched, true, true, true)]
		[TestCase(Default, true, Ticked, true, false, false)]
		[TestCase(Default, true, Unticked, false, true, false)]
		[TestCase(KeepAll, false, Ticked, true, false, false)]
		[TestCase(KeepAll, false, Unticked, false, true, false)]
		[TestCase(StripAll, false, Ticked, false, true, true)]
		[TestCase(StripAll, false, Untouched, true, false, false)]
		[TestCase(StripAll, false, Unticked, true, false, false)]
		public void DiffersFromUnity_AndNeedsSwitch(int mode, bool entitiesGraphics, int choice, bool requested, bool differs, bool needsSwitch)
		{
			var rules = Rules(Choosing(choice), mode, entitiesGraphics, requested);

			Assert.AreEqual(differs, rules.DiffersFromUnity);
			Assert.AreEqual(needsSwitch, rules.NeedsSwitch);
		}

		[Test]
		public void NamedShaders_AreChoicesAndRequests_SortedOnce()
		{
			var settings = Choosing(Ticked);
			settings.Choose(Android, Shader, BatchRendererGroupVariantChoice.Strip);
			settings.Choose(Android, "B", BatchRendererGroupVariantChoice.Keep);
			settings.Choose(BatchRendererGroupVariantSettings.AllTargets, "A", BatchRendererGroupVariantChoice.Strip);
			settings.Choose("Standalone", "C", BatchRendererGroupVariantChoice.Keep);

			CollectionAssert.AreEqual(new[] { "A", "B", Shader }, Rules(settings, Default, false, true).NamedShaders);
		}

		[Test]
		public void Of_NothingChosenOrRequested_IsUnitysAnswerForEveryShader()
		{
			var rules = Rules(new BatchRendererGroupVariantSettings(), KeepAll, false, false);

			Assert.IsTrue(rules.Of("Any").Keep);
			Assert.IsFalse(rules.DiffersFromUnity);
			Assert.IsFalse(rules.NeedsSwitch);
		}
	}
}
