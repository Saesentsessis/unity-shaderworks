using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Saesentsessis.Shaders.Stripping.Tests
{
	/// <summary>
	/// What the settings page lists, and with which reason.
	/// </summary>
	public class BatchRendererGroupVariantPageTests
	{
		private const string All = BatchRendererGroupVariantSettings.AllTargets;
		private const string Android = "Android";
		private const string ShaderDirectory = "Assets/ShaderWorksPageTest";
		private const BatchRendererGroupVariantChoice Keep = BatchRendererGroupVariantChoice.Keep;
		private const BatchRendererGroupVariantChoice Strip = BatchRendererGroupVariantChoice.Strip;

		private readonly BatchRendererGroupVariantSettings _settings = new();
		private readonly SortedDictionary<string, string> _requests = new(StringComparer.Ordinal);

		private BatchRendererGroupVariantPage Refresh(string target, string[] found = null,
			BatchRendererGroupVariantMode mode = BatchRendererGroupVariantMode.KeepIfEntitiesGraphics, string missing = null)
		{
			var page = new BatchRendererGroupVariantPage(name => name != missing);
			page.Refresh(_settings, target, mode, false, _requests, found ?? Array.Empty<string>());
			return page;
		}

		private static string Describe(List<BatchRendererGroupVariantRow> rows)
			=> string.Join("\n", rows.Select(row => $"[{(row.Keep ? "x" : " ")}] {row.ShaderName} | {row.Reason}{(row.IsChosenHere ? " | -" : "")}{(row.IsMissing ? " | missing" : "")}"));

		[OneTimeSetUp]
		public void OneTimeSetUp() => BatchRendererGroupTestShaders.Create(ShaderDirectory);

		[OneTimeTearDown]
		public void OneTimeTearDown() => AssetDatabase.DeleteAsset(ShaderDirectory);

		[SetUp]
		public void SetUp()
		{
			_requests.Clear();
			foreach (var selection in _settings.Selections.ToArray())
			{
				foreach (var name in selection.Kept.Concat(selection.Stripped).ToArray())
					_settings.Choose(selection.Target, name, BatchRendererGroupVariantChoice.None);
			}
		}

		[Test]
		public void Refresh_TheDefaultTab_SaysWhereEveryAnswerComesFrom()
		{
			_requests.Add("Cloth", "XPBD");
			_requests.Add("Rope", "XPBD");
			_settings.Choose(All, "Rope", Strip);
			_settings.Choose(All, "Crowd", Keep);

			var page = Refresh(All, new[] { "Cloth", "Crowd", "Lit" });

			Assert.AreEqual("[x] Cloth | requested by XPBD\n[ ] Rope | unticked, requested by XPBD | -", Describe(page.Requested));
			Assert.AreEqual("[x] Crowd | ticked | -", Describe(page.Chosen));
			Assert.AreEqual("[ ] Lit | Unity's setting", Describe(page.Others));
			Assert.IsFalse(page.UnityKeeps);
		}

		[Test]
		public void Refresh_ATargetsTab_ShowsTheDefaultsChoicesWithoutTakingThemBackThere()
		{
			_settings.Choose(All, "A", Keep);
			_settings.Choose(All, "B", Keep);
			_settings.Choose(Android, "B", Strip);

			Assert.AreEqual("[x] A | ticked on the Default tab\n[ ] B | unticked for this target | -", Describe(Refresh(Android).Chosen));
			Assert.AreEqual("[x] A | ticked | -\n[x] B | ticked | -", Describe(Refresh(All).Chosen));
		}

		[Test]
		public void Refresh_StripAll_ShowsRefusedRequestsUnticked()
		{
			_requests.Add("Cloth", "XPBD");

			Assert.AreEqual("[ ] Cloth | requested by XPBD, but Unity's setting is Strip All",
				Describe(Refresh(All, mode: BatchRendererGroupVariantMode.StripAll).Requested));
		}

		[Test]
		public void Refresh_KeepAll_ShowsTheRestTicked()
		{
			var page = Refresh(All, new[] { "Lit" }, BatchRendererGroupVariantMode.KeepAll);

			Assert.IsTrue(page.UnityKeeps);
			Assert.AreEqual("[x] Lit | Unity's setting", Describe(page.Others));
		}

		[Test]
		public void Refresh_AMissingShader_StaysListed()
		{
			_settings.Choose(All, "Gone", Keep);

			Assert.AreEqual("[x] Gone | not in this project | - | missing", Describe(Refresh(All, missing: "Gone").Chosen));
		}

		[Test]
		public void Refresh_Again_ReplacesTheRows()
		{
			var page = Refresh(All, new[] { "Lit" });
			page.Refresh(_settings, All, BatchRendererGroupVariantMode.KeepAll, false, _requests, Array.Empty<string>());

			Assert.IsEmpty(page.Others);
		}

		[Test]
		public void HasVariants_OnlyWithTheKeyword()
		{
			Assert.IsTrue(BatchRendererGroupVariantPage.HasVariants(Shader.Find(BatchRendererGroupTestShaders.Kept)));
			Assert.IsTrue(BatchRendererGroupVariantPage.HasVariants(Shader.Find(BatchRendererGroupTestShaders.Always)));
			Assert.IsFalse(BatchRendererGroupVariantPage.HasVariants(Shader.Find(StrippingTestShader.Name)));
			Assert.IsFalse(BatchRendererGroupVariantPage.HasVariants(null));
		}

		[Test]
		public void FindShaders_FindsThoseOfPackages_Sorted()
		{
			var progress = new List<float>();
			var names = BatchRendererGroupVariantPage.FindShaders(value =>
			{
				progress.Add(value);
				return false;
			});

			CollectionAssert.IsSubsetOf(new[] { BatchRendererGroupTestShaders.Kept, BatchRendererGroupTestShaders.Other, BatchRendererGroupTestShaders.Always }, names);
			CollectionAssert.DoesNotContain(names, StrippingTestShader.Name);
			CollectionAssert.AreEqual(names.OrderBy(name => name, StringComparer.Ordinal), names);
			Assert.IsNotEmpty(progress);
			Assert.That(progress, Is.Ordered);
			Assert.That(progress, Is.All.InRange(0f, 1f));
			Assert.IsEmpty(BatchRendererGroupVariantPage.FindShaders(_ => true), "Cancelled at once.");
		}

		[Test]
		public void Add_TicksOnlyShadersWithTheKeyword()
		{
			var gui = new BatchRendererGroupVariantSettingsGui();

			Assert.IsFalse(gui.Add(null, _settings, null));
			Assert.IsFalse(gui.Add(null, _settings, Shader.Find(StrippingTestShader.Name)));
			Assert.IsEmpty(_settings.Selections);
			Assert.IsTrue(gui.Add(null, _settings, Shader.Find(BatchRendererGroupTestShaders.Kept)));
			Assert.AreEqual(Keep, _settings.ChoiceOf(All, BatchRendererGroupTestShaders.Kept));
		}

		[Test]
		public void TheProjectsSettings_CanBeUndone()
		{
			var project = ShaderWorksProjectSettings.instance;
			var before = EditorJsonUtility.ToJson(project);
			try
			{
				Undo.RecordObject(project, "Test");
				project.BatchRendererGroupVariants.Choose(All, "Undone", Keep);
				Undo.FlushUndoRecordObjects();
				Undo.PerformUndo();
				Assert.AreEqual(BatchRendererGroupVariantChoice.None, project.BatchRendererGroupVariants.ChoiceOf(All, "Undone"));
			}
			finally
			{
				EditorJsonUtility.FromJsonOverwrite(before, project);
			}
		}
	}
}
