namespace Saesentsessis.Shaders.Stripping
{
	/// <summary>
	/// Where a keyword sits in a <see cref="ShaderKeywordSchema"/>: its group's index and its value's index there.
	/// </summary>
	internal readonly struct KeywordIndex
	{
		public readonly int Group;
		public readonly int Value;

		public KeywordIndex(int group, int value)
		{
			Group = group;
			Value = value;
		}
	}
}
