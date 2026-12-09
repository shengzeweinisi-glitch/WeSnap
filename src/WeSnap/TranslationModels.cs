using System.Collections.Generic;
using System.Drawing;

namespace WeSnap
{
	internal enum TranslateProviderType
	{
		FreeDefault = 0,
		OpenAICompatible = 1,
		Gemini = 2
	}

	internal enum OcrModeType
	{
		SmartAuto = 0,
		CloudMultiLang = 1,
		LocalWindowsOnly = 2
	}

	internal sealed class OcrTextBlock
	{
		public RectangleF Bounds { get; set; }

		public string OriginalText { get; set; }

		public string TranslatedText { get; set; }

		public Color BackgroundColor { get; set; }

		public Color ForegroundColor { get; set; }

		public bool IsBold { get; set; }

		public float OriginalLineHeight { get; set; }

		public OcrTextBlock()
		{
			OriginalText = string.Empty;
			TranslatedText = string.Empty;
			BackgroundColor = Color.White;
			ForegroundColor = Color.FromArgb(24, 26, 31);
			OriginalLineHeight = 16f;
		}
	}

	internal sealed class TranslationResult
	{
		public bool Success { get; set; }

		public List<OcrTextBlock> Blocks { get; set; }

		public string DetectedSourceLang { get; set; }

		public string TargetLang { get; set; }

		public string ProviderUsed { get; set; }

		public string ErrorMessage { get; set; }

		public TranslationResult()
		{
			Blocks = new List<OcrTextBlock>();
			DetectedSourceLang = string.Empty;
			TargetLang = string.Empty;
			ProviderUsed = string.Empty;
			ErrorMessage = string.Empty;
		}

		public string GetFullOriginalText()
		{
			List<string> lines = new List<string>();
			foreach (OcrTextBlock block in Blocks)
			{
				if (!string.IsNullOrEmpty(block.OriginalText))
				{
					lines.Add(block.OriginalText.Trim());
				}
			}
			return string.Join("\r\n", lines.ToArray());
		}

		public string GetFullTranslatedText()
		{
			List<string> lines = new List<string>();
			foreach (OcrTextBlock block in Blocks)
			{
				if (!string.IsNullOrEmpty(block.TranslatedText))
				{
					lines.Add(block.TranslatedText.Trim());
				}
			}
			return string.Join("\r\n", lines.ToArray());
		}
	}
}
