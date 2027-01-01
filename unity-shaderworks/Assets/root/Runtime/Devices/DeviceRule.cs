using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Saesentsessis.Rendering.Devices
{
	/// <summary>
	/// What every device filter rule stores: a name, an action and its conditions (held by <c>[SerializeReference]</c>,
	/// so any <see cref="IDeviceCondition"/> class fits), and how they combine. <see cref="DeviceRule{TValue}"/> adds the
	/// value.
	/// </summary>
	[Serializable]
	public abstract class DeviceRule
	{
		[SerializeField] private string name = string.Empty;
		[SerializeField] private DeviceRuleAction action;
		[SerializeReference] private List<IDeviceCondition> conditions = new();

		/// <summary>
		/// The rule's name in logs and inspectors; may be empty.
		/// </summary>
		public string Name
		{
			get => name ?? string.Empty;
			set => name = value;
		}

		public DeviceRuleAction Action
		{
			get => action;
			set => action = value;
		}

		/// <summary>
		/// All must hold (AND); none means every device. Null entries (a condition class that no longer exists) hold on
		/// no device, and a build can't reach them.
		/// </summary>
		public List<IDeviceCondition> Conditions => conditions ??= new List<IDeviceCondition>();

		/// <summary>
		/// Whether every condition holds on <paramref name="device"/>.
		/// </summary>
		public bool Matches(in DeviceDescription device) => DeviceConditions.AllMatch(Conditions, device);

		/// <summary>
		/// Build time: Never if a condition can't hold on <paramref name="apis"/>, Always if every one always holds (or
		/// there are none), else Maybe.
		/// </summary>
		public ConditionReach Reach(IReadOnlyList<GraphicsDeviceType> apis) => DeviceConditions.Reach(Conditions, apis);

		public override string ToString() => string.IsNullOrEmpty(name) ? $"{action} rule" : $"{action} rule '{name}'";
	}
}
