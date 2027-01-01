namespace Saesentsessis.Shaders.Stripping
{
	/// <summary>
	/// What the user said about one shader's BatchRendererGroup variants.
	/// </summary>
	internal enum BatchRendererGroupVariantChoice
	{
		/// <summary>
		/// Nothing: packages' requests and Unity's setting decide.
		/// </summary>
		None,
		Keep,
		Strip
	}
}
