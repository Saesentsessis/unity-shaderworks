using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.TestTools;
#if UNITY_6000_5_OR_NEWER
using Unity.Scripting.LifecycleManagement;
#endif

namespace Saesentsessis.Rendering.Devices.Tests
{
	/// <summary>
	/// The built-in conditions on made-up devices, what a build can tell about each (<see cref="IDeviceCondition.Reach"/>),
	/// and this machine's description.
	/// </summary>
#if UNITY_6000_5_OR_NEWER
	// Statics: the made-up devices (immutable).
	[NoAutoStaticsCleanup]
#endif
	public class DeviceConditionTests
	{
		// ---------- Helpers ----------

		private static readonly DeviceDescription MaliGles = new(GraphicsDeviceType.OpenGLES3, "ARM", "Mali-G52 MC2",
			"OpenGL ES 3.2 v1.r49p1-03bet0", "Xiaomi 25078RA3EE", 35, 50, 1024, 3700);

		private static readonly GraphicsDeviceType[] Android = { GraphicsDeviceType.Vulkan, GraphicsDeviceType.OpenGLES3 };

		// ---------- Tests ----------

		[Test]
		public void GraphicsApi_MatchesItsSetOrEveryApiWhenEmpty()
		{
			Assert.IsTrue(new GraphicsApiCondition(GraphicsDeviceType.OpenGLES3).Matches(MaliGles));
			Assert.IsFalse(new GraphicsApiCondition(GraphicsDeviceType.Vulkan).Matches(MaliGles));
			Assert.IsTrue(new GraphicsApiCondition().Matches(MaliGles), "Empty: every API.");
		}

		[Test]
		public void GraphicsApi_ReachDependsOnTheBuildsApis()
		{
			var gles = new GraphicsApiCondition(GraphicsDeviceType.OpenGLES3);
			Assert.AreEqual(ConditionReach.Always, gles.Reach(new[] { GraphicsDeviceType.OpenGLES3 }));
			Assert.AreEqual(ConditionReach.Never, gles.Reach(new[] { GraphicsDeviceType.Vulkan }));
			Assert.AreEqual(ConditionReach.Maybe, gles.Reach(Android), "One of the platform's two APIs.");
			Assert.AreEqual(ConditionReach.Maybe, gles.Reach(new GraphicsDeviceType[0]), "Any API.");
			Assert.AreEqual(ConditionReach.Always, new GraphicsApiCondition().Reach(Android));
			Assert.AreEqual(ConditionReach.Always,
				new GraphicsApiCondition(GraphicsDeviceType.Vulkan, GraphicsDeviceType.OpenGLES3).Reach(Android));
		}

		[Test]
		public void Text_MatchesItsField()
		{
			Assert.IsTrue(new TextCondition(DeviceTextField.Renderer, "Mali-G5[0-9]*").Matches(MaliGles));
			Assert.IsTrue(new TextCondition(DeviceTextField.Vendor, "arm").Matches(MaliGles));
			Assert.IsTrue(new TextCondition(DeviceTextField.Version, "*v1.r49p*").Matches(MaliGles));
			Assert.IsTrue(new TextCondition(DeviceTextField.Model, "Xiaomi *").Matches(MaliGles));
			Assert.IsFalse(new TextCondition(DeviceTextField.Model, "samsung *").Matches(MaliGles));
			Assert.IsTrue(new TextCondition(DeviceTextField.Renderer, "*").Matches(default), "Unfilled text is empty: * matches it.");
			Assert.IsFalse(new TextCondition(DeviceTextField.Renderer, "?*").Matches(default));
			Assert.AreEqual(ConditionReach.Maybe, new TextCondition(DeviceTextField.Renderer, "*").Reach(Android));
		}

		[Test]
		public void Text_MalformedPattern_MatchesNothingAndSaysWhy()
		{
			var condition = new TextCondition(DeviceTextField.Renderer, "Mali-G[5");
			LogAssert.Expect(LogType.Warning, new Regex("matches no device"));
			Assert.IsFalse(condition.Matches(MaliGles));
			Assert.IsFalse(condition.Matches(MaliGles), "Logged once.");
			LogAssert.NoUnexpectedReceived();
			Assert.IsNotNull(condition.Error);
			Assert.AreEqual(ConditionReach.Never, condition.Reach(Android));

			condition.Pattern = "Mali-G[5]*";
			Assert.IsNull(condition.Error, "Recompiled after the edit.");
			Assert.IsTrue(condition.Matches(MaliGles));
		}

