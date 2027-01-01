namespace Saesentsessis.Shaders.Stripping
{
	/// <summary>
	/// Unity's own setting, Project Settings > Graphics > BatchRendererGroup Variants, with Unity's values
	/// (<c>BatchRendererGroupStrippingMode</c>, which 2022.3 doesn't have).
	/// </summary>
	internal enum BatchRendererGroupVariantMode
	{
		KeepIfEntitiesGraphics = 0,
		StripAll = 1,
		KeepAll = 2
	}
}
