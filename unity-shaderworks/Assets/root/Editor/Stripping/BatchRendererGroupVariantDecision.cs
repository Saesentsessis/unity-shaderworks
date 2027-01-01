namespace Saesentsessis.Shaders.Stripping
{
	/// <summary>
	/// Whether a build keeps one shader's BatchRendererGroup variants, and why.
	/// </summary>
	internal readonly struct BatchRendererGroupVariantDecision
	{
		public readonly bool Keep;
		public readonly BatchRendererGroupVariantReason Reason;

		/// <summary>
		/// The packages that asked for the shader, comma-separated, whatever decided in the end. Null if none did.
		/// </summary>
		public readonly string RequestedBy;

		public BatchRendererGroupVariantDecision(bool keep, BatchRendererGroupVariantReason reason, string requestedBy)
		{
			Keep = keep;
			Reason = reason;
			RequestedBy = requestedBy;
		}

		/// <summary>
		/// The reason in words, for the settings page, logs and reports ("ticked", "requested by Unity XPBD").
		/// </summary>
		public string Describe() => Reason switch
		{
			BatchRendererGroupVariantReason.ChosenForTarget => Keep ? "ticked for this target" : "unticked for this target",
			BatchRendererGroupVariantReason.ChosenForAllTargets => Keep ? "ticked" : "unticked",
			BatchRendererGroupVariantReason.Requested => "requested by " + RequestedBy,
			BatchRendererGroupVariantReason.RequestRefused => "requested by " + RequestedBy + ", but Unity's setting is Strip All",
			_ => "Unity's setting"
		};
	}
}
