using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Saesentsessis.Rendering.Devices
{
	/// <summary>
	/// Holds when a number field of the device (<see cref="Field"/>) compares to <see cref="Value"/> as
	/// <see cref="Comparison"/> says ("Android API level ≥ 29", "graphics memory &lt; 2048 MB"). Ranges take two
	/// conditions in one rule.
	/// </summary>
	[Serializable]
	public sealed class NumberCondition : IDeviceCondition
	{
		/// <summary>
		/// The Android API level a new condition starts from (Android 10): a fresh condition reads "Android API level ≥ 29"
		/// rather than "≥ 0", which would hold on every device, desktops included (their level is 0).
		/// </summary>
		public const int DefaultAndroidApiLevel = 29;

		[SerializeField] private DeviceNumberField field = DeviceNumberField.AndroidApiLevel;
		[SerializeField] private NumberComparison comparison = NumberComparison.GreaterOrEqual;
		[SerializeField] private int value = DefaultAndroidApiLevel;

		public NumberCondition()
		{
		}

		public NumberCondition(DeviceNumberField field, NumberComparison comparison, int value)
		{
			this.field = field;
			this.comparison = comparison;
			this.value = value;
		}

		public DeviceNumberField Field
		{
			// "field" alone is a keyword in here since C# 14 (Unity 7000).
			get => this.field;
			set => this.field = value;
		}

		public NumberComparison Comparison
		{
			get => comparison;
			set => comparison = value;
		}

		public int Value
		{
			get => value;
			set => this.value = value;
		}

		public bool Matches(in DeviceDescription device)
		{
			var number = device.NumberOf(field);
			return comparison switch
			{
				NumberComparison.Equal => number == value,
				NumberComparison.NotEqual => number != value,
				NumberComparison.Less => number < value,
				NumberComparison.LessOrEqual => number <= value,
				NumberComparison.Greater => number > value,
				NumberComparison.GreaterOrEqual => number >= value,
				_ => false
			};
		}

		/// <summary>
		/// Numbers are only known on the device: Maybe.
		/// </summary>
		public ConditionReach Reach(IReadOnlyList<GraphicsDeviceType> apis) => ConditionReach.Maybe;

		public override string ToString() => $"{field} {comparison} {value}";
	}
}
