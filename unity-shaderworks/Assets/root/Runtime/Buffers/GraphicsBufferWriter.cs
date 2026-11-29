using System;
using System.Diagnostics;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Jobs;
using UnityEngine;

namespace Saesentsessis.Rendering.Buffers
{
	/// <summary>
	/// One graphics buffer plus the write that is still in flight into it.
	/// </summary>
	/// <remarks>
	/// <c>LockBufferForWrite</c> hands back a mapped region and <c>UnlockBufferAfterWrite</c> gives it to the driver.
	/// Between those two calls the region belongs to the user, so a job can fill it, but only if the unlock waits for
	/// that job. Pairing the handle with the buffer is what makes that impossible to get wrong from the outside: the only
	/// ways to unlock are <see cref="Complete"/> and <see cref="Dispose"/>, and both complete the job first. The unlock
	/// reports exactly the bytes that were locked, whatever element type the caller completes with.
	/// <para>
	/// The buffer needs <see cref="GraphicsBuffer.UsageFlags.LockBufferForWrite"/>. A mutable struct: keep it in a field
	/// and call it there; a copy would track the pending write separately.
	/// </para>
	/// </remarks>
	public struct GraphicsBufferWriter : IDisposable
	{
		[Conditional("ENABLE_UNITY_COLLECTIONS_CHECKS")]
		private static void CheckRange(int length, BufferRange range)
		{
			if (range.Index < 0 || range.Length < 0 || range.End > length)
				throw new ArgumentOutOfRangeException(nameof(range), $"Range {range} is outside a source of {length} elements.");
		}

		[Conditional("ENABLE_UNITY_COLLECTIONS_CHECKS")]
		private static void CheckLockFlag(in GraphicsBufferDescriptor descriptor)
		{
			if ((descriptor.Usage & GraphicsBuffer.UsageFlags.LockBufferForWrite) == 0)
				throw new ArgumentException("A writer's buffer needs GraphicsBuffer.UsageFlags.LockBufferForWrite.", nameof(descriptor));
		}

		private GraphicsBuffer _buffer;
		private JobHandle _pending;

		/// <summary>
		/// Bytes of the locked region (unlocked by bytes, so the caller's element type doesn't matter).
		/// </summary>
		private int _lockedBytes;

		private bool _locked;

		/// <summary>
		/// Takes ownership of <paramref name="buffer"/> (released on <see cref="Dispose"/>).
		/// </summary>
		public GraphicsBufferWriter(GraphicsBuffer buffer)
		{
			_buffer = buffer;
			_pending = default;
			_lockedBytes = 0;
			_locked = false;
		}

		/// <summary>
		/// Creates its own buffer from <paramref name="descriptor"/>, which needs
		/// <see cref="GraphicsBuffer.UsageFlags.LockBufferForWrite"/>.
		/// </summary>
		public GraphicsBufferWriter(GraphicsBufferDescriptor descriptor)
		{
			CheckLockFlag(descriptor);
			this = new GraphicsBufferWriter(descriptor.Create());
		}

		public readonly bool IsCreated => _buffer != null;

		public readonly GraphicsBuffer Buffer => _buffer;

		/// <summary>
		/// Whether a region is locked (a write is in flight or not completed yet).
		/// </summary>
		public readonly bool IsLocked => _locked;

		/// <summary>
		/// Locks <paramref name="range"/> of the buffer and returns it as the region to write into.
		/// </summary>
		/// <remarks>
		/// Completes any previous write first. That is a stall if it happens, and it only happens if the same buffer is
		/// written twice in a frame — which is what <see cref="GraphicsBufferRing"/> exists to avoid.
		/// </remarks>
		/// <returns>The region to fill. Pass the filling job to <see cref="EndWrite"/>.</returns>
		public NativeArray<T> BeginWrite<T>(BufferRange range) where T : unmanaged
		{
			Complete();

			var region = _buffer.LockBufferForWrite<T>(range.Index, range.Length);
			Locked(range.Length * UnsafeUtility.SizeOf<T>());
			return region;
		}

