using UnityEditor.Rendering;

namespace Saesentsessis.Shaders.Stripping
{
	/// <summary>
	/// One shader stage's variants over every pass that has it (<see cref="StrippingPreview.StageCounts"/>).
	/// </summary>
	public readonly struct StageVariantCounts
	{
		public readonly ShaderType Stage;
		public readonly VariantCounts Counts;

		public StageVariantCounts(ShaderType stage, VariantCounts counts)
		{
			Stage = stage;
			Counts = counts;
		}
	}
}
