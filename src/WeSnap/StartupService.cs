using System.Windows.Forms;
using Microsoft.Win32;

namespace WeSnap
{
	internal static class StartupService
	{
		private const string RunKey = "Software\\Microsoft\\Windows\\CurrentVersion\\Run";

		private const string ValueName = "WeSnap";

		public static bool IsEnabled()
		{
			try
			{
				using (RegistryKey registryKey = Registry.CurrentUser.OpenSubKey("Software\\Microsoft\\Windows\\CurrentVersion\\Run", false))
				{
					if (registryKey == null)
					{
						return false;
					}
					string value = registryKey.GetValue("WeSnap") as string;
					return !string.IsNullOrEmpty(value);
				}
			}
			catch
			{
				return false;
			}
		}

		public static void SetEnabled(bool enabled)
		{
			try
			{
				using (RegistryKey registryKey = Registry.CurrentUser.OpenSubKey("Software\\Microsoft\\Windows\\CurrentVersion\\Run", true))
				{
					if (registryKey != null)
					{
						if (enabled)
						{
							registryKey.SetValue("WeSnap", "\"" + Application.ExecutablePath + "\"");
						}
						else
						{
							registryKey.DeleteValue("WeSnap", false);
						}
					}
				}
			}
			catch
			{
			}
		}
	}
}
