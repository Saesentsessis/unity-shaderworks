using System;
using System.Runtime.InteropServices;

namespace Saesentsessis.Rendering.Buffers
{
	/// <summary>
	/// A run of elements in a buffer: its first index and its length.
	/// </summary>
	[StructLayout(LayoutKind.Sequential)]
	public readonly struct BufferRange : IEquatable<BufferRange>
	{
		/// <summary>
		/// The empty range at index 0.
		/// </summary>
		public static BufferRange Invalid => new(0, 0);

		public static bool operator ==(BufferRange left, BufferRange right) => left.Equals(right);

		public static bool operator !=(BufferRange left, BufferRange right) => left.Equals(right) == false;

		public readonly int Index;
		public readonly int Length;

		public BufferRange(int index, int length)
		{
			Index = index;
			Length = length;
		}

		/// <summary>
		/// The index after the last element.
		/// </summary>
		public int End => Index + Length;

		public bool IsEmpty => Length <= 0;

		public bool Equals(BufferRange other) => Index == other.Index && Length == other.Length;

		public override bool Equals(object obj) => obj is BufferRange other && Equals(other);

		public override int GetHashCode() => HashCode.Combine(Index, Length);

		public override string ToString() => $"[{Index}, {End})";
	}
}
