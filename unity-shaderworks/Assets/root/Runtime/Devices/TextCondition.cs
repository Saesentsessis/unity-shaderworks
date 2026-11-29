using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Saesentsessis.Rendering.Devices
{
	/// <summary>
	/// Holds when a text field of the device (<see cref="Field"/>) matches <see cref="Pattern"/>, a case-insensitive
	/// wildcard pattern of the whole string: <c>*</c> any run, <c>?</c> one character, <c>[0-9a-f]</c> one character of a
	/// class, <c>|</c> between alternatives, <c>\</c> escapes the next character ("Adreno (TM) 6[0-9][0-9]",
	/// "Mali-G5*|Mali-G7*"). A malformed pattern holds on no device (<see cref="Error"/> says why).
	/// </summary>
	[Serializable]
	public sealed class TextCondition : IDeviceCondition
	{
		[SerializeField] private DeviceTextField field;
		[SerializeField] private string pattern = "*";

		/// <summary>
		/// The pattern <see cref="_compiled"/> was built from; null before the first match.
		/// </summary>
		[NonSerialized] private string _compiledFrom;

		[NonSerialized] private IStringPattern _compiled;
		[NonSerialized] private string _error;

		public TextCondition()
		{
		}

		public TextCondition(DeviceTextField field, string pattern)
		{
			this.field = field;
			this.pattern = pattern;
		}

		public DeviceTextField Field
		{
			get => field;
			set => field = value;
		}

		public string Pattern
		{
			get => pattern ?? string.Empty;
			set => pattern = value;
		}

		/// <summary>
		/// What's wrong with <see cref="Pattern"/>; null when it compiles.
		/// </summary>
		public string Error
		{
			get
			{
				Compile();
				return _error;
			}
		}

		public bool Matches(in DeviceDescription device)
		{
			Compile();
			return _compiled != null && _compiled.IsMatch(device.TextOf(field));
		}

		/// <summary>
		/// Text is only known on the device: Maybe, or Never for a malformed pattern.
		/// </summary>
		public ConditionReach Reach(IReadOnlyList<GraphicsDeviceType> apis)
		{
			Compile();
			return _compiled == null ? ConditionReach.Never : ConditionReach.Maybe;
		}

		public override string ToString() => $"{field} matches \"{Pattern}\"";

		/// <summary>
		/// Compiles the pattern once, and again after it changes (an inspector edit).
		/// </summary>
		private void Compile()
		{
			var source = Pattern;
			if (ReferenceEquals(source, _compiledFrom) || source == _compiledFrom)
				return;

			_compiledFrom = source;
			_compiled = WildcardPattern.TryParse(source, out var compiled, out _error) ? compiled : null;
		}
	}
}
