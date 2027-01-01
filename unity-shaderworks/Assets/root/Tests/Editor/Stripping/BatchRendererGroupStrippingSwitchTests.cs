using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Saesentsessis.Shaders.Stripping.Tests
{
	/// <summary>
	/// Switching Unity's setting for a build and putting it back, whatever happens in between, on an asset that stands in for
	/// the Graphics settings; and that the real ones are found and left as they are.
	/// </summary>
	public class BatchRendererGroupStrippingSwitchTests
	{
		private const string AssetPath = "Assets/ShaderWorksSwitchTest.asset";
		private const string RecordDirectory = "Temp/ShaderWorksSwitchTest";
		private const string RecordPath = RecordDirectory + "/Record.json";
		private const int KeepAll = (int)BatchRendererGroupVariantMode.KeepAll;
		private const int StripAll = (int)BatchRendererGroupVariantMode.StripAll;

		private BatchRendererGroupSettingTestAsset _asset;

		/// <summary>
		/// What Unity says it uses: by default the asset's value.
		/// </summary>
		private BatchRendererGroupVariantMode? _effective;

		private bool _effectiveIsFixed;

		[SetUp]
		public void SetUp()
		{
			TearDown();
			_effectiveIsFixed = false;
			_asset = ScriptableObject.CreateInstance<BatchRendererGroupSettingTestAsset>();
			_asset.Mode = StripAll;
			AssetDatabase.CreateAsset(_asset, AssetPath);
			AssetDatabase.SaveAssets();
		}

		[TearDown]
		public void TearDown()
		{
			AssetDatabase.DeleteAsset(AssetPath);
			if (Directory.Exists(RecordDirectory))
				Directory.Delete(RecordDirectory, true);
		}

		private BatchRendererGroupStrippingSwitch CreateSwitch(string path = AssetPath)
			=> new(path, RecordPath, () => _effectiveIsFixed ? _effective : (BatchRendererGroupVariantMode)_asset.Mode);

		private static string FileText => File.ReadAllText(AssetPath);

		[Test]
		public void TryKeepAll_ThenRestore_NeverTouchesTheFile()
		{
			var before = FileText;
			var time = File.GetLastWriteTimeUtc(AssetPath);
			var unitySetting = CreateSwitch();

			Assert.IsTrue(unitySetting.TryKeepAll(out var problem), problem);
			Assert.AreEqual(KeepAll, _asset.Mode);
			Assert.IsFalse(EditorUtility.IsDirty(_asset), "Nothing for Unity to save.");
			Assert.IsTrue(File.Exists(RecordPath));
			AssetDatabase.SaveAssets();
			Assert.AreEqual(before, FileText);

			unitySetting.Restore();
			Assert.AreEqual(StripAll, _asset.Mode);
			Assert.IsFalse(EditorUtility.IsDirty(_asset));
			Assert.IsFalse(File.Exists(RecordPath));
			AssetDatabase.SaveAssets();
			Assert.AreEqual(before, FileText);
			Assert.AreEqual(time, File.GetLastWriteTimeUtc(AssetPath));
		}

		[Test]
		public void TryKeepAll_SeveralBuildsInARow_RestoresEveryTime()
		{
			var unitySetting = CreateSwitch();
			for (var i = 0; i < 3; i++)
			{
				Assert.IsTrue(unitySetting.TryKeepAll(out _));
				Assert.IsTrue(unitySetting.TryKeepAll(out _), "Twice doesn't forget the value from before.");
				unitySetting.Restore();
				unitySetting.Restore();
				Assert.AreEqual(StripAll, _asset.Mode);
			}
		}

		[Test]
		public void TryKeepAll_WhenItIsKeepAllAlready_ChangesNothing()
		{
			_asset.Mode = KeepAll;
			var unitySetting = CreateSwitch();

			Assert.IsTrue(unitySetting.TryKeepAll(out _));
			Assert.IsFalse(File.Exists(RecordPath));
			unitySetting.Restore();
			Assert.AreEqual(KeepAll, _asset.Mode);
		}

		[Test]
		public void Restore_AfterSomethingSavedTheSwitchedValue_CorrectsTheFile()
		{
			var before = FileText;
			var unitySetting = CreateSwitch();
			Assert.IsTrue(unitySetting.TryKeepAll(out _));
			EditorUtility.SetDirty(_asset);
			AssetDatabase.SaveAssets();
			StringAssert.Contains("m_BrgStripping: 2", FileText);

			unitySetting.Restore();
			Assert.AreEqual(before, FileText);
		}

		[Test]
		public void TryKeepAll_WithUnsavedChangesOfTheUser_SavesOnlyThose()
		{
			_asset.Other = 7;
			EditorUtility.SetDirty(_asset);
			var unitySetting = CreateSwitch();

			Assert.IsTrue(unitySetting.TryKeepAll(out _));
			StringAssert.Contains("other: 7", FileText);
			StringAssert.Contains("m_BrgStripping: 1", FileText);
			unitySetting.Restore();
			StringAssert.Contains("m_BrgStripping: 1", FileText);
			Assert.AreEqual(7, _asset.Other);
		}

		[Test]
		public void Restore_WithChangesSomebodyMadeDuringTheBuild_LeavesThemToBeSaved()
		{
			var unitySetting = CreateSwitch();
			Assert.IsTrue(unitySetting.TryKeepAll(out _));
			_asset.Other = 9;
			EditorUtility.SetDirty(_asset);

			unitySetting.Restore();
			Assert.IsTrue(EditorUtility.IsDirty(_asset));
			AssetDatabase.SaveAssets();
			StringAssert.Contains("other: 9", FileText);
			StringAssert.Contains("m_BrgStripping: 1", FileText);
		}

		[Test]
		public void TryRead_InASubAsset_FindsIt()
		{
			// A build profile holds its Graphics settings like this.
			AssetDatabase.DeleteAsset(AssetPath);
			AssetDatabase.CreateAsset(ScriptableObject.CreateInstance<BatchRendererGroupOtherTestAsset>(), AssetPath);
			_asset = ScriptableObject.CreateInstance<BatchRendererGroupSettingTestAsset>();
			_asset.Mode = StripAll;
			AssetDatabase.AddObjectToAsset(_asset, AssetPath);
			AssetDatabase.SaveAssets();
			var unitySetting = CreateSwitch();

			Assert.IsTrue(unitySetting.TryKeepAll(out var problem), problem);
			Assert.AreEqual(KeepAll, _asset.Mode);
			unitySetting.Restore();
			Assert.AreEqual(StripAll, _asset.Mode);
		}

		[Test]
		public void TryKeepAll_WithoutTheProperty_SaysSoAndChangesNothing()
		{
			AssetDatabase.DeleteAsset(AssetPath);
			AssetDatabase.CreateAsset(ScriptableObject.CreateInstance<BatchRendererGroupOtherTestAsset>(), AssetPath);
			_effectiveIsFixed = true;
			_effective = null;

			Assert.IsFalse(CreateSwitch().TryKeepAll(out var problem));
			StringAssert.Contains(BatchRendererGroupStrippingSwitch.PropertyName, problem);
			Assert.IsFalse(File.Exists(RecordPath));

			Assert.IsFalse(CreateSwitch("Assets/Missing.asset").TryKeepAll(out _));
		}

		[Test]
		public void TryKeepAll_IfUnityUsesAnotherValue_SaysSoAndChangesNothing()
		{
			_effectiveIsFixed = true;
			_effective = BatchRendererGroupVariantMode.KeepIfEntitiesGraphics;

			Assert.IsFalse(CreateSwitch().TryKeepAll(out var problem));
			StringAssert.Contains("but Unity uses KeepIfEntitiesGraphics", problem);
			Assert.AreEqual(StripAll, _asset.Mode);
		}

		[Test]
		public void TryKeepAll_IfUnityIgnoresTheNewValue_PutsTheOldOneBack()
		{
			_effectiveIsFixed = true;
			_effective = BatchRendererGroupVariantMode.StripAll;

			Assert.IsFalse(CreateSwitch().TryKeepAll(out var problem));
			StringAssert.Contains("but Unity uses StripAll", problem);
			Assert.AreEqual(StripAll, _asset.Mode);
			Assert.IsFalse(File.Exists(RecordPath));
		}

		[Test]
		public void TryRead_WhereUnityCannotBeAsked_TakesTheAssetsValue()
		{
			_effectiveIsFixed = true;
			_effective = null;

			Assert.IsTrue(CreateSwitch().TryRead(out var mode, out _));
			Assert.AreEqual(BatchRendererGroupVariantMode.StripAll, mode);
			Assert.IsTrue(CreateSwitch().TryKeepAll(out _));
			Assert.AreEqual(KeepAll, _asset.Mode);
		}

		[Test]
		public void Recover_AfterACrashThatLeftTheSwitchedValue_PutsTheOldOneBack()
		{
			Assert.IsTrue(CreateSwitch().TryKeepAll(out _));
			EditorUtility.SetDirty(_asset);
			AssetDatabase.SaveAssets();

			// The next Editor session.
			Assert.IsTrue(CreateSwitch().Recover());
			Assert.AreEqual(StripAll, _asset.Mode);
			StringAssert.Contains("m_BrgStripping: 1", FileText);
			Assert.IsFalse(File.Exists(RecordPath));
			Assert.IsFalse(CreateSwitch().Recover(), "Once.");
		}

		[TestCase(StripAll)]
		[TestCase((int)BatchRendererGroupVariantMode.KeepIfEntitiesGraphics)]
		public void Recover_IfTheValueIsNotTheSwitchedOne_LeavesIt(int mode)
		{
			Assert.IsTrue(CreateSwitch().TryKeepAll(out _));
			_asset.Mode = mode;

			Assert.IsFalse(CreateSwitch().Recover());
			Assert.AreEqual(mode, _asset.Mode);
			Assert.IsFalse(File.Exists(RecordPath));
		}

		[Test]
		public void Recover_FindsTheAssetOfTheRecord_NotTheOneInUseNow()
		{
			Assert.IsTrue(CreateSwitch().TryKeepAll(out _));

			// Another build profile is active meanwhile.
			Assert.IsTrue(CreateSwitch("Assets/AnotherProfile.asset").Recover());
			Assert.AreEqual(StripAll, _asset.Mode);
		}

		[TestCase("")]
		[TestCase("{")]
		[TestCase("{}")]
		[TestCase("{\"assetPath\":\"Assets/Deleted.asset\",\"mode\":1}")]
		public void Recover_WithAUselessRecord_DeletesItAndChangesNothing(string record)
		{
			_asset.Mode = KeepAll;
			Directory.CreateDirectory(RecordDirectory);
			File.WriteAllText(RecordPath, record);

			Assert.IsFalse(CreateSwitch().Recover());
			Assert.AreEqual(KeepAll, _asset.Mode);
			Assert.IsFalse(File.Exists(RecordPath));
		}

		[Test]
		public void Recover_DuringItsOwnBuild_DoesNothing()
		{
			var unitySetting = CreateSwitch();
			Assert.IsTrue(unitySetting.TryKeepAll(out _));

			Assert.IsFalse(unitySetting.Recover());
			Assert.AreEqual(KeepAll, _asset.Mode);
			unitySetting.Restore();
			Assert.AreEqual(StripAll, _asset.Mode);
		}

		[Test]
		public void Create_FindsUnitysOwnSetting_AndLeavesItsFileAlone()
		{
			var before = File.ReadAllBytes(BatchRendererGroupStrippingSwitch.ProjectSettingsPath);
			var unitySetting = BatchRendererGroupStrippingSwitch.Create();
			Assert.IsTrue(unitySetting.TryRead(out var mode, out var problem), problem);

			Assert.IsTrue(unitySetting.TryKeepAll(out problem), problem);
			try
			{
				Assert.IsTrue(BatchRendererGroupStrippingSwitch.Create().TryRead(out var switched, out _));
				Assert.AreEqual(BatchRendererGroupVariantMode.KeepAll, switched);
				AssetDatabase.SaveAssets();
			}
			finally
			{
				unitySetting.Restore();
			}

			Assert.IsTrue(unitySetting.TryRead(out var restored, out _));
			Assert.AreEqual(mode, restored);
			AssetDatabase.SaveAssets();
			CollectionAssert.AreEqual(before, File.ReadAllBytes(BatchRendererGroupStrippingSwitch.ProjectSettingsPath));
		}
	}
}