		[TestCase(DeviceNumberField.AndroidApiLevel, NumberComparison.GreaterOrEqual, 29, true)]
		[TestCase(DeviceNumberField.AndroidApiLevel, NumberComparison.Less, 35, false)]
		[TestCase(DeviceNumberField.AndroidApiLevel, NumberComparison.LessOrEqual, 35, true)]
		[TestCase(DeviceNumberField.ShaderLevel, NumberComparison.Equal, 50, true)]
		[TestCase(DeviceNumberField.ShaderLevel, NumberComparison.NotEqual, 50, false)]
		[TestCase(DeviceNumberField.GraphicsMemoryMb, NumberComparison.Greater, 1024, false)]
		[TestCase(DeviceNumberField.SystemMemoryMb, NumberComparison.Greater, 2048, true)]
		public void Number_ComparesItsField(DeviceNumberField field, NumberComparison comparison, int value, bool expected)
		{
			var condition = new NumberCondition(field, comparison, value);
			Assert.AreEqual(expected, condition.Matches(MaliGles), condition.ToString());
			Assert.AreEqual(ConditionReach.Maybe, condition.Reach(Android));
		}

		[Test]
		public void Number_NewCondition_DoesNotMatchEveryDevice()
		{
			var fresh = new NumberCondition();
			Assert.AreEqual(DeviceNumberField.AndroidApiLevel, fresh.Field);
			Assert.AreEqual(NumberComparison.GreaterOrEqual, fresh.Comparison);
			Assert.AreEqual(NumberCondition.DefaultAndroidApiLevel, fresh.Value);
			Assert.IsTrue(fresh.Matches(MaliGles), "Android 15 (API 35).");

			var desktop = new DeviceDescription(GraphicsDeviceType.Direct3D12, "NVIDIA", "NVIDIA GeForce RTX 3060",
				"Direct3D 12 [level 12.1]", "System Product Name", 0, 50, 12000, 32000);
			Assert.IsFalse(fresh.Matches(desktop), "Desktops have API level 0.");
		}

		[Test]
		public void Text_SpacesAroundAlternatives_Warn()
		{
			Assert.IsNotNull(new TextCondition(DeviceTextField.Vendor, "ARM | Qualcomm").Warning);
			Assert.IsNull(new TextCondition(DeviceTextField.Vendor, "ARM|Qualcomm").Warning);
			Assert.IsNull(new TextCondition(DeviceTextField.Renderer, "Intel(R) UHD Graphics *").Warning);
		}

		[Test]
		public void AndroidApiLevel_LongNumbers_DoNotOverflow()
		{
			Assert.Greater(DeviceDescription.AndroidApiLevelOf("Android OS 99 / API-99999999999999 (x)"), 0);
		}

		[TestCase("Android OS 13 / API-33 (TKQ1.221114.001/V14.0.4.0.TKFEUXM)", 33)]
		[TestCase("Android OS 14 / API-34", 34)]
		[TestCase("Android OS 10 / API-29 (QP1A.190711.020/M919UVSGCTH1)", 29)]
		[TestCase("Windows 10  (10.0.19045) 64bit", 0)]
		[TestCase("API-", 0)]
		[TestCase("", 0)]
		[TestCase(null, 0)]
		public void AndroidApiLevel_IsReadFromTheOperatingSystemString(string operatingSystem, int expected)
		{
			Assert.AreEqual(expected, DeviceDescription.AndroidApiLevelOf(operatingSystem));
		}

		[Test]
		public void Current_DescribesThisMachine()
		{
			var current = DeviceDescription.Current;
			Assert.AreEqual(SystemInfo.graphicsDeviceType, current.Api);
			Assert.AreEqual(SystemInfo.graphicsDeviceName, current.Renderer);
			Assert.AreEqual(SystemInfo.graphicsDeviceVendor, current.Vendor);
			Assert.AreEqual(SystemInfo.graphicsDeviceVersion, current.Version);
			Assert.AreEqual(SystemInfo.deviceModel, current.Model);
			Assert.AreEqual(SystemInfo.graphicsShaderLevel, current.ShaderLevel);
			Assert.AreEqual(SystemInfo.systemMemorySize, current.SystemMemoryMb);
			Assert.AreEqual(SystemInfo.graphicsMemorySize, current.GraphicsMemoryMb);
			Assert.AreEqual(DeviceDescription.AndroidApiLevelOf(SystemInfo.operatingSystem), current.AndroidApiLevel);
		}
	}
}
