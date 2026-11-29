namespace Saesentsessis.Rendering.Devices
{
	/// <summary>
	/// What a matching <see cref="IDeviceRule{TValue}"/> does.
	/// </summary>
	public enum DeviceRuleAction
	{
		/// <summary>
		/// The device gets the rule's value.
		/// </summary>
		UseValue = 0,

		/// <summary>
		/// The device is denied: the list's owner turns its effect off there (the rule's value is ignored).
		/// </summary>
		Deny = 1
	}
}
