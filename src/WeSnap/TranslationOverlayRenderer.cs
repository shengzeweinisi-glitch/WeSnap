using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Windows.Forms;

namespace WeSnap
{
	internal static class TranslationOverlayRenderer
	{
		private static readonly string PreferredFontFamily = ResolveBestFontFamily();

		private static readonly string PreferredArabicFontFamily = ResolveBestArabicFontFamily();

		private static string ResolveBestArabicFontFamily()
		{
			string[] candidates = new string[]
			{
				"Segoe UI",
				"Tahoma",
				"Arial"
			};
			try
			{
				using (InstalledFontCollection fc = new InstalledFontCollection())
				{
					HashSet<string> installed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
					foreach (FontFamily fam in fc.Families)
					{
						installed.Add(fam.Name);
					}
					foreach (string name in candidates)
					{
						if (installed.Contains(name))
						{
							return name;
						}
					}
				}
			}
			catch
			{
			}
			return "Segoe UI";
		}

		private static string ResolveBestFontFamily()
		{
			string[] candidates = new string[]
			{
				"Noto Sans SC",
				"HarmonyOS Sans SC",
				"PingFang SC",
				"Microsoft YaHei",
				"Microsoft YaHei UI"
			};
			try
			{
				using (InstalledFontCollection fc = new InstalledFontCollection())
				{
					HashSet<string> installed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
					foreach (FontFamily fam in fc.Families)
					{
						installed.Add(fam.Name);
					}
					foreach (string name in candidates)
					{
						if (installed.Contains(name))
						{
							return name;
						}
					}
				}
			}
			catch
			{
			}
			return "Microsoft YaHei";
		}

		public static Bitmap RenderInPlace(Bitmap original, List<OcrTextBlock> blocks)
		{
			Bitmap output = new Bitmap(original.Width, original.Height, PixelFormat.Format32bppArgb);
			using (Graphics g = Graphics.FromImage(output))
			{
				g.DrawImageUnscaled(original, 0, 0);
				if (blocks == null || blocks.Count == 0)
				{
					return output;
				}

				g.SmoothingMode = SmoothingMode.HighQuality;
				g.PixelOffsetMode = PixelOffsetMode.HighQuality;

				List<RectangleF> coverRects = ComputeCoverRects(blocks, original.Width, original.Height);

				for (int i = 0; i < blocks.Count; i++)
				{
					OcrTextBlock blk = blocks[i];
					if (string.IsNullOrEmpty(blk.TranslatedText))
					{
						continue;
					}
					DrawBlockOverlay(g, blk, coverRects, i, original.Width, original.Height);
				}
			}
			return output;
		}

		private static List<RectangleF> ComputeCoverRects(List<OcrTextBlock> blocks, int imgW, int imgH)
		{
			List<RectangleF> rects = new List<RectangleF>(blocks.Count);
			for (int i = 0; i < blocks.Count; i++)
			{
				RectangleF b = blocks[i].Bounds;
				float padX = Math.Max(4f, Math.Min(8f, b.Height * 0.20f));
				float padY = Math.Max(3f, Math.Min(7f, b.Height * 0.20f));
				float x1 = Math.Max(1f, b.Left - padX);
				float y1 = Math.Max(1f, b.Top - padY);
				float x2 = Math.Min(imgW - 1f, b.Right + padX);
				float y2 = Math.Min(imgH - 1f, b.Bottom + padY);
				rects.Add(new RectangleF(x1, y1, Math.Max(16f, x2 - x1), Math.Max(18f, y2 - y1)));
			}

			// Allow graceful horizontal expansion into unobstructed right-side space when translated text needs more width
			for (int i = 0; i < blocks.Count; i++)
			{
				RectangleF r = rects[i];
				if (r.Height <= blocks[i].OriginalLineHeight * 1.9f)
				{
					float maxRight = imgW - 3f;
					for (int j = 0; j < rects.Count; j++)
					{
						if (i == j) continue;
						RectangleF o = rects[j];
						bool vOverlap = !(o.Bottom <= r.Top || o.Top >= r.Bottom);
						if (vOverlap && o.Left > r.Right)
						{
							maxRight = Math.Min(maxRight, o.Left - 4f);
						}
					}
					float desiredW = Math.Min(maxRight - r.Left, Math.Max(r.Width, r.Width * 1.35f));
					if (desiredW > r.Width)
					{
						rects[i] = new RectangleF(r.Left, r.Top, desiredW, r.Height);
					}
				}
			}

			return rects;
		}

