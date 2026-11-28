namespace Saesentsessis.Shaders.Stripping.Tests
{
	/// <summary>
	/// A value an excluded combination picks in the tests: the group and the value's index in it.
	/// </summary>
	internal readonly struct PickedValue
	{
		public readonly KeywordGroup Group;
		public readonly int Value;

		public PickedValue(KeywordGroup group, int value)
		{
			Group = group;
			Value = value;
		}
	}
}
