using System;
using System.Collections.Generic;
using UnityEngine;

namespace Saesentsessis.Rendering.Devices
{
	/// <summary>
	/// A device filter rule with a value of <typeparamref name="TValue"/> (a serializable type). Use it as the rule type
	/// of a <see cref="DeviceFilterList{TRule, TValue}"/>, or derive a concrete rule class from it.
	/// </summary>
	[Serializable]
	public class DeviceRule<TValue> : DeviceRule, IDeviceRule<TValue>
	{
		/// <summary>
		/// A rule that gives matching devices <paramref name="value"/>.
		/// </summary>
		public static DeviceRule<TValue> Use(string name, TValue value, params IDeviceCondition[] conditions)
		{
			var rule = new DeviceRule<TValue> { Name = name, Action = DeviceRuleAction.UseValue, value = value };
			if (conditions != null)
				rule.Conditions.AddRange(conditions);
			return rule;
		}

		/// <summary>
		/// A rule that denies matching devices.
		/// </summary>
		public static DeviceRule<TValue> Deny(string name, params IDeviceCondition[] conditions)
		{
			var rule = new DeviceRule<TValue> { Name = name, Action = DeviceRuleAction.Deny };
			if (conditions != null)
				rule.Conditions.AddRange(conditions);
			return rule;
		}

		[SerializeField] private TValue value;

		public TValue Value
		{
			get => value;
			set => this.value = value;
		}

		IReadOnlyList<IDeviceCondition> IDeviceRule<TValue>.Conditions => Conditions;
	}
}