		private static void DrawBlockOverlay(Graphics g, OcrTextBlock blk, List<RectangleF> allRects, int index, int imgW, int imgH)
		{
			RectangleF rect = allRects[index];
			bool isSingleLineOrig = rect.Height <= blk.OriginalLineHeight * 1.9f;
			bool isArabic = WindowsOcrService.ContainsArabic(blk.TranslatedText);
			FontStyle style = blk.IsBold ? FontStyle.Bold : FontStyle.Regular;

			// Compute natural optical font size (Arabic needs slightly larger em-size for visual balance)
			float ratio = isArabic ? 0.92f : 0.84f;
			float floorPx = isArabic ? 13.5f : 12.5f;
			float targetFontPx = MathUtil.Clamp(blk.OriginalLineHeight * ratio, floorPx, 40f);
			if (blk.OriginalLineHeight < 14f)
			{
				targetFontPx = MathUtil.Clamp(blk.OriginalLineHeight * (isArabic ? 0.98f : 0.90f), isArabic ? 12f : 11f, 15f);
			}

			int availW = Math.Max(16, (int)Math.Floor(rect.Width) - 4);
			int availH = Math.Max(16, (int)Math.Floor(rect.Height) - 2);

			// Compute max unobstructed downward expansion room (for multi-line paragraphs that need comfortable line spacing)
			float maxBottom = imgH - 2f;
			for (int j = 0; j < allRects.Count; j++)
			{
				if (j == index) continue;
				RectangleF o = allRects[j];
				bool hOverlap = !(o.Right <= rect.Left || o.Left >= rect.Right);
				if (hOverlap && o.Top > rect.Bottom - 2f)
				{
					maxBottom = Math.Min(maxBottom, o.Top - 3f);
				}
			}
			int extraVerticalRoom = Math.Max(0, Math.Min(28, (int)Math.Floor(maxBottom - rect.Bottom)));

			float chosenSize = targetFontPx;
			List<string> chosenLines = null;
			int chosenLineStep = 18;

			float minFontPx = isArabic ? 11.5f : (isSingleLineOrig ? 11f : 11.5f);
			for (float sz = targetFontPx; sz >= minFontPx; sz -= 0.75f)
			{
				using (Font testFont = CreateFont(sz, style, isArabic))
				{
					List<string> lines = WrapText(g, blk.TranslatedText, testFont, availW);
					int singleH = MeasureLineHeight(g, testFont, isArabic);
					int step = (lines.Count > 1)
						? Math.Max(singleH + 2, (int)Math.Round(sz * (isArabic ? 1.42f : 1.38f)))
						: singleH;
					int totalH = (lines.Count == 1) ? singleH : ((lines.Count - 1) * step + singleH);

					bool fitsCurrent = totalH <= availH + 2;
					bool fitsExpanded = !isSingleLineOrig && totalH <= availH + extraVerticalRoom;
					if (fitsCurrent || fitsExpanded)
					{
						chosenSize = sz;
						chosenLines = lines;
						chosenLineStep = step;
						if (totalH > availH + 2 && fitsExpanded)
						{
							int grow = totalH - availH + 4;
							rect = new RectangleF(rect.X, rect.Y, rect.Width, rect.Height + grow);
							allRects[index] = rect;
							availH = (int)Math.Floor(rect.Height) - 2;
						}
						break;
					}
				}
			}

			if (chosenLines == null)
			{
				chosenSize = minFontPx;
				using (Font minFont = CreateFont(chosenSize, style, isArabic))
				{
					chosenLines = WrapText(g, blk.TranslatedText, minFont, availW);
					int singleH = MeasureLineHeight(g, minFont, isArabic);
					chosenLineStep = Math.Max(singleH + 1, (int)Math.Round(chosenSize * 1.28f));
				}
			}

			// 100% opaque local background fill completely erases original text with zero ghosting
			Color bgColor = Color.FromArgb(255, blk.BackgroundColor.R, blk.BackgroundColor.G, blk.BackgroundColor.B);
			float radius = Math.Min(3f, Math.Min(rect.Width, rect.Height) * 0.16f);
			using (GraphicsPath path = AppIconFactory.CreateRoundedRect(rect, radius))
			using (SolidBrush bgBrush = new SolidBrush(bgColor))
			{
				g.FillPath(bgBrush, path);
			}

			// Render text using native Windows ClearType (TextRenderer.DrawText) with RTL support for Arabic
			using (Font finalFont = CreateFont(chosenSize, style, isArabic))
			{
				int lineH = MeasureLineHeight(g, finalFont, isArabic);
				int totalTextH = (chosenLines.Count <= 1)
					? lineH
					: ((chosenLines.Count - 1) * chosenLineStep + lineH);

				int startX = (int)Math.Round(rect.X) + 2;
				int startY = (int)Math.Round(rect.Y) + Math.Max(1, ((int)Math.Floor(rect.Height) - totalTextH) / 2);
				int drawW = Math.Max(14, (int)Math.Floor(rect.Width) - 4);

				TextFormatFlags flags = (isArabic ? (TextFormatFlags.Right | TextFormatFlags.RightToLeft) : TextFormatFlags.Left)
					| TextFormatFlags.Top
					| TextFormatFlags.NoPrefix
					| TextFormatFlags.NoPadding
					| TextFormatFlags.EndEllipsis
					| TextFormatFlags.SingleLine;

				for (int i = 0; i < chosenLines.Count; i++)
				{
					int ly = startY + i * chosenLineStep;
					if (ly > rect.Bottom - 4)
					{
						break;
					}
					Rectangle lineRect = new Rectangle(startX, ly, drawW, lineH + 4);
					TextRenderer.DrawText(g, chosenLines[i], finalFont, lineRect, blk.ForegroundColor, bgColor, flags);
				}
			}
		}

