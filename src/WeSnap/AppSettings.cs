using System.Drawing;

namespace WeSnap
{
	internal sealed class AppSettings
	{
		public HotkeyBinding CaptureHotkey { get; set; }

		public HotkeyBinding TranslateHotkey { get; set; }

		public bool EnableWindowAutoDetect { get; set; }

		public bool ShowCopyNotification { get; set; }

		public bool AutoSaveEnabled { get; set; }

		public string AutoSaveDirectory { get; set; }

		public bool LaunchAtStartup { get; set; }

		public bool MagnifierUseHex { get; set; }

		public Color DefaultColor { get; set; }

		public int DefaultSizePreset { get; set; }

		public TranslateProviderType TranslateProvider { get; set; }

		public OcrModeType OcrMode { get; set; }

		public string TranslateTargetLang { get; set; }

		public string AiApiEndpoint { get; set; }

		public string AiApiKey { get; set; }

		public string AiModel { get; set; }

		public AppSettings()
		{
			CaptureHotkey = HotkeyBinding.DefaultCapture();
			TranslateHotkey = HotkeyBinding.DefaultTranslate();
			EnableWindowAutoDetect = true;
			ShowCopyNotification = true;
			AutoSaveEnabled = false;
			AutoSaveDirectory = string.Empty;
			LaunchAtStartup = false;
			MagnifierUseHex = true;
			DefaultColor = Color.FromArgb(250, 81, 81);
			DefaultSizePreset = 1;
			TranslateProvider = TranslateProviderType.FreeDefault;
			OcrMode = OcrModeType.SmartAuto;
			TranslateTargetLang = "auto";
			AiApiEndpoint = "https://api.openai.com/v1/chat/completions";
			AiApiKey = string.Empty;
			AiModel = "gpt-4o-mini";
		}

		public AppSettings Clone()
		{
			AppSettings appSettings = new AppSettings();
			appSettings.CaptureHotkey = ((CaptureHotkey != null) ? CaptureHotkey.Clone() : HotkeyBinding.DefaultCapture());
			appSettings.TranslateHotkey = ((TranslateHotkey != null) ? TranslateHotkey.Clone() : HotkeyBinding.DefaultTranslate());
			appSettings.EnableWindowAutoDetect = EnableWindowAutoDetect;
			appSettings.ShowCopyNotification = ShowCopyNotification;
			appSettings.AutoSaveEnabled = AutoSaveEnabled;
			appSettings.AutoSaveDirectory = AutoSaveDirectory ?? string.Empty;
			appSettings.LaunchAtStartup = LaunchAtStartup;
			appSettings.MagnifierUseHex = MagnifierUseHex;
			appSettings.DefaultColor = DefaultColor;
			appSettings.DefaultSizePreset = DefaultSizePreset;
			appSettings.TranslateProvider = TranslateProvider;
			appSettings.OcrMode = OcrMode;
			appSettings.TranslateTargetLang = TranslateTargetLang ?? "auto";
			appSettings.AiApiEndpoint = AiApiEndpoint ?? string.Empty;
			appSettings.AiApiKey = AiApiKey ?? string.Empty;
			appSettings.AiModel = AiModel ?? string.Empty;
			return appSettings;
		}
	}
}