		/// <summary>
		/// Records a job that fills the locked region; the unlock waits for it (and for any recorded before). It must not be
		/// completed yet. Without a locked region, completes <paramref name="handle"/> at once.
		/// </summary>
		public void EndWrite(JobHandle handle)
		{
			if (_locked == false)
			{
				handle.Complete();
				return;
			}

			// CombineDependencies always calls into the job system (checked in 2022.3 and 6000.7), and the usual write
			// records one job: take it as it is when nothing is pending.
			_pending = _pending.Equals(default(JobHandle)) ? handle : JobHandle.CombineDependencies(_pending, handle);
		}

		/// <summary>
		/// Locks <c>src.Length</c> elements of the buffer from <paramref name="dstIndex"/> and schedules a job that copies
		/// <paramref name="src"/> into them.
		/// </summary>
		/// <remarks>
		/// Completes any previous write first (see <see cref="BeginWrite{T}"/>). The copy reads <paramref name="src"/>
		/// through a pointer: keep it alive and unchanged until <see cref="Complete"/>.
		/// </remarks>
		/// <param name="src">CPU-side source data.</param>
		/// <param name="dstIndex">First element of the graphics buffer to write (the start of the locked region).</param>
		/// <param name="dependency">A job the copy must wait for.</param>
		/// <returns>The copy job's handle.</returns>
		public JobHandle ScheduleWrite<T>(NativeArray<T> src, int dstIndex, JobHandle dependency) where T : unmanaged
			=> ScheduleWrite(src, new BufferRange(0, src.Length), dstIndex, dependency);

		/// <summary>
		/// Locks <c>srcRange.Length</c> elements of the buffer from <paramref name="dstIndex"/> and schedules a job that
		/// copies <paramref name="srcRange"/> of <paramref name="src"/> into them.
		/// </summary>
		/// <remarks>
		/// Completes any previous write first (see <see cref="BeginWrite{T}"/>). The copy reads <paramref name="src"/>
		/// through a pointer after <paramref name="dependency"/>, which may write it: keep it alive and unchanged until
		/// <see cref="Complete"/>. The safety system doesn't see that read, so it still tracks the dependency on
		/// <paramref name="src"/> until that handle is completed.
		/// </remarks>
		/// <param name="src">CPU-side source data.</param>
		/// <param name="srcRange">The elements of <paramref name="src"/> to copy.</param>
		/// <param name="dstIndex">First element of the graphics buffer to write (the start of the locked region).</param>
		/// <param name="dependency">A job the copy must wait for.</param>
		/// <returns>The copy job's handle.</returns>
		public unsafe JobHandle ScheduleWrite<T>(NativeArray<T> src, BufferRange srcRange, int dstIndex,
			JobHandle dependency = default) where T : unmanaged
		{
			CheckRange(src.Length, srcRange);
			Complete();

			var dst = _buffer.LockBufferForWrite<T>(dstIndex, srcRange.Length);
			Locked(srcRange.Length * sizeof(T));

			var writeJob = new GraphicsBufferCopyJob
			{
				// Without the safety check: the dependency may still be writing src; the copy runs after it.
				SourcePtr = (T*)NativeArrayUnsafeUtility.GetUnsafeBufferPointerWithoutChecks(src) + srcRange.Index,
				DestinationPtr = dst.GetUnsafePtr(),
				ByteCount = (long)sizeof(T) * srcRange.Length
			};

			return _pending = writeJob.Schedule(dependency);
		}

		/// <summary>
		/// Waits for the pending write and releases the locked region to the driver; nothing when nothing is locked.
		/// </summary>
		public void Complete()
		{
			if (_locked == false)
				return;

			_pending.Complete();
			_pending = default;
			_locked = false;

			_buffer.UnlockBufferAfterWrite<byte>(_lockedBytes);
			_lockedBytes = 0;
		}

		/// <summary>
		/// Completes and unlocks a pending write, then releases the buffer.
		/// </summary>
		public void Dispose()
		{
			if (_buffer == null)
				return;

			Complete();
			_buffer.Release();
			_buffer = null;
		}

		private void Locked(int bytes)
		{
			_lockedBytes = bytes;
			_locked = true;
		}
	}
}
