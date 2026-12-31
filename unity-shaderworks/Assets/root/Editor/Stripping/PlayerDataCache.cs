using System.IO;

namespace Saesentsessis.Shaders.Stripping
{
	/// <summary>
	/// Unity's cached player data (one folder per build target and subtarget) and, per folder, the stripping it was packed
	/// with. A build reuses the data while none of its assets changed, and changed stripping settings aren't an asset: the
	/// build would ship the old variants without calling the stripper.
	/// </summary>
	/// <remarks>
	/// Data is discarded the way Unity's Editor does it itself: by deleting the file that says what the data was packed
	/// from. The next build packs everything again; compiled shaders come from the shader cache as usual.
	/// </remarks>
	internal readonly struct PlayerDataCache
	{
		public const string DirtyInfoFile = "DataBuildDirtyInfo.json";

		/// <summary>
		/// What a folder's record holds while its data couldn't be discarded: no stripping has this key.
		/// </summary>
		private const string Unknown = "";

		/// <summary>
		/// The open project's cache.
		/// </summary>
		public static PlayerDataCache Project => new("Library/PlayerDataCache", "Library/ShaderWorks/PlayerData");

		private readonly string _directory;
		private readonly string _recordDirectory;

		public PlayerDataCache(string directory, string recordDirectory)
		{
			_directory = directory;
			_recordDirectory = recordDirectory;
		}

		/// <summary>
		/// Before a build: discards all data that wasn't packed with <paramref name="key"/>, or of which nobody knows.
		/// </summary>
		/// <returns>How many folders held such data.</returns>
		public int DiscardOthers(string key)
		{
			ForgetDeletedFolders();
			if (Directory.Exists(_directory) == false)
				return 0;

			var discarded = 0;
			Directory.CreateDirectory(_recordDirectory);
			foreach (var folder in Directory.GetDirectories(_directory))
			{
				var record = RecordOf(folder);
				if (File.Exists(record) && File.ReadAllText(record) == key)
					continue;

				var dirtyInfo = Path.Combine(folder, DirtyInfoFile);
				if (File.Exists(dirtyInfo))
				{
					// First, in case deleting fails: the next build tries again.
					File.WriteAllText(record, Unknown);
					File.Delete(dirtyInfo);
					discarded++;
				}

				File.WriteAllText(record, key);
			}

			return discarded;
		}

		/// <summary>
		/// After a build with <paramref name="key"/>: records it for the folders the build created.
		/// </summary>
		public void RecordNew(string key)
		{
			if (Directory.Exists(_directory) == false)
				return;

			Directory.CreateDirectory(_recordDirectory);
			foreach (var folder in Directory.GetDirectories(_directory))
			{
				var record = RecordOf(folder);
				if (File.Exists(record) == false)
					File.WriteAllText(record, key);
			}
		}

		/// <summary>
		/// A clean build deletes cached data. Its record must go too, or it would vouch for what is packed there next.
		/// </summary>
		private void ForgetDeletedFolders()
		{
			if (Directory.Exists(_recordDirectory) == false)
				return;

			foreach (var record in Directory.GetFiles(_recordDirectory))
			{
				if (Directory.Exists(Path.Combine(_directory, Path.GetFileNameWithoutExtension(record))) == false)
					File.Delete(record);
			}
		}

		private string RecordOf(string folder) => Path.Combine(_recordDirectory, Path.GetFileName(folder) + ".txt");
	}
}
