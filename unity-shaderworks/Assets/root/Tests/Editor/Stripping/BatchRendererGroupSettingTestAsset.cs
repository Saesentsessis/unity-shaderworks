using UnityEngine;

namespace Saesentsessis.Shaders.Stripping.Tests
{
	/// <summary>
	/// Stands in for Unity's Graphics settings (the same property name).
	/// </summary>
	internal sealed class BatchRendererGroupSettingTestAsset : ScriptableObject
	{
		[SerializeField] private int m_BrgStripping;
		[SerializeField] private int other;

		public int Mode
		{
			get => m_BrgStripping;
			set => m_BrgStripping = value;
		}

		public int Other
		{
			get => other;
			set => other = value;
		}
	}
}
