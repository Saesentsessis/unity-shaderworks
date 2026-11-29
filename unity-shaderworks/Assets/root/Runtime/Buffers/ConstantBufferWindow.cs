namespace Saesentsessis.Rendering.Buffers
{
	/// <summary>
	/// One binding of a constant buffer window (<see cref="ConstantBufferWindowLayout.Window"/>): bind
	/// <see cref="ByteSize"/> bytes at <see cref="ByteOffset"/> (for example with
	/// <c>MaterialPropertyBlock.SetConstantBuffer</c>), tell the shader its first row is <see cref="LocalRow"/>, and draw at
	/// most <see cref="ItemCount"/> items.
	/// </summary>
	public readonly struct ConstantBufferWindow
	{
		/// <summary>
		/// Where the window starts in the buffer, a multiple of the offset alignment.
		/// </summary>
		public readonly int ByteOffset;

		/// <summary>
		/// The window's size: always the full window, so the binding never depends on how many items it holds.
		/// </summary>
		public readonly int ByteSize;

		/// <summary>
		/// The first item's row inside the window.
		/// </summary>
		public readonly int LocalRow;

		/// <summary>
		/// How many items fit from <see cref="LocalRow"/> to the window's end; 0 when not even one does.
		/// </summary>
		public readonly int ItemCount;

		internal ConstantBufferWindow(int byteOffset, int byteSize, int localRow, int itemCount)
		{
			ByteOffset = byteOffset;
			ByteSize = byteSize;
			LocalRow = localRow;
			ItemCount = itemCount;
		}
	}
}
