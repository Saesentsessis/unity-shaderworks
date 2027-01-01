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
	/// "Mali-G5*|Mali-G7*"). A malformed pattern holds on no device (<see cref="Error"/> says why, and matching logs it
	/// once). A device field Unity didn't fill counts as empty text.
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

		/// <summary>
		/// Whether matching has logged <see cref="_error"/> already (once per pattern).
		/// </summary>
		[NonSerialized] private bool _errorLogged;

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
			// "field" alone is a keyword in here since C# 14 (Unity 7000).
			get => this.field;
			set => this.field = value;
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

		/// <summary>
		/// A likely mistake that still compiles: spaces around an alternative's <c>|</c>, which are part of the pattern
		/// ("ARM | Qualcomm" matches neither vendor); null when there's none.
		/// </summary>
		public string Warning
		{
			get
			{
				var source = Pattern;
				return source.Contains(" |") || source.Contains("| ")
					? "Spaces around '|' are part of the alternatives: 'ARM | Qualcomm' matches neither 'ARM' nor 'Qualcomm'."
					: null;
			}
		}

		public bool Matches(in DeviceDescription device)
		{
			Compile();
			if (_compiled != null)
				return _compiled.IsMatch(device.TextOf(field));

			if (_errorLogged == false)
			{
				_errorLogged = true;
				Debug.LogWarning($"Device filter text condition on {field} matches no device: {_error} (pattern \"{Pattern}\").");
			}

			return false;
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
			_errorLogged = false;
			_compiled = WildcardPattern.TryParse(source, out var compiled, out _error) ? compiled : null;
		}
	}
}
