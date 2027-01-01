using System;
using System.IO;
using UnityEditor;
using UnityEditor.Rendering;
using UnityEngine;
using Object = UnityEngine.Object;
#if UNITY_6000_0_OR_NEWER
using UnityEditor.Build.Profile;
#endif

namespace Saesentsessis.Shaders.Stripping
{
	/// <summary>
	/// Unity's setting for BatchRendererGroup variants: reads it, switches it to Keep All for one build, and puts it back.
	/// Unity strips by it before any script sees the variants, so there is no other way to keep some of them.
	/// </summary>
	/// <remarks>
	/// Only the loaded settings object changes, without being marked as changed, so its file stays as it is. In case
	/// something saves it during the build anyway and the Editor then crashes, a record in <c>Library/ShaderWorks</c> says
	/// what to put back.
	/// </remarks>
	internal sealed class BatchRendererGroupStrippingSwitch
	{
		/// <summary>
		/// Same name in every Unity version; only reachable through serialization.
		/// </summary>
		public const string PropertyName = "m_BrgStripping";

		public const string ProjectSettingsPath = "ProjectSettings/GraphicsSettings.asset";

		private const string RecordPath = "Library/ShaderWorks/BatchRendererGroupStripping.json";

		/// <summary>
		/// Whether a build that switched the setting is running, or never came to put it back.
		/// </summary>
		public static bool HasRecord => File.Exists(RecordPath);

		/// <summary>
		/// The setting the next build reads: the active build profile's if it has Graphics settings of its own, else the
		/// project's.
		/// </summary>
		public static BatchRendererGroupStrippingSwitch Create() => new(ActiveSettingsPath(), RecordPath, EffectiveMode);

		private static string ActiveSettingsPath()
		{
#if UNITY_6000_0_OR_NEWER
			var profile = BuildProfile.GetActiveBuildProfile();
			var path = profile == null ? string.Empty : AssetDatabase.GetAssetPath(profile);
			if (string.IsNullOrEmpty(path) == false && Find(path) != null)
				return path;
#endif
			return ProjectSettingsPath;
		}

		/// <summary>
		/// What Unity itself says it will use, null where it can't be asked (2022.3).
		/// </summary>
		private static BatchRendererGroupVariantMode? EffectiveMode()
		{
#if UNITY_6000_0_OR_NEWER
			return (BatchRendererGroupVariantMode)(int)EditorGraphicsSettings.batchRendererGroupShaderStrippingMode;
#else
			return null;
#endif
		}

		/// <summary>
		/// The setting inside the asset (a build profile holds it in a sub-asset), or null.
		/// </summary>
		private static SerializedProperty Find(string assetPath)
		{
			foreach (var asset in AssetDatabase.LoadAllAssetsAtPath(assetPath))
			{
				if (asset == null)
					continue;

				var property = new SerializedObject(asset).FindProperty(PropertyName);
				if (property != null)
					return property;
			}

			return null;
		}

		private readonly string _assetPath;
		private readonly string _recordPath;
		private readonly Func<BatchRendererGroupVariantMode?> _effectiveMode;

		private bool _switched;
		private BatchRendererGroupVariantMode _original;
		private DateTime _fileTime;

		/// <param name="effectiveMode">What Unity says it uses, to check against, or a function that returns null.</param>
		internal BatchRendererGroupStrippingSwitch(string assetPath, string recordPath, Func<BatchRendererGroupVariantMode?> effectiveMode)
		{
			_assetPath = assetPath;
			_recordPath = recordPath;
			_effectiveMode = effectiveMode;
		}

		public string AssetPath => _assetPath;

		/// <summary>
		/// Reads the setting; false, with the reason, if this Unity version keeps it somewhere else.
		/// </summary>
		public bool TryRead(out BatchRendererGroupVariantMode mode, out string problem)
		{
			mode = default;
			var property = Find(_assetPath);
			if (property == null)
			{
				problem = $"{_assetPath} has no {PropertyName}";
				return false;
			}

			mode = (BatchRendererGroupVariantMode)property.intValue;
			var effective = _effectiveMode();
			if (effective != null && effective != mode)
			{
				problem = $"{_assetPath} says {mode}, but Unity uses {effective}";
				return false;
			}

			problem = null;
			return true;
		}

