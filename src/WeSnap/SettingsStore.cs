using System;
using System.Drawing;
using System.IO;
using System.Text;

namespace WeSnap
{
	internal sealed class SettingsStore
	{
		private readonly string _filePath;

		public SettingsStore()
		{
			string folderPath = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
			_filePath = Path.Combine(Path.Combine(folderPath, "WeSnap"), "settings.ini");
		}

		public AppSettings Load()
		{
			AppSettings appSettings = new AppSettings();
			try
			{
				if (!File.Exists(_filePath))
				{
					return appSettings;
				}
				string[] lines = File.ReadAllLines(_filePath, Encoding.UTF8);
				foreach (string text in lines)
				{
					int num = text.IndexOf('=');
					if (num <= 0)
					{
						continue;
					}
					string key = text.Substring(0, num).Trim();
					string val = text.Substring(num + 1).Trim();
					int intVal;
					uint uintVal;
					bool boolVal;
					switch (key)
					{
					case "HotkeyModifiers":
						if (uint.TryParse(val, out uintVal))
						{
							appSettings.CaptureHotkey.Modifiers = (HotkeyModifiers)uintVal;
						}
						break;
					case "HotkeyVirtualKey":
						if (int.TryParse(val, out intVal))
						{
							appSettings.CaptureHotkey.VirtualKey = intVal;
						}
						break;
					case "TranslateHotkeyModifiers":
						if (uint.TryParse(val, out uintVal))
						{
							appSettings.TranslateHotkey.Modifiers = (HotkeyModifiers)uintVal;
						}
						break;
					case "TranslateHotkeyVirtualKey":
						if (int.TryParse(val, out intVal))
						{
							appSettings.TranslateHotkey.VirtualKey = intVal;
						}
						break;
					case "EnableWindowAutoDetect":
						if (bool.TryParse(val, out boolVal))
						{
							appSettings.EnableWindowAutoDetect = boolVal;
						}
						break;
					case "ShowCopyNotification":
						if (bool.TryParse(val, out boolVal))
						{
							appSettings.ShowCopyNotification = boolVal;
						}
						break;
					case "AutoSaveEnabled":
						if (bool.TryParse(val, out boolVal))
						{
							appSettings.AutoSaveEnabled = boolVal;
						}
						break;
					case "AutoSaveDirectory":
						appSettings.AutoSaveDirectory = val;
						break;
					case "LaunchAtStartup":
						if (bool.TryParse(val, out boolVal))
						{
							appSettings.LaunchAtStartup = boolVal;
						}
						break;
					case "MagnifierUseHex":
						if (bool.TryParse(val, out boolVal))
						{
							appSettings.MagnifierUseHex = boolVal;
						}
						break;
					case "DefaultColorArgb":
						if (int.TryParse(val, out intVal))
						{
							appSettings.DefaultColor = Color.FromArgb(intVal);
						}
						break;
					case "DefaultSizePreset":
						if (int.TryParse(val, out intVal))
						{
							appSettings.DefaultSizePreset = MathUtil.Clamp(intVal, 0, 2);
						}
						break;
					case "TranslateProvider":
						if (int.TryParse(val, out intVal))
						{
							appSettings.TranslateProvider = (TranslateProviderType)MathUtil.Clamp(intVal, 0, 2);
						}
						break;
					case "OcrMode":
						if (int.TryParse(val, out intVal))
						{
							appSettings.OcrMode = (OcrModeType)MathUtil.Clamp(intVal, 0, 2);
						}
						break;
					case "TranslateTargetLang":
						if (!string.IsNullOrEmpty(val))
						{
							appSettings.TranslateTargetLang = val;
						}
						break;
					case "AiApiEndpoint":
						appSettings.AiApiEndpoint = val;
						break;
					case "AiApiKey":
						appSettings.AiApiKey = val;
						break;
					case "AiModel":
						appSettings.AiModel = val;
						break;
					}
				}
				if (!appSettings.CaptureHotkey.IsValid())
				{
					appSettings.CaptureHotkey = HotkeyBinding.DefaultCapture();
				}
				if (!appSettings.TranslateHotkey.IsValid())
				{
					appSettings.TranslateHotkey = HotkeyBinding.DefaultTranslate();
				}
			}
			catch
			{
			}
			return appSettings;
		}

		public void Save(AppSettings s)
		{
			try
			{
				string directoryName = Path.GetDirectoryName(_filePath);
				if (!string.IsNullOrEmpty(directoryName))
				{
					Directory.CreateDirectory(directoryName);
				}
				StringBuilder sb = new StringBuilder();
				sb.AppendLine("HotkeyModifiers=" + (uint)s.CaptureHotkey.Modifiers);
				sb.AppendLine("HotkeyVirtualKey=" + s.CaptureHotkey.VirtualKey);
				sb.AppendLine("TranslateHotkeyModifiers=" + (uint)s.TranslateHotkey.Modifiers);
				sb.AppendLine("TranslateHotkeyVirtualKey=" + s.TranslateHotkey.VirtualKey);
				sb.AppendLine("EnableWindowAutoDetect=" + s.EnableWindowAutoDetect);
				sb.AppendLine("ShowCopyNotification=" + s.ShowCopyNotification);
				sb.AppendLine("AutoSaveEnabled=" + s.AutoSaveEnabled);
				sb.AppendLine("AutoSaveDirectory=" + (s.AutoSaveDirectory ?? string.Empty));
				sb.AppendLine("LaunchAtStartup=" + s.LaunchAtStartup);
				sb.AppendLine("MagnifierUseHex=" + s.MagnifierUseHex);
				sb.AppendLine("DefaultColorArgb=" + s.DefaultColor.ToArgb());
				sb.AppendLine("DefaultSizePreset=" + s.DefaultSizePreset);
				sb.AppendLine("TranslateProvider=" + (int)s.TranslateProvider);
				sb.AppendLine("OcrMode=" + (int)s.OcrMode);
				sb.AppendLine("TranslateTargetLang=" + (s.TranslateTargetLang ?? "auto"));
				sb.AppendLine("AiApiEndpoint=" + (s.AiApiEndpoint ?? string.Empty));
				sb.AppendLine("AiApiKey=" + (s.AiApiKey ?? string.Empty));
				sb.AppendLine("AiModel=" + (s.AiModel ?? string.Empty));
				File.WriteAllText(_filePath, sb.ToString(), Encoding.UTF8);
			}
			catch
			{
			}
		}
	}
}
