namespace Saesentsessis.Rendering.Devices
{
	/// <summary>
	/// Which rule of a device filter list a device hit (<see cref="DeviceFilterList{TRule, TValue}.Match"/>).
	/// </summary>
	public readonly struct DeviceFilterMatch<TValue>
	{
		/// <summary>
		/// No rule matched: the owner's own default applies.
		/// </summary>
		public static DeviceFilterMatch<TValue> None => new(-1, false, default);

		/// <summary>
		/// The matching rule's index; -1 when none matched.
		/// </summary>
		public readonly int Index;

		/// <summary>
		/// The matching rule denies the device.
		/// </summary>
		public readonly bool Denied;

		/// <summary>
		/// The matching rule's value; <c>default</c> when none matched or the rule denies.
		/// </summary>
		public readonly TValue Value;

		public DeviceFilterMatch(int index, bool denied, TValue value)
		{
			Index = index;
			Denied = denied;
			Value = value;
		}

		/// <summary>
		/// A rule matched.
		/// </summary>
		public bool Matched => Index >= 0;

		/// <summary>
		/// A <see cref="DeviceRuleAction.UseValue"/> rule matched: use <see cref="Value"/>.
		/// </summary>
		public bool HasValue => Index >= 0 && Denied == false;
	}
}
