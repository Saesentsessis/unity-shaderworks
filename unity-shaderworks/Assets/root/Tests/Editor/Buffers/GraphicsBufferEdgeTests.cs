using System;
using NUnit.Framework;
using Unity.Burst;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.TestTools;

namespace Saesentsessis.Rendering.Buffers.Tests
{
	/// <summary>
	/// Lock, complete and dispose ordering of <see cref="GraphicsBufferWriter"/> and <see cref="GraphicsBufferRing"/>, on a
	/// real GPU (ignored without a graphics device), plus their argument checks.
	/// </summary>
#if UNITY_6000_5_OR_NEWER
	// Immutable: test data.
	[Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
	public class GraphicsBufferEdgeTests
	{
		private static readonly GraphicsBufferDescriptor Ints =
			new(GraphicsBuffer.Target.Structured, GraphicsBuffer.UsageFlags.LockBufferForWrite, 8, sizeof(int));

		private static readonly GraphicsBufferDescriptor Float4s =
			new(GraphicsBuffer.Target.Structured, GraphicsBuffer.UsageFlags.LockBufferForWrite, 4, sizeof(float) * 4);

		private static void RequireGpu()
		{
			if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
				Assert.Ignore("Needs a graphics device.");
		}

		private static T[] Read<T>(GraphicsBuffer buffer) where T : struct
		{
			var result = new T[buffer.count];
			buffer.GetData(result);
			return result;
		}

		[BurstCompile]
		private struct FillJob : IJob
		{
			public NativeArray<int> Values;
			public int Value;

			public void Execute()
			{
				for (var i = 0; i < Values.Length; i++)
					Values[i] = Value + i;
			}
		}

		/// <summary>
		/// <see cref="FillJob"/> on part of a region another job fills too (the safety system sees one array).
		/// </summary>
		[BurstCompile]
		private struct FillPartJob : IJob
		{
			[NativeDisableContainerSafetyRestriction] public NativeArray<int> Values;
			public int Start;
			public int Count;
			public int Value;

			public void Execute()
			{
				for (var i = 0; i < Count; i++)
					Values[Start + i] = Value + i;
			}
		}

		[Test]
		public void TwoWritesWithoutComplete_LandBoth_TheFirstCompletedByTheSecond()
		{
			RequireGpu();
			var writer = new GraphicsBufferWriter(Ints);
			var first = new NativeArray<int>(new[] { 1, 2 }, Allocator.TempJob);
			var second = new NativeArray<int>(new[] { 3, 4 }, Allocator.TempJob);
			try
			{
				writer.ScheduleWrite(first, 0, default);
				writer.ScheduleWrite(second, 4, default);
				writer.Complete();

				var data = Read<int>(writer.Buffer);
				CollectionAssert.AreEqual(new[] { 1, 2, 3, 4 }, new[] { data[0], data[1], data[4], data[5] });
				LogAssert.NoUnexpectedReceived();
			}
			finally
			{
				writer.Dispose();
				first.Dispose();
				second.Dispose();
			}
		}

		[Test]
		public void Complete_WithNothingPending_OrTwice_DoesNothing()
		{
			RequireGpu();
			var writer = new GraphicsBufferWriter(Ints);
			var source = new NativeArray<int>(new[] { 5 }, Allocator.TempJob);
			try
			{
				writer.Complete();
				writer.ScheduleWrite(source, 0, default);
				Assert.IsTrue(writer.IsLocked);
				writer.Complete();
				writer.Complete();

				Assert.IsFalse(writer.IsLocked);
				Assert.AreEqual(5, Read<int>(writer.Buffer)[0]);
				LogAssert.NoUnexpectedReceived();
			}
			finally
			{
				writer.Dispose();
				source.Dispose();
			}
		}

		[Test]
		public void Dispose_WhileAJobStillWrites_CompletesAndUnlocksFirst()
		{
			RequireGpu();
			var writer = new GraphicsBufferWriter(Ints);
			var source = new NativeArray<int>(8, Allocator.TempJob);
			try
			{
				var fill = new FillJob { Values = source, Value = 10 }.Schedule();
				writer.ScheduleWrite(source, 0, fill);

				writer.Dispose();

				Assert.IsTrue(fill.IsCompleted, "Disposing completed the copy and, through it, its dependency.");
				Assert.IsFalse(writer.IsCreated);
				Assert.IsFalse(writer.IsLocked);
				LogAssert.NoUnexpectedReceived();

				// The copy reads the source through a pointer, so the safety system still tracks the fill job on it.
				fill.Complete();
			}
			finally
			{
				source.Dispose();
			}
		}

		[Test]
		public void TheCopy_SeesWhatItsDependencyWrote()
		{
			RequireGpu();
			var writer = new GraphicsBufferWriter(Ints);
			var source = new NativeArray<int>(8, Allocator.TempJob);
			try
			{
				var fill = new FillJob { Values = source, Value = 100 }.Schedule();
				writer.ScheduleWrite(source, 0, fill);
				writer.Complete();
				fill.Complete();

				CollectionAssert.AreEqual(new[] { 100, 101, 102, 103, 104, 105, 106, 107 }, Read<int>(writer.Buffer));
			}
			finally
			{
				writer.Dispose();
				source.Dispose();
			}
		}

		[Test]
		public void EndWrite_WaitsForEveryJobRecorded()
		{
			RequireGpu();
			var writer = new GraphicsBufferWriter(Ints);
			try
			{
				var region = writer.BeginWrite<int>(new BufferRange(0, 8));
				var firstHalf = new FillPartJob { Values = region, Start = 0, Count = 4, Value = 1 }.Schedule();
				var secondHalf = new FillPartJob { Values = region, Start = 4, Count = 4, Value = 5 }.Schedule();
				writer.EndWrite(firstHalf);
				writer.EndWrite(secondHalf);
				writer.Complete();

				Assert.IsTrue(firstHalf.IsCompleted && secondHalf.IsCompleted, "Both, not only the last recorded.");

				CollectionAssert.AreEqual(new[] { 1, 2, 3, 4, 5, 6, 7, 8 }, Read<int>(writer.Buffer));
			}
			finally
			{
				writer.Dispose();
			}
		}

		[Test]
		public void EndWrite_OfOneJob_IsWaitedFor()
		{
			RequireGpu();
			var writer = new GraphicsBufferWriter(Ints);
			try
			{
				var region = writer.BeginWrite<int>(new BufferRange(0, 8));
				var fill = new FillJob { Values = region, Value = 20 }.Schedule();
				writer.EndWrite(fill);
				writer.Complete();

				Assert.IsTrue(fill.IsCompleted);
				CollectionAssert.AreEqual(new[] { 20, 21, 22, 23, 24, 25, 26, 27 }, Read<int>(writer.Buffer));
			}
			finally
			{
				writer.Dispose();
			}
		}

		[Test]
		public void EndWrite_WithoutALockedRegion_CompletesTheJob()
		{
			RequireGpu();
			var writer = new GraphicsBufferWriter(Ints);
			var values = new NativeArray<int>(2, Allocator.TempJob);
			try
			{
				writer.EndWrite(new FillJob { Values = values, Value = 7 }.Schedule());

				Assert.AreEqual(8, values[1], "Readable at once: the job was completed.");
				Assert.IsFalse(writer.IsLocked);
			}
			finally
			{
				writer.Dispose();
				values.Dispose();
			}
		}

		[Test]
		public void TheUnlock_CoversTheLockedBytes_WhateverTheElementType()
		{
			RequireGpu();
			var writer = new GraphicsBufferWriter(Float4s);
			var source = new NativeArray<float4>(new[] { new float4(1, 2, 3, 4), new float4(5, 6, 7, 8), new float4(9), new float4(10) },
				Allocator.TempJob);
			try
			{
				writer.ScheduleWrite(source, new BufferRange(1, 2), 1);
				writer.Complete();

				var data = Read<float4>(writer.Buffer);
				Assert.AreEqual(new float4(5, 6, 7, 8), data[1]);
				Assert.AreEqual(new float4(9), data[2], "The second float4 too: all 32 bytes were reported written.");
			}
			finally
			{
				writer.Dispose();
				source.Dispose();
			}
		}

		[Test]
		public void AZeroLengthWrite_IsHarmless()
		{
			RequireGpu();
			var writer = new GraphicsBufferWriter(Ints);
			var source = new NativeArray<int>(0, Allocator.TempJob);
			try
			{
				writer.ScheduleWrite(source, 0, default);
				writer.Complete();
				LogAssert.NoUnexpectedReceived();
			}
			finally
			{
				writer.Dispose();
				source.Dispose();
			}
		}

#if ENABLE_UNITY_COLLECTIONS_CHECKS
		[Test]
		public void ASourceRangeOutsideTheArray_Throws()
		{
			RequireGpu();
			var writer = new GraphicsBufferWriter(Ints);
			var source = new NativeArray<int>(4, Allocator.TempJob);
			try
			{
				Assert.Throws<ArgumentOutOfRangeException>(() => writer.ScheduleWrite(source, new BufferRange(2, 3), 0));
				Assert.Throws<ArgumentOutOfRangeException>(() => writer.ScheduleWrite(source, new BufferRange(-1, 2), 0));
				Assert.IsFalse(writer.IsLocked, "Nothing was locked.");
			}
			finally
			{
				writer.Dispose();
				source.Dispose();
			}
		}

		[Test]
		public void AWriterDescriptorWithoutTheLockFlag_Throws()
		{
			var plain = new GraphicsBufferDescriptor(GraphicsBuffer.Target.Structured, GraphicsBuffer.UsageFlags.None, 4, sizeof(int));
			Assert.Throws<ArgumentException>(() => new GraphicsBufferWriter(plain));
		}
#endif

		[Test]
		public void ARingDescriptorWithoutTheLockFlag_Throws()
		{
			var plain = new GraphicsBufferDescriptor(GraphicsBuffer.Target.Structured, GraphicsBuffer.UsageFlags.None, 4, sizeof(int));
			Assert.Throws<ArgumentException>(() => new GraphicsBufferRing(3, plain));
		}

		[Test]
		public void ARing_ClampsItsLength_AndStartsOnItsFirstBuffer()
		{
			RequireGpu();
			var single = new GraphicsBufferRing(1, Ints);
			var clamped = new GraphicsBufferRing(0, Ints);
			var source = new NativeArray<int>(new[] { 3 }, Allocator.TempJob);
			try
			{
				Assert.AreEqual(1, clamped.Length);
				Assert.IsNotNull(single.Current, "Before any write: the first buffer.");

				var first = single.Current;
				single.ScheduleWrite(source, 0);
				single.CompleteAll();
				Assert.AreSame(first, single.Current, "A ring of one writes the same buffer.");
				Assert.AreEqual(3, Read<int>(single.Current)[0]);
			}
			finally
			{
				single.Dispose();
				clamped.Dispose();
				source.Dispose();
			}
		}

		[Test]
		public void ARing_BeginWriteNextWithARange_AndCompleteAllWithSomePending()
		{
			RequireGpu();
			var ring = new GraphicsBufferRing(3, Ints);
			var source = new NativeArray<int>(new[] { 9 }, Allocator.TempJob);
			try
			{
				ring.ScheduleWrite(source, 0);
				ring.CompleteAll();
				var region = ring.BeginWriteNext<int>(new BufferRange(6, 2));
				region[0] = 60;
				region[1] = 70;
				ring.EndWrite(default);
				ring.CompleteAll();

				var data = Read<int>(ring.Current);
				Assert.AreEqual(60, data[6]);
				Assert.AreEqual(70, data[7]);
				LogAssert.NoUnexpectedReceived();
			}
			finally
			{
				ring.Dispose();
				source.Dispose();
			}
		}

		[Test]
		public void ARingWhoseLockFails_StaysOnItsBuffer()
		{
			RequireGpu();
			var ring = new GraphicsBufferRing(3, Ints);
			try
			{
				var before = ring.Current;

				// Past the buffer's 8 elements.
				Assert.That(() => ring.BeginWriteNext<int>(new BufferRange(4, 8)), Throws.Exception);
				Assert.AreSame(before, ring.Current);
			}
			finally
			{
				ring.Dispose();
			}
		}

		[Test]
		public void ADefaultRing_IsEmpty_AndDisposesSafely()
		{
			var ring = default(GraphicsBufferRing);

			Assert.AreEqual(0, ring.Length);
			Assert.IsFalse(ring.IsCreated);
			ring.Dispose();
		}

		[Test]
		public void ARingFedByAJobEveryFrame_LikeTheDocsExample_RaisesNoSafetyError()
		{
			RequireGpu();
			var ring = new GraphicsBufferRing(3, Ints);
			var source = new NativeArray<int>(8, Allocator.Persistent);
			try
			{
				for (var frame = 0; frame < 4; frame++)
				{
					// Update: a job writes the source, the copy follows it. LateUpdate: complete before drawing.
					var fill = new FillJob { Values = source, Value = frame * 10 }.Schedule();
					ring.ScheduleWrite(source, 0, fill);
					ring.CompleteAll();

					Assert.AreEqual(frame * 10 + 7, Read<int>(ring.Current)[7], $"Frame {frame}.");
				}
			}
			finally
			{
				ring.Dispose();
				source.Dispose();
			}

			LogAssert.NoUnexpectedReceived();
		}
	}
}
