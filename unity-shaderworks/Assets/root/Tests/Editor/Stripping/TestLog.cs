using System.Collections.Generic;

namespace Saesentsessis.Shaders.Stripping.Tests
{
	/// <summary>
	/// <see cref="IStrippingLog"/> that keeps every warning (no deduplication, unlike a build's session).
	/// </summary>
	internal sealed class TestLog : IStrippingLog
	{
		public readonly List<string> Warnings = new();

		public void Warn(string message) => Warnings.Add(message);
	}
}
