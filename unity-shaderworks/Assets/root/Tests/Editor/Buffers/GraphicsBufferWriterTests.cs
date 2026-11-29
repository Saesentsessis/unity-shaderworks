using NUnit.Framework;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Rendering;

namespace Saesentsessis.Rendering.Buffers.Tests
{
	/// <summary>
	/// <see cref="GraphicsBufferWriter"/> and <see cref="GraphicsBufferRing"/> on a real GPU: what lands in the buffers.
	/// Ignored without a graphics device (batch mode with <c>-nographics</c>, headless CI).
	/// </summary>
#if UNITY_6000_5_OR_NEWER
	// Immutable: test data.
	[Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
	public class GraphicsBufferWriterTests
	{
		private static readonly GraphicsBufferDescriptor Descriptor =
			new(GraphicsBuffer.Target.Structured, GraphicsBuffer.UsageFlags.LockBufferForWrite, 8, sizeof(int));

		private static void RequireGpu()
		{
			if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
				Assert.Ignore("Needs a graphics device.");
		}

		private static int[] Read(GraphicsBuffer buffer)
		{
			var result = new int[buffer.count];
			buffer.GetData(result);
			return result;
		}

		[Test]
		public void ScheduleWrite_CopiesTheSourceAtTheIndex()
		{
			RequireGpu();
			var writer = new GraphicsBufferWriter(Descriptor);
			using var source = new NativeArray<int>(new[] { 7, 8, 9 }, Allocator.TempJob);
			try
			{
				writer.ScheduleWrite(source, 2, default);
				writer.Complete();

				var data = Read(writer.Buffer);
				CollectionAssert.AreEqual(new[] { 7, 8, 9 }, new[] { data[2], data[3], data[4] });
			}
			finally
			{
				writer.Dispose();
			}
		}

		[Test]
		public void ScheduleWrite_OfARange_CopiesOnlyThatRange()
		{
			RequireGpu();
			var writer = new GraphicsBufferWriter(Descriptor);
			using var source = new NativeArray<int>(new[] { 1, 2, 3, 4, 5 }, Allocator.TempJob);
			try
			{
				writer.ScheduleWrite(source, new BufferRange(1, 3), 0);
				writer.Complete();

				var data = Read(writer.Buffer);
				CollectionAssert.AreEqual(new[] { 2, 3, 4 }, new[] { data[0], data[1], data[2] });
			}
			finally
			{
				writer.Dispose();
			}
		}

		[Test]
		public void BeginWrite_FillsTheLockedRegion()
		{
			RequireGpu();
			var writer = new GraphicsBufferWriter(Descriptor);
			try
			{
				var region = writer.BeginWrite<int>(new BufferRange(4, 2));
				region[0] = 40;
				region[1] = 50;
				writer.EndWrite(default);
				writer.Complete();

				var data = Read(writer.Buffer);
				Assert.AreEqual(40, data[4]);
				Assert.AreEqual(50, data[5]);
			}
			finally
			{
				writer.Dispose();
			}
		}

		[Test]
		public void Dispose_ReleasesTheBuffer()
		{
			RequireGpu();
			var writer = new GraphicsBufferWriter(Descriptor);
			var buffer = writer.Buffer;

			writer.Dispose();

			Assert.IsFalse(writer.IsCreated);
			Assert.IsFalse(buffer.IsValid());
			writer.Dispose();
		}

		[Test]
		public void Ring_WritesTheNextBufferEachTime_AndWrapsAround()
		{
			RequireGpu();
			var ring = new GraphicsBufferRing(3, Descriptor);
			var source = new NativeArray<int>(1, Allocator.TempJob);
			try
			{
				Assert.AreEqual(3, ring.Length);
				var written = new GraphicsBuffer[4];
				for (var i = 0; i < written.Length; i++)
				{
					source[0] = 100 + i;
					ring.ScheduleWrite(source, 0);
					ring.CompleteAll();
					written[i] = ring.Current;
					Assert.AreEqual(100 + i, Read(ring.Current)[0]);
				}

				Assert.AreNotSame(written[0], written[1]);
				Assert.AreNotSame(written[1], written[2]);
				Assert.AreSame(written[0], written[3], "The fourth write reuses the first buffer.");
			}
			finally
			{
				ring.Dispose();
				source.Dispose();
			}

			Assert.IsFalse(ring.IsCreated);
		}

		[Test]
		public void Ring_BeginWriteNext_FillsFromTheFirstElement()
		{
			RequireGpu();
			var ring = new GraphicsBufferRing(2, Descriptor);
			try
			{
				var region = ring.BeginWriteNext<int>(2);
				region[0] = 11;
				region[1] = 12;
				ring.EndWrite(default);
				ring.CompleteAll();

				var data = Read(ring.Current);
				Assert.AreEqual(11, data[0]);
				Assert.AreEqual(12, data[1]);
			}
			finally
			{
				ring.Dispose();
			}
		}
	}
}