		/// <summary>
		/// Switches to Keep All until <see cref="Restore"/>. If that fails, everything is as before.
		/// </summary>
		public bool TryKeepAll(out string problem)
		{
			if (_switched)
			{
				problem = null;
				return true;
			}

			if (TryRead(out _original, out problem) == false)
				return false;

			if (_original == BatchRendererGroupVariantMode.KeepAll)
				return true;

			// Changes of the user that aren't saved yet: the build would save them together with the switched value.
			if (EditorUtility.IsDirty(Find(_assetPath).serializedObject.targetObject))
				AssetDatabase.SaveAssets();

			WriteRecord();
			_switched = true;
			_fileTime = FileTime();
			SetQuietly(BatchRendererGroupVariantMode.KeepAll);

			if (TryRead(out var mode, out problem) && mode != BatchRendererGroupVariantMode.KeepAll)
				problem = $"{_assetPath} didn't take the new value";

			if (problem == null)
				return true;

			Restore();
			return false;
		}

		/// <summary>
		/// Puts the value from before <see cref="TryKeepAll"/> back, if it was switched.
		/// </summary>
		public void Restore()
		{
			if (_switched == false)
				return;

			_switched = false;
			SetQuietly(_original);

			// Something saved the switched value meanwhile.
			if (FileTime() != _fileTime)
				Save();

			File.Delete(_recordPath);
		}

		/// <summary>
		/// Puts back what an Editor that crashed during a build left behind. A value other than Keep All was set by somebody
		/// since, and stays.
		/// </summary>
		/// <returns>Whether there was something to put back.</returns>
		public bool Recover()
		{
			if (_switched || File.Exists(_recordPath) == false)
				return false;

			var restored = false;
			try
			{
				var record = JsonUtility.FromJson<Record>(File.ReadAllText(_recordPath));
				var property = record == null || string.IsNullOrEmpty(record.assetPath) ? null : Find(record.assetPath);
				if (property != null && property.intValue == (int)BatchRendererGroupVariantMode.KeepAll && record.mode != property.intValue)
				{
					property.intValue = record.mode;
					property.serializedObject.ApplyModifiedPropertiesWithoutUndo();
					EditorUtility.SetDirty(property.serializedObject.targetObject);
					AssetDatabase.SaveAssets();
					restored = true;
				}
			}
			catch (ArgumentException)
			{
				// Cut off in the middle of writing: the setting wasn't switched yet.
			}

			File.Delete(_recordPath);
			return restored;
		}

		private void SetQuietly(BatchRendererGroupVariantMode mode)
		{
			var property = Find(_assetPath);
			if (property == null)
				return;

			var settings = property.serializedObject.targetObject;
			var wasDirty = EditorUtility.IsDirty(settings);
			property.intValue = (int)mode;
			property.serializedObject.ApplyModifiedPropertiesWithoutUndo();

			// What others changed still has to be saved.
			if (wasDirty == false)
				EditorUtility.ClearDirty(settings);
		}

		private void Save()
		{
			var property = Find(_assetPath);
			if (property == null)
				return;

			EditorUtility.SetDirty(property.serializedObject.targetObject);
			AssetDatabase.SaveAssets();
		}

		private void WriteRecord()
		{
			Directory.CreateDirectory(Path.GetDirectoryName(_recordPath));
			File.WriteAllText(_recordPath, JsonUtility.ToJson(new Record { assetPath = _assetPath, mode = (int)_original }));
		}

		private DateTime FileTime() => File.GetLastWriteTimeUtc(_assetPath);

		[Serializable]
		private sealed class Record
		{
			public string assetPath;
			public int mode;
		}
	}
}
