using System.IO;
using NUnit.Framework;

namespace Saesentsessis.Shaders.Stripping.Tests
{
	/// <summary>
	/// Which cached player data a build may reuse, on a made-up cache.
	/// </summary>
	public class PlayerDataCacheTests
	{
		private const string Root = "Temp/ShaderWorksPlayerDataCache";
		private const string CacheDirectory = Root + "/Cache";
		private const string Records = Root + "/Records";

		private static PlayerDataCache Cache => new(CacheDirectory, Records);

		[SetUp]
		public void SetUp()
		{
			TearDown();
			Directory.CreateDirectory(CacheDirectory);
		}

		[TearDown]
		public void TearDown()
		{
			if (Directory.Exists(Root))
				Directory.Delete(Root, true);
		}

		[Test]
		public void DiscardOthers_WithoutACache_DoesNothing()
		{
			Directory.Delete(CacheDirectory);

			Assert.AreEqual(0, Cache.DiscardOthers("a"));
			Cache.RecordNew("a");
			Assert.IsFalse(Directory.Exists(CacheDirectory));
		}

		[Test]
		public void DiscardOthers_DataOfABuildWithTheSameKey_IsKept()
		{
			Pack("Win64");
			Cache.RecordNew("a");

			Assert.AreEqual(0, Cache.DiscardOthers("a"));
			Assert.IsTrue(IsReusable("Win64"));
		}

		[Test]
		public void DiscardOthers_DataOfAnotherKey_IsDiscardedInEveryFolderOnce()
		{
			Pack("Win64");
			Pack("Android");
			Cache.RecordNew("a");

			Assert.AreEqual(2, Cache.DiscardOthers("b"));
			Assert.IsFalse(IsReusable("Win64"));
			Assert.IsFalse(IsReusable("Android"));

			// Packed again by a build with b; Android wasn't built.
			Pack("Win64");
			Assert.AreEqual(0, Cache.DiscardOthers("b"));
			Assert.IsTrue(IsReusable("Win64"));
		}

		[Test]
		public void DiscardOthers_DataWithoutARecord_IsDiscarded()
		{
			// Packed before this package kept records: possibly with other settings.
			Pack("Win64");

			Assert.AreEqual(1, Cache.DiscardOthers("a"));
			Assert.IsFalse(IsReusable("Win64"));
		}

		[Test]
		public void DiscardOthers_AfterAFailedBuildAndTheOldSettingsAgain_DataIsNotReused()
		{
			Pack("Win64");
			Cache.RecordNew("a");
			Cache.DiscardOthers("b");

			// The build with b failed: nothing was packed.
			Assert.AreEqual(0, Cache.DiscardOthers("a"));
			Assert.IsFalse(IsReusable("Win64"));
		}

		[Test]
		public void DiscardOthers_WhenDeletingFails_TheNextBuildTriesAgain()
		{
			Pack("Win64");
			Cache.RecordNew("a");
			var dirtyInfo = Path.Combine(CacheDirectory, "Win64", PlayerDataCache.DirtyInfoFile);
			File.SetAttributes(dirtyInfo, FileAttributes.ReadOnly);
			try
			{
				Cache.DiscardOthers("b");
			}
			catch (System.UnauthorizedAccessException)
			{
				// Windows; other systems delete read-only files.
			}

			if (File.Exists(dirtyInfo))
				File.SetAttributes(dirtyInfo, FileAttributes.Normal);

			Cache.RecordNew("b");
			Cache.DiscardOthers("b");
			Assert.IsFalse(IsReusable("Win64"));
		}

		[TestCase(false)]
		[TestCase(true)]
		public void DiscardOthers_AfterTheCacheWasDeleted_TheOldRecordDoesNotVouchForNewData(bool wholeCache)
		{
			Pack("Win64");
			Cache.RecordNew("a");

			// A clean build with b.
			Directory.Delete(wholeCache ? CacheDirectory : Path.Combine(CacheDirectory, "Win64"), true);
			Assert.AreEqual(0, Cache.DiscardOthers("b"));
			Pack("Win64");
			Cache.RecordNew("b");

			Assert.AreEqual(0, Cache.DiscardOthers("b"), "Its own data stays.");
			Assert.AreEqual(1, Cache.DiscardOthers("a"), "With a again: packed anew.");
		}

		[Test]
		public void RecordNew_KeepsTheRecordsOfOlderFolders()
		{
			Pack("Win64");
			Cache.RecordNew("a");
			Pack("Android");
			Cache.RecordNew("b");

			Assert.AreEqual(1, Cache.DiscardOthers("b"));
			Assert.IsFalse(IsReusable("Win64"));
			Assert.IsTrue(IsReusable("Android"));
		}

		private static void Pack(string folder)
		{
			Directory.CreateDirectory(Path.Combine(CacheDirectory, folder));
			File.WriteAllText(Path.Combine(CacheDirectory, folder, PlayerDataCache.DirtyInfoFile), "{}");
		}

		private static bool IsReusable(string folder) => File.Exists(Path.Combine(CacheDirectory, folder, PlayerDataCache.DirtyInfoFile));
	}
}
