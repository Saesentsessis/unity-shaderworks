using System;
using System.Diagnostics;

namespace Saesentsessis.Rendering.Buffers
{
	/// <summary>
	/// The changed elements of a buffer as one interval: every <see cref="Mark"/> widens it, <see cref="Consume"/> hands it
	/// out (for one <c>SetData</c> of that range) and empties it.
	/// </summary>
	/// <remarks>
	/// One interval rather than a list: scattered changes upload the elements between them too, but the upload stays a
	/// single call and nothing allocates.
	/// </remarks>
	public struct DirtyRange
	{
		[Conditional("ENABLE_UNITY_COLLECTIONS_CHECKS")]
		private static void CheckIndex(int index)
		{
			if (index < 0)
				throw new ArgumentOutOfRangeException(nameof(index), $"Index {index} is negative.");
		}

		private int _start;

		/// <summary>
		/// Exclusive.
		/// </summary>
		private int _end;

		public readonly bool IsEmpty => _end <= _start;

		/// <summary>
		/// Adds the element at <paramref name="index"/> (0 or more; with collections checks on, a negative index throws).
		/// </summary>
		public void Mark(int index)
		{
			CheckIndex(index);

			if (IsEmpty)
			{
				_start = index;
				_end = index + 1;
				return;
			}

			if (index < _start)
				_start = index;

			if (index + 1 > _end)
				_end = index + 1;
		}

		/// <summary>
		/// The dirty elements below <paramref name="length"/> (the buffer's current length: elements removed since they were
		/// marked are not uploaded), then empties the range. <see cref="BufferRange.Invalid"/> when nothing is left.
		/// </summary>
		public BufferRange Consume(int length)
		{
			var end = _end < length ? _end : length;
			var result = end > _start ? new BufferRange(_start, end - _start) : BufferRange.Invalid;

			this = default;
			return result;
		}

		public void Reset() => this = default;
	}
}
