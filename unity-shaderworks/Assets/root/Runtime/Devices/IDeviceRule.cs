using System.Collections.Generic;

namespace Saesentsessis.Rendering.Devices
{
	/// <summary>
	/// One rule of a <see cref="DeviceFilterList{TRule, TValue}"/>: when every condition holds on a device (or there are
	/// none), the device gets <see cref="Value"/>, or is denied.
	/// </summary>
	public interface IDeviceRule<out TValue>
	{
		/// <summary>
		/// The rule's name in logs and inspectors ("Adreno 3xx"); may be empty.
		/// </summary>
		string Name { get; }

		/// <summary>
		/// All must hold (AND); none means every device.
		/// </summary>
		IReadOnlyList<IDeviceCondition> Conditions { get; }

		DeviceRuleAction Action { get; }

		/// <summary>
		/// The value a matching device gets; ignored for <see cref="DeviceRuleAction.Deny"/>.
		/// </summary>
		TValue Value { get; }
	}
}
