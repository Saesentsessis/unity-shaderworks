using System;
using Unity.Collections;
using Unity.Jobs;
using UnityEngine;

namespace Saesentsessis.Rendering.Buffers
{
	/// <summary>
	/// A rotation of identical graphics buffers, one written per frame.
	/// </summary>
	/// <remarks>
	/// <b>Why not just write the same buffer every frame.</b> The GPU is typically one to two frames behind the CPU.
	/// Writing the buffer the GPU is currently reading forces the driver either to stall the CPU until the read finishes
	/// or to shadow-copy behind our back; both are the cost locking is meant to avoid. With three buffers the one being
	/// written has not been touched by the GPU for two frames, so neither happens.
	/// <para>
	/// Three covers the usual one-to-two frame depth. Two is enough when the pipeline is shallow and saves a buffer's worth
	/// of VRAM; more than three only helps if something is queueing frames much deeper than that, and hides the fact that
	/// it is.
	/// </para>
	/// <para>
	/// The buffers are allocated once, at construction. Nothing here allocates per frame: not managed memory, not native,
	/// not a graphics resource. A mutable struct, like <see cref="GraphicsBufferWriter"/>: keep it in a field.
	/// </para>
	/// </remarks>
	public struct GraphicsBufferRing : IDisposable
	{
		private GraphicsBufferWriter[] _writers;
		private int _index;

		/// <param name="length">Buffers in the rotation (values below 1 mean 1).</param>
		/// <param name="buffer">What every buffer is created with; it needs
		/// <see cref="GraphicsBuffer.UsageFlags.LockBufferForWrite"/>.</param>
		/// <exception cref="ArgumentException"><paramref name="buffer"/> lacks the lock flag.</exception>
		public GraphicsBufferRing(int length, GraphicsBufferDescriptor buffer)
		{
			if ((buffer.Usage & GraphicsBuffer.UsageFlags.LockBufferForWrite) == 0)
				throw new ArgumentException("A ring's buffers need GraphicsBuffer.UsageFlags.LockBufferForWrite.", nameof(buffer));

			_writers = new GraphicsBufferWriter[length < 1 ? 1 : length];
			_index = 0;

			var created = 0;
			try
			{
				for (; created < _writers.Length; created++)
					_writers[created] = new GraphicsBufferWriter(buffer);
			}
			catch
			{
				// Release what was created before the failure.
				for (var i = 0; i < created; i++)
					_writers[i].Dispose();

				_writers = null;
				throw;
			}
		}

		/// <summary>
		/// Number of buffers in the rotation.
		/// </summary>
		public readonly int Length => _writers?.Length ?? 0;

		/// <summary>
		/// The buffer most recently written, which is the one to bind for drawing (the first one before any write).
		/// </summary>
		public readonly GraphicsBuffer Current => _writers[_index].Buffer;

		public readonly bool IsCreated => _writers != null;

		/// <summary>
		/// Advances to the next buffer and locks its first <paramref name="elements"/> elements.
		/// </summary>
		/// <returns>The region to fill. Pass the filling job to <see cref="EndWrite"/>.</returns>
		public NativeArray<T> BeginWriteNext<T>(int elements) where T : unmanaged
			=> BeginWriteNext<T>(new BufferRange(0, elements));

		/// <summary>
		/// Advances to the next buffer and locks <paramref name="range"/> of it. If the lock fails, the ring doesn't
		/// advance.
		/// </summary>
		/// <returns>The region to fill. Pass the filling job to <see cref="EndWrite"/>.</returns>
		public NativeArray<T> BeginWriteNext<T>(BufferRange range) where T : unmanaged
		{
			var next = GetNextIndex();
			var region = _writers[next].BeginWrite<T>(range);
			_index = next;
			return region;
		}

		/// <summary>
		/// Records a job filling the region from <c>BeginWriteNext</c>; the buffer is unlocked once it completes.
		/// </summary>
		public void EndWrite(JobHandle handle) => _writers[_index].EndWrite(handle);

		/// <summary>
		/// Advances to the next buffer and schedules a copy of <paramref name="src"/> into it, starting at
		/// <paramref name="dstIndex"/>. If the lock fails, the ring doesn't advance.
		/// </summary>
		/// <returns>The copy job's handle.</returns>
		public JobHandle ScheduleWrite<T>(NativeArray<T> src, int dstIndex, JobHandle dependency = default) where T : unmanaged
			=> ScheduleWrite(src, new BufferRange(0, src.Length), dstIndex, dependency);

		/// <summary>
		/// Advances to the next buffer and schedules a copy of <paramref name="srcRange"/> of <paramref name="src"/> into
		/// it, starting at <paramref name="dstIndex"/>. If the lock fails, the ring doesn't advance.
		/// </summary>
		/// <returns>The copy job's handle.</returns>
		public JobHandle ScheduleWrite<T>(NativeArray<T> src, BufferRange srcRange, int dstIndex,
			JobHandle dependency = default) where T : unmanaged
		{
			var next = GetNextIndex();
			var handle = _writers[next].ScheduleWrite(src, srcRange, dstIndex, dependency);
			_index = next;
			return handle;
		}

		/// <summary>
		/// Completes and unlocks every buffer that has a write outstanding.
		/// </summary>
		public void CompleteAll()
		{
			for (var i = 0; i < _writers.Length; i++)
				_writers[i].Complete();
		}

		/// <summary>
		/// Completes every pending write and releases every buffer.
		/// </summary>
		public void Dispose()
		{
			if (_writers == null)
				return;

			for (var i = 0; i < _writers.Length; i++)
				_writers[i].Dispose();

			_writers = null;
			_index = 0;
		}

		private readonly int GetNextIndex() => _index + 1 < _writers.Length ? _index + 1 : 0;
	}
}