		private static Font CreateFont(float pixelSize, FontStyle style, bool isArabic)
		{
			string family = isArabic ? PreferredArabicFontFamily : PreferredFontFamily;
			return new Font(family, pixelSize, style, GraphicsUnit.Pixel);
		}

		private static int MeasureLineHeight(Graphics g, Font font, bool isArabic)
		{
			string sample = isArabic ? "العربية Ag" : "中文Ag";
			Size sz = TextRenderer.MeasureText(g, sample, font, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
			return Math.Max(10, sz.Height);
		}

		private static int MeasureTextWidth(Graphics g, string text, Font font)
		{
			if (string.IsNullOrEmpty(text))
			{
				return 0;
			}
			Size sz = TextRenderer.MeasureText(g, text, font, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
			return sz.Width;
		}

		private static List<string> WrapText(Graphics g, string text, Font font, int maxWidth)
		{
			List<string> lines = new List<string>();
			if (string.IsNullOrEmpty(text))
			{
				return lines;
			}

			string normalized = text.Replace("\r\n", "\n").Replace("\r", "\n");
			string[] rawParas = normalized.Split('\n');

			foreach (string para in rawParas)
			{
				string trimmed = para.Trim();
				if (trimmed.Length == 0)
				{
					continue;
				}
				if (MeasureTextWidth(g, trimmed, font) <= maxWidth)
				{
					lines.Add(trimmed);
					continue;
				}

				int start = 0;
				while (start < trimmed.Length)
				{
					int len = FindMaxFitLength(g, trimmed, start, font, maxWidth);
					if (len <= 0)
					{
						len = 1;
					}

					// Prefer breaking cleanly at a space for Latin or Arabic words instead of splitting mid-word
					if (start + len < trimmed.Length)
					{
						char endChar = trimmed[start + len - 1];
						char nextChar = trimmed[start + len];
						if ((IsLatinWordChar(endChar) && IsLatinWordChar(nextChar))
							|| (WindowsOcrService.IsArabicChar(endChar) && WindowsOcrService.IsArabicChar(nextChar)))
						{
							int lastSpace = trimmed.LastIndexOf(' ', start + len - 1, len);
							if (lastSpace > start + len / 3)
							{
								len = lastSpace - start;
							}
						}
						// Avoid starting the next line with closing punctuation
						if (len > 2 && IsNoLineStartPunct(trimmed[start + len]))
						{
							len--;
						}
					}

					string chunk = trimmed.Substring(start, len).TrimEnd();
					if (chunk.Length > 0)
					{
						lines.Add(chunk);
					}
					start += len;
					while (start < trimmed.Length && trimmed[start] == ' ')
					{
						start++;
					}
				}
			}

			if (lines.Count == 0)
			{
				lines.Add(text);
			}
			return lines;
		}

		private static int FindMaxFitLength(Graphics g, string text, int start, Font font, int maxWidth)
		{
			int remain = text.Length - start;
			int lo = 1;
			int hi = remain;
			int best = 1;
			while (lo <= hi)
			{
				int mid = (lo + hi) / 2;
				int w = MeasureTextWidth(g, text.Substring(start, mid), font);
				if (w <= maxWidth)
				{
					best = mid;
					lo = mid + 1;
				}
				else
				{
					hi = mid - 1;
				}
			}
			return best;
		}

		private static bool IsLatinWordChar(char c)
		{
			return (c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || c == '-' || c == '+';
		}

		private static bool IsNoLineStartPunct(char c)
		{
			return c == '。' || c == '，' || c == '、' || c == '；' || c == '：' || c == '！' || c == '？'
				|| c == '）' || c == '》' || c == '」' || c == '”' || c == '.' || c == ',' || c == '!' || c == '?'
				|| c == '،' || c == '؛' || c == '؟';
		}
	}
}
