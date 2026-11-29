using UnityEngine;

namespace Saesentsessis.Rendering.Buffers
{
	/// <summary>
	/// What a <see cref="GraphicsBuffer"/> is created with: its target, usage flags, element count and element size.
	/// </summary>
	public readonly struct GraphicsBufferDescriptor
	{
		public readonly GraphicsBuffer.Target Target;
		public readonly GraphicsBuffer.UsageFlags Usage;

		/// <summary>
		/// Number of elements.
		/// </summary>
		public readonly int Count;

		/// <summary>
		/// Bytes per element.
		/// </summary>
		public readonly int Stride;

		public GraphicsBufferDescriptor(GraphicsBuffer.Target target, GraphicsBuffer.UsageFlags usage, int count, int stride)
		{
			Target = target;
			Usage = usage;
			Count = count;
			Stride = stride;
		}

		/// <summary>
		/// A new buffer with this description; the caller releases it (a <see cref="GraphicsBufferWriter"/> does on
		/// <c>Dispose</c>).
		/// </summary>
		public GraphicsBuffer Create() => new(Target, Usage, Count, Stride);
	}
}
