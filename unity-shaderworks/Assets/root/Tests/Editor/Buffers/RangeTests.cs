using NUnit.Framework;

namespace Saesentsessis.Rendering.Buffers.Tests
{
	/// <summary>
	/// <see cref="BufferRange"/> and <see cref="DirtyRange"/> (CPU only).
	/// </summary>
	public class RangeTests
	{
		[Test]
		public void BufferRange_EndAndEmptiness()
		{
			var range = new BufferRange(4, 3);

			Assert.AreEqual(7, range.End);
			Assert.IsFalse(range.IsEmpty);
			Assert.IsTrue(BufferRange.Invalid.IsEmpty);
			Assert.IsTrue(new BufferRange(5, 0).IsEmpty);
			Assert.AreEqual(new BufferRange(4, 3), range);
			Assert.AreNotEqual(new BufferRange(4, 2), range);
		}

		[Test]
		public void DirtyRange_MarksWidenTheInterval()
		{
			var dirty = new DirtyRange();
			Assert.IsTrue(dirty.IsEmpty);

			dirty.Mark(5);
			dirty.Mark(2);
			dirty.Mark(8);

			Assert.AreEqual(new BufferRange(2, 7), dirty.Consume(100));
			Assert.IsTrue(dirty.IsEmpty, "Consuming empties it.");
		}

		[Test]
		public void DirtyRange_Consume_StopsAtTheBuffersLength()
		{
			var dirty = new DirtyRange();
			dirty.Mark(3);
			dirty.Mark(9);

			Assert.AreEqual(new BufferRange(3, 3), dirty.Consume(6), "Elements removed since are not uploaded.");

			dirty.Mark(9);
			Assert.AreEqual(BufferRange.Invalid, dirty.Consume(4), "Nothing left below the length.");
		}

		[Test]
		public void DirtyRange_Reset_Empties()
		{
			var dirty = new DirtyRange();
			dirty.Mark(1);
			dirty.Reset();

			Assert.IsTrue(dirty.IsEmpty);
			Assert.AreEqual(BufferRange.Invalid, dirty.Consume(10));
		}

		[Test]
		public void DirtyRange_EdgeCases()
		{
			var dirty = new DirtyRange();
			dirty.Mark(0);
			Assert.AreEqual(new BufferRange(0, 1), dirty.Consume(10), "A single first element.");

			dirty.Mark(3);
			dirty.Mark(3);
			Assert.AreEqual(new BufferRange(3, 1), dirty.Consume(10), "A repeated index.");

			dirty.Mark(2);
			Assert.AreEqual(BufferRange.Invalid, dirty.Consume(0), "An empty buffer.");
			Assert.IsTrue(dirty.IsEmpty, "Consumed even when nothing was left.");

			dirty.Mark(5);
			Assert.AreEqual(BufferRange.Invalid, dirty.Consume(5), "Starting at the buffer's length.");
		}

#if ENABLE_UNITY_COLLECTIONS_CHECKS
		[Test]
		public void DirtyRange_NegativeIndex_Throws()
		{
			var dirty = new DirtyRange();
			Assert.Throws<System.ArgumentOutOfRangeException>(() => dirty.Mark(-1));
		}
#endif
	}
}
