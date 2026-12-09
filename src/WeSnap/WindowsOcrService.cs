using System;
using System.Collections;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;

namespace WeSnap
{
	internal static class WindowsOcrService
	{
		public sealed class ExternalOcrLine
		{
			public RectangleF Bounds;

			public string Text;
		}

		private sealed class RawOcrLine
		{
			public RectangleF Bounds;

			public string Text;
		}

		private static MethodInfo _asTaskGeneric;

		private static readonly object _initLock = new object();

		private static MethodInfo GetAsTaskGeneric()
		{
			if (_asTaskGeneric != null)
			{
				return _asTaskGeneric;
			}
			lock (_initLock)
			{
				if (_asTaskGeneric != null)
				{
					return _asTaskGeneric;
				}
				Type extType = typeof(System.WindowsRuntimeSystemExtensions);
				MethodInfo[] methods = extType.GetMethods(BindingFlags.Public | BindingFlags.Static);
				foreach (MethodInfo m in methods)
				{
					if (m.Name == "AsTask" && m.IsGenericMethodDefinition)
					{
						ParameterInfo[] ps = m.GetParameters();
						if (ps.Length == 1 && ps[0].ParameterType.Name.StartsWith("IAsyncOperation`1"))
						{
							_asTaskGeneric = m;
							break;
						}
					}
				}
				return _asTaskGeneric;
			}
		}

		private static object AwaitWinRt(object winRtOp, Type resultType)
		{
			MethodInfo generic = GetAsTaskGeneric();
			if (generic == null)
			{
				throw new InvalidOperationException("当前系统缺少 System.Runtime.WindowsRuntime 支持。");
			}
			MethodInfo asTask = generic.MakeGenericMethod(resultType);
			Task task = (Task)asTask.Invoke(null, new object[] { winRtOp });
			task.Wait();
			PropertyInfo resProp = task.GetType().GetProperty("Result");
			return resProp.GetValue(task, null);
		}

		public static List<OcrTextBlock> Recognize(Bitmap sourceBitmap)
		{
			List<OcrTextBlock> resultBlocks = new List<OcrTextBlock>();
			if (sourceBitmap == null || sourceBitmap.Width < 4 || sourceBitmap.Height < 4)
			{
				return resultBlocks;
			}

			float scale = 1f;
			int maxDim = Math.Max(sourceBitmap.Width, sourceBitmap.Height);
			if (maxDim <= 1400)
			{
				scale = 2f;
			}
			else if (maxDim <= 2000)
			{
				scale = 1.5f;
			}

			string tempPath = Path.Combine(Path.GetTempPath(), "wesnap_ocr_" + Guid.NewGuid().ToString("N") + ".png");
			try
			{
				if (Math.Abs(scale - 1f) > 0.05f)
				{
					int sw = Math.Max(1, (int)Math.Round(sourceBitmap.Width * scale));
					int sh = Math.Max(1, (int)Math.Round(sourceBitmap.Height * scale));
					using (Bitmap scaled = new Bitmap(sw, sh, PixelFormat.Format32bppArgb))
					{
						using (Graphics g = Graphics.FromImage(scaled))
						{
							g.InterpolationMode = InterpolationMode.HighQualityBicubic;
							g.PixelOffsetMode = PixelOffsetMode.HighQuality;
							g.SmoothingMode = SmoothingMode.HighQuality;
							g.DrawImage(sourceBitmap, new Rectangle(0, 0, sw, sh), new Rectangle(0, 0, sourceBitmap.Width, sourceBitmap.Height), GraphicsUnit.Pixel);
						}
						scaled.Save(tempPath, ImageFormat.Png);
					}
				}
				else
				{
					sourceBitmap.Save(tempPath, ImageFormat.Png);
				}

				List<RawOcrLine> rawLines = RunWinRtOcr(tempPath, scale);
				if (rawLines.Count == 0)
				{
					return resultBlocks;
				}

				List<OcrTextBlock> merged = MergeLinesIntoBlocks(rawLines, sourceBitmap.Width, sourceBitmap.Height);
				foreach (OcrTextBlock block in merged)
				{
					SampleBlockColors(sourceBitmap, block);
				}
				return merged;
			}
			finally
			{
				try
				{
					if (File.Exists(tempPath))
					{
						File.Delete(tempPath);
					}
				}
				catch
				{
				}
			}
		}

		private static List<RawOcrLine> RunWinRtOcr(string imagePath, float scale)
		{
			List<RawOcrLine> lines = new List<RawOcrLine>();

			Type storageFileType = Type.GetType("Windows.Storage.StorageFile, Windows.Storage, ContentType=WindowsRuntime");
			Type fileAccessModeType = Type.GetType("Windows.Storage.FileAccessMode, Windows.Storage, ContentType=WindowsRuntime");
			Type randomAccessStreamType = Type.GetType("Windows.Storage.Streams.IRandomAccessStream, Windows.Storage, ContentType=WindowsRuntime");
			Type bitmapDecoderType = Type.GetType("Windows.Graphics.Imaging.BitmapDecoder, Windows.Graphics, ContentType=WindowsRuntime");
			Type softwareBitmapType = Type.GetType("Windows.Graphics.Imaging.SoftwareBitmap, Windows.Graphics, ContentType=WindowsRuntime");
			Type ocrEngineType = Type.GetType("Windows.Media.Ocr.OcrEngine, Windows.Media, ContentType=WindowsRuntime");
			Type ocrResultType = Type.GetType("Windows.Media.Ocr.OcrResult, Windows.Media, ContentType=WindowsRuntime");

			if (ocrEngineType == null || bitmapDecoderType == null || storageFileType == null)
			{
				throw new InvalidOperationException("当前 Windows 系统不支持内置 WinRT OCR 引擎。");
			}

			object engine = ocrEngineType.GetMethod("TryCreateFromUserProfileLanguages").Invoke(null, null);
			List<object> candidateEngines = new List<object>();
			if (engine != null)
			{
				candidateEngines.Add(engine);
			}
			IEnumerable avail = (IEnumerable)ocrEngineType.GetProperty("AvailableRecognizerLanguages").GetValue(null, null);
			if (avail != null)
			{
				MethodInfo tryLang = ocrEngineType.GetMethod("TryCreateFromLanguage");
				foreach (object lang in avail)
				{
					string tag = (string)lang.GetType().GetProperty("LanguageTag").GetValue(lang, null);
					if (engine != null && tag != null && tag.StartsWith("zh", StringComparison.OrdinalIgnoreCase))
					{
						continue;
					}
					object alt = tryLang.Invoke(null, new object[] { lang });
					if (alt != null)
					{
						candidateEngines.Add(alt);
					}
				}
			}

			if (candidateEngines.Count == 0)
			{
				throw new InvalidOperationException("未找到可用的 Windows OCR 语言包，请在 Windows 设置中安装语言包，或切换至云端/AI 识别。");
			}

			IDisposable streamDisp = null;
			IDisposable softBmpDisp = null;
			try
			{
				object fileOp = storageFileType.GetMethod("GetFileFromPathAsync").Invoke(null, new object[] { imagePath });
				object file = AwaitWinRt(fileOp, storageFileType);

				object readEnum = Enum.Parse(fileAccessModeType, "Read");
				object streamOp = storageFileType.GetMethod("OpenAsync", new Type[] { fileAccessModeType }).Invoke(file, new object[] { readEnum });
				object stream = AwaitWinRt(streamOp, randomAccessStreamType);
				streamDisp = stream as IDisposable;

				object decOp = bitmapDecoderType.GetMethod("CreateAsync", new Type[] { randomAccessStreamType }).Invoke(null, new object[] { stream });
				object decoder = AwaitWinRt(decOp, bitmapDecoderType);

				object bmpOp = bitmapDecoderType.GetMethod("GetSoftwareBitmapAsync", Type.EmptyTypes).Invoke(decoder, null);
				object softBmp = AwaitWinRt(bmpOp, softwareBitmapType);
				softBmpDisp = softBmp as IDisposable;

				MethodInfo recognizeMethod = ocrEngineType.GetMethod("RecognizeAsync");
				int bestScore = -1;
				List<RawOcrLine> bestLines = lines;

				foreach (object eng in candidateEngines)
				{
					object recOp = recognizeMethod.Invoke(eng, new object[] { softBmp });
					object ocrResult = AwaitWinRt(recOp, ocrResultType);
					List<RawOcrLine> curLines = ExtractLinesFromResult(ocrResult, ocrResultType, scale);
					int score = ScoreRecognizedLines(curLines);
					if (score > bestScore)
					{
						bestScore = score;
						bestLines = curLines;
					}
				}
				lines = bestLines;
			}
			finally
			{
				if (softBmpDisp != null)
				{
					try { softBmpDisp.Dispose(); } catch { }
				}
				if (streamDisp != null)
				{
					try { streamDisp.Dispose(); } catch { }
				}
			}

			return lines;
		}

		private static List<RawOcrLine> ExtractLinesFromResult(object ocrResult, Type ocrResultType, float scale)
		{
			List<RawOcrLine> lines = new List<RawOcrLine>();
			IEnumerable ocrLines = (IEnumerable)ocrResultType.GetProperty("Lines").GetValue(ocrResult, null);
			if (ocrLines == null)
			{
				return lines;
			}
			foreach (object line in ocrLines)
			{
				string rawText = (string)line.GetType().GetProperty("Text").GetValue(line, null);
				string cleanText = NormalizeOcrText(rawText);
				if (string.IsNullOrEmpty(cleanText))
				{
					continue;
				}

				IEnumerable words = (IEnumerable)line.GetType().GetProperty("Words").GetValue(line, null);
				float minX = float.MaxValue;
				float minY = float.MaxValue;
				float maxX = float.MinValue;
				float maxY = float.MinValue;
				bool hasWord = false;

				if (words != null)
				{
					foreach (object w in words)
					{
						object rectObj = w.GetType().GetProperty("BoundingRect").GetValue(w, null);
						if (rectObj != null)
						{
							Type rt = rectObj.GetType();
							float x = Convert.ToSingle(rt.GetProperty("X").GetValue(rectObj, null));
							float y = Convert.ToSingle(rt.GetProperty("Y").GetValue(rectObj, null));
							float rw = Convert.ToSingle(rt.GetProperty("Width").GetValue(rectObj, null));
							float rh = Convert.ToSingle(rt.GetProperty("Height").GetValue(rectObj, null));
							if (x < minX) minX = x;
							if (y < minY) minY = y;
							if (x + rw > maxX) maxX = x + rw;
							if (y + rh > maxY) maxY = y + rh;
							hasWord = true;
						}
					}
				}

				if (hasWord && maxX > minX && maxY > minY)
				{
					lines.Add(new RawOcrLine
					{
						Bounds = new RectangleF(minX / scale, minY / scale, (maxX - minX) / scale, (maxY - minY) / scale),
						Text = cleanText
					});
				}
			}
			return lines;
		}

		public static List<string> GetInstalledOcrLanguageTags()
		{
			List<string> tags = new List<string>();
			try
			{
				Type ocrEngineType = Type.GetType("Windows.Media.Ocr.OcrEngine, Windows.Media, ContentType=WindowsRuntime");
				if (ocrEngineType == null) return tags;
				IEnumerable avail = (IEnumerable)ocrEngineType.GetProperty("AvailableRecognizerLanguages").GetValue(null, null);
				if (avail != null)
				{
					foreach (object lang in avail)
					{
						string tag = (string)lang.GetType().GetProperty("LanguageTag").GetValue(lang, null);
						if (!string.IsNullOrEmpty(tag))
						{
							tags.Add(tag);
						}
					}
				}
			}
			catch
			{
			}
			return tags;
		}

		private static int ScoreRecognizedLines(List<RawOcrLine> lines)
		{
			if (lines == null || lines.Count == 0)
			{
				return 0;
			}
			List<OcrTextBlock> tmp = new List<OcrTextBlock>(lines.Count);
			foreach (RawOcrLine l in lines)
			{
				tmp.Add(new OcrTextBlock { OriginalText = l.Text });
			}
			if (IsLikelyNoise(tmp))
			{
				return 0;
			}
			int score = 0;
			foreach (RawOcrLine l in lines)
			{
				foreach (char c in l.Text)
				{
					if (IsArabicChar(c))
					{
						score += 3;
					}
					else if (IsCjkOrFullWidth(c) && !IsBareRadicalOrRareGlyph(c))
					{
						score += 2;
					}
					else if (char.IsLetterOrDigit(c))
					{
						score += 1;
					}
				}
			}
			return score;
		}

		public static bool IsArabicChar(char c)
		{
			return (c >= '\u0600' && c <= '\u06FF')
				|| (c >= '\u0750' && c <= '\u077F')
				|| (c >= '\u08A0' && c <= '\u08FF')
				|| (c >= '\uFB50' && c <= '\uFDFF')
				|| (c >= '\uFE70' && c <= '\uFEFF');
		}

		public static bool ContainsArabic(string text)
		{
			if (string.IsNullOrEmpty(text))
			{
				return false;
			}
			for (int i = 0; i < text.Length; i++)
			{
				if (IsArabicChar(text[i]))
				{
					return true;
				}
			}
			return false;
		}

		private static bool IsBareRadicalOrRareGlyph(char c)
		{
			switch (c)
			{
				case '丨': case '亅': case '丿': case '乚': case '乛': case '亠':
				case '冫': case '凵': case '刂': case '勹': case '匚': case '匸':
				case '卩': case '厶': case '廴': case '彐': case '彡': case '彳':
				case '丬': case '艹': case '辶': case '阝': case '亻': case '氵':
				case '讠': case '纟': case '钅': case '灬': case '牜': case '犭':
				case '疒': case '衤': case '忄': case '扌': case '耂': case '罒':
				case '宀': case '冖': case '广': case '尸': case '卪': case '丷':
				case '乁': case '乄': case '乜': case '丩': case '丯': case '丱':
					return true;
				default:
					return false;
			}
		}

		private static int GetCharClass(char c)
		{
			if (IsArabicChar(c)) return 4;
			if (c >= '\u4E00' && c <= '\u9FFF') return 1;
			if ((c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z')) return 2;
			if (c >= '0' && c <= '9') return 3;
			return 0; // punctuation / symbol / diacritic
		}

		public static bool IsLikelyNoise(List<OcrTextBlock> blocks)
		{
			if (blocks == null || blocks.Count == 0)
			{
				return true;
			}
			int validChars = 0;
			int totalNonSpace = 0;
			int punctOrSymbol = 0;
			int bareRadicals = 0;
			int classTransitions = 0;
			int adjacentPairs = 0;
			int normalWordRuns = 0;
			int arabicChars = 0;

			foreach (OcrTextBlock b in blocks)
			{
				if (string.IsNullOrEmpty(b.OriginalText)) continue;
				string s = b.OriginalText;

				// Count clean multi-char normal runs (either >=3 consecutive lowercase letters, or >=2 consecutive non-radical CJK chars)
				int lowerRun = 0;
				int cjkRun = 0;
				int prevCls = -1;

				for (int i = 0; i < s.Length; i++)
				{
					char c = s[i];
					if (char.IsWhiteSpace(c))
					{
						if (lowerRun >= 3) normalWordRuns++;
						if (cjkRun >= 2) normalWordRuns++;
						lowerRun = 0;
						cjkRun = 0;
						prevCls = -1;
						continue;
					}
					totalNonSpace++;
					if (IsArabicChar(c))
					{
						arabicChars++;
					}
					int cls = GetCharClass(c);
					if (prevCls >= 0)
					{
						adjacentPairs++;
						if (cls != prevCls)
						{
							classTransitions++;
						}
					}
					prevCls = cls;

					if (cls == 1)
					{
						if (IsBareRadicalOrRareGlyph(c))
						{
							bareRadicals++;
							if (cjkRun >= 2) normalWordRuns++;
							cjkRun = 0;
						}
						else
						{
							validChars++;
							cjkRun++;
						}
						if (lowerRun >= 3) normalWordRuns++;
						lowerRun = 0;
					}
					else if (cls == 2)
					{
						validChars++;
						if (c >= 'a' && c <= 'z') lowerRun++;
						else { if (lowerRun >= 3) normalWordRuns++; lowerRun = 0; }
						if (cjkRun >= 2) normalWordRuns++;
						cjkRun = 0;
					}
					else if (cls == 3 || cls == 4)
					{
						validChars++;
						if (lowerRun >= 3) normalWordRuns++;
						if (cjkRun >= 2) normalWordRuns++;
						lowerRun = 0;
						cjkRun = 0;
					}
					else
					{
						punctOrSymbol++;
						if (lowerRun >= 3) normalWordRuns++;
						if (cjkRun >= 2) normalWordRuns++;
						lowerRun = 0;
						cjkRun = 0;
					}
				}
				if (lowerRun >= 3) normalWordRuns++;
				if (cjkRun >= 2) normalWordRuns++;
			}

			if (arabicChars >= 2)
			{
				return false;
			}
			if (validChars < 2)
			{
				return true;
			}
			// Bare CJK radicals + noisy symbols/mixed scripts = classic zh-Hans OCR hallucinating on Arabic/foreign script
			if (bareRadicals >= 2 && normalWordRuns == 0)
			{
				return true;
			}
			if (totalNonSpace >= 6 && bareRadicals >= 1 && (double)punctOrSymbol / (double)totalNonSpace >= 0.25)
			{
				return true;
			}
			if (totalNonSpace >= 6 && (double)punctOrSymbol / (double)totalNonSpace >= 0.40 && normalWordRuns == 0)
			{
				return true;
			}
			if (adjacentPairs >= 8 && normalWordRuns == 0 && (double)classTransitions / (double)adjacentPairs >= 0.55)
			{
				return true;
			}
			return false;
		}

		public static List<OcrTextBlock> BuildBlocksFromExternal(List<ExternalOcrLine> extLines, Bitmap sourceBitmap)
		{
			List<RawOcrLine> raw = new List<RawOcrLine>();
			if (extLines != null)
			{
				foreach (ExternalOcrLine el in extLines)
				{
					if (el != null && !string.IsNullOrEmpty(el.Text) && el.Bounds.Width > 2f && el.Bounds.Height > 2f)
					{
						raw.Add(new RawOcrLine
						{
							Bounds = el.Bounds,
							Text = el.Text.Trim()
						});
					}
				}
			}
			if (raw.Count == 0)
			{
				return new List<OcrTextBlock>();
			}
			List<OcrTextBlock> merged = MergeLinesIntoBlocks(raw, sourceBitmap.Width, sourceBitmap.Height);
			foreach (OcrTextBlock blk in merged)
			{
				SampleBlockColors(sourceBitmap, blk);
			}
			return merged;
		}

		public static string NormalizeOcrText(string input)
		{
			if (string.IsNullOrEmpty(input))
			{
				return string.Empty;
			}
			string s = input.Trim();
			StringBuilder sb = new StringBuilder(s.Length);
			for (int i = 0; i < s.Length; i++)
			{
				char c = s[i];
				if (c == ' ')
				{
					if (sb.Length > 0 && i + 1 < s.Length)
					{
						char prev = sb[sb.Length - 1];
						char next = s[i + 1];
						if (IsCjkOrFullWidth(prev) || IsCjkOrFullWidth(next))
						{
							continue;
						}
					}
				}
				sb.Append(c);
			}
			return FixCommonLatinOcrGlitches(sb.ToString().Trim());
		}

		private static string FixCommonLatinOcrGlitches(string text)
		{
			if (string.IsNullOrEmpty(text))
			{
				return text;
			}
			string[] tokens = text.Split(' ');
			for (int t = 0; t < tokens.Length; t++)
			{
				string tok = tokens[t];
				if (tok.Length < 2)
				{
					continue;
				}
				bool hasLower = false;
				for (int i = 0; i < tok.Length; i++)
				{
					if (tok[i] >= 'a' && tok[i] <= 'z')
					{
						hasLower = true;
						break;
					}
				}
				if (!hasLower)
				{
					continue;
				}
				char[] chars = tok.ToCharArray();
				for (int i = 1; i < chars.Length; i++)
				{
					char c = chars[i];
					char prev = chars[i - 1];
					char next = (i + 1 < chars.Length) ? chars[i + 1] : '\0';
					if (c == 'I')
					{
						bool prevAlpha = (prev >= 'a' && prev <= 'z') || (prev >= 'A' && prev <= 'Z');
						bool nextLower = (next >= 'a' && next <= 'z');
						if (prevAlpha && (nextLower || (prev >= 'a' && prev <= 'z')))
						{
							chars[i] = 'l';
						}
					}
					else if (c == 'O')
					{
						bool prevLower = (prev >= 'a' && prev <= 'z');
						bool nextLowerOrI = (next >= 'a' && next <= 'z') || next == 'I' || next == 'l';
						if (prevLower || (prev >= 'A' && prev <= 'Z' && nextLowerOrI))
						{
							chars[i] = 'o';
						}
					}
					else if (c == '0')
					{
						bool prevAlpha = (prev >= 'a' && prev <= 'z') || (prev >= 'A' && prev <= 'Z');
						bool nextAlpha = (next >= 'a' && next <= 'z');
						if (prevAlpha && (nextAlpha || (prev >= 'a' && prev <= 'z' && next == '\0')))
						{
							chars[i] = 'o';
						}
					}
				}
				tokens[t] = new string(chars);
			}
			return string.Join(" ", tokens);
		}

		public static bool IsCjkOrFullWidth(char c)
		{
			return (c >= '\u4E00' && c <= '\u9FFF')
				|| (c >= '\u3400' && c <= '\u4DBF')
				|| (c >= '\u3000' && c <= '\u303F')
				|| (c >= '\u3040' && c <= '\u30FF')
				|| (c >= '\uAC00' && c <= '\uD7AF')
				|| (c >= '\uFF00' && c <= '\uFFEF');
		}

		private static List<OcrTextBlock> MergeLinesIntoBlocks(List<RawOcrLine> rawLines, int imgW, int imgH)
		{
			rawLines.Sort(delegate(RawOcrLine a, RawOcrLine b)
			{
				float dy = a.Bounds.Top - b.Bounds.Top;
				float avgH = (a.Bounds.Height + b.Bounds.Height) * 0.5f;
				if (Math.Abs(dy) > avgH * 0.45f)
				{
					return dy < 0f ? -1 : 1;
				}
				return a.Bounds.Left.CompareTo(b.Bounds.Left);
			});

			List<OcrTextBlock> blocks = new List<OcrTextBlock>();
			List<RectangleF> lastLineRects = new List<RectangleF>();

			for (int i = 0; i < rawLines.Count; i++)
			{
				RawOcrLine line = rawLines[i];
				int mergeIdx = -1;
				float bestScore = float.MaxValue;

				for (int j = blocks.Count - 1; j >= 0; j--)
				{
					RectangleF prevLine = lastLineRects[j];
					RectangleF blkBounds = blocks[j].Bounds;
					float avgH = (prevLine.Height + line.Bounds.Height) * 0.5f;
					float heightRatio = Math.Max(prevLine.Height, line.Bounds.Height) / Math.Max(1f, Math.Min(prevLine.Height, line.Bounds.Height));
					if (heightRatio > 1.42f)
					{
						continue;
					}

					float verticalGap = line.Bounds.Top - prevLine.Bottom;
					if (verticalGap < -avgH * 0.35f || verticalGap > avgH * 0.85f)
					{
						continue;
					}

					float overlapLeft = Math.Max(blkBounds.Left, line.Bounds.Left);
					float overlapRight = Math.Min(blkBounds.Right, line.Bounds.Right);
					float overlapW = overlapRight - overlapLeft;
					float minW = Math.Min(blkBounds.Width, line.Bounds.Width);
					if (overlapW < minW * 0.35f)
					{
						continue;
					}

					float leftDiff = Math.Abs(blkBounds.Left - line.Bounds.Left);
					float centerPrev = (blkBounds.Left + blkBounds.Right) * 0.5f;
					float centerCur = (line.Bounds.Left + line.Bounds.Right) * 0.5f;
					float centerDiff = Math.Abs(centerPrev - centerCur);

					bool aligned = leftDiff <= Math.Max(26f, avgH * 1.8f) || centerDiff <= Math.Max(26f, avgH * 1.6f);
					if (!aligned)
					{
						continue;
					}

					// Avoid merging across a clear sentence/heading break if previous line is very short relative to current line
					if (prevLine.Width < line.Bounds.Width * 0.38f && prevLine.Width < imgW * 0.25f)
					{
						continue;
					}

					float score = Math.Abs(verticalGap) + leftDiff * 0.3f;
					if (score < bestScore)
					{
						bestScore = score;
						mergeIdx = j;
					}
				}

				if (mergeIdx >= 0)
				{
					OcrTextBlock target = blocks[mergeIdx];
					target.Bounds = RectangleF.Union(target.Bounds, line.Bounds);
					target.OriginalLineHeight = (target.OriginalLineHeight + line.Bounds.Height) * 0.5f;
					bool needSpace = target.OriginalText.Length > 0 && line.Text.Length > 0
						&& !IsCjkOrFullWidth(target.OriginalText[target.OriginalText.Length - 1])
						&& !IsCjkOrFullWidth(line.Text[0]);
					target.OriginalText = target.OriginalText + (needSpace ? " " : "") + line.Text;
					lastLineRects[mergeIdx] = line.Bounds;
				}
				else
				{
					OcrTextBlock blk = new OcrTextBlock
					{
						Bounds = ClampRectF(line.Bounds, imgW, imgH),
						OriginalText = line.Text,
						OriginalLineHeight = line.Bounds.Height
					};
					blocks.Add(blk);
					lastLineRects.Add(line.Bounds);
				}
			}

			return blocks;
		}

		private static RectangleF ClampRectF(RectangleF r, int w, int h)
		{
			float x1 = Math.Max(0f, Math.Min(w - 1, r.Left));
			float y1 = Math.Max(0f, Math.Min(h - 1, r.Top));
			float x2 = Math.Max(x1 + 1f, Math.Min(w, r.Right));
			float y2 = Math.Max(y1 + 1f, Math.Min(h, r.Bottom));
			return new RectangleF(x1, y1, x2 - x1, y2 - y1);
		}

		public static void SampleBlockColors(Bitmap bmp, OcrTextBlock block)
		{
			if (bmp == null || block == null)
			{
				return;
			}
			int x1 = Math.Max(0, (int)Math.Floor(block.Bounds.Left) - 2);
			int y1 = Math.Max(0, (int)Math.Floor(block.Bounds.Top) - 2);
			int x2 = Math.Min(bmp.Width - 1, (int)Math.Ceiling(block.Bounds.Right) + 2);
			int y2 = Math.Min(bmp.Height - 1, (int)Math.Ceiling(block.Bounds.Bottom) + 2);

			List<int> rVals = new List<int>();
			List<int> gVals = new List<int>();
			List<int> bVals = new List<int>();

			int stepX = Math.Max(1, (x2 - x1) / 18);
			for (int x = x1; x <= x2; x += stepX)
			{
				AddPixel(bmp, x, y1, rVals, gVals, bVals);
				AddPixel(bmp, x, y2, rVals, gVals, bVals);
			}
			int stepY = Math.Max(1, (y2 - y1) / 10);
			for (int y = y1; y <= y2; y += stepY)
			{
				AddPixel(bmp, x1, y, rVals, gVals, bVals);
				AddPixel(bmp, x2, y, rVals, gVals, bVals);
			}

			if (rVals.Count == 0)
			{
				block.BackgroundColor = Color.White;
				block.ForegroundColor = Color.FromArgb(24, 26, 31);
				return;
			}

			rVals.Sort();
			gVals.Sort();
			bVals.Sort();
			int mid = rVals.Count / 2;
			Color bg = Color.FromArgb(rVals[mid], gVals[mid], bVals[mid]);
			block.BackgroundColor = bg;

			double luma = 0.299 * bg.R + 0.587 * bg.G + 0.114 * bg.B;

			// Sample interior pixels to estimate real foreground ink color & boldness
			int ix1 = Math.Max(0, (int)Math.Floor(block.Bounds.Left));
			int iy1 = Math.Max(0, (int)Math.Floor(block.Bounds.Top));
			int ix2 = Math.Min(bmp.Width - 1, (int)Math.Ceiling(block.Bounds.Right));
			int iy2 = Math.Min(bmp.Height - 1, (int)Math.Ceiling(block.Bounds.Bottom));
			int stepIx = Math.Max(1, (ix2 - ix1) / 36);
			int stepIy = Math.Max(1, (iy2 - iy1) / 18);

			List<Color> inkPixels = new List<Color>();
			int totalSamples = 0;
			int strongInkCount = 0;
			for (int y = iy1; y <= iy2; y += stepIy)
			{
				for (int x = ix1; x <= ix2; x += stepIx)
				{
					Color p = bmp.GetPixel(x, y);
					totalSamples++;
					double dr = p.R - bg.R;
					double dg = p.G - bg.G;
					double db = p.B - bg.B;
					double dist = Math.Sqrt(dr * dr + dg * dg + db * db);
					if (dist >= 55.0)
					{
						inkPixels.Add(p);
						if (dist >= 105.0)
						{
							strongInkCount++;
						}
					}
				}
			}

			Color fg = (luma < 135.0) ? Color.FromArgb(242, 245, 250) : Color.FromArgb(30, 34, 42);
			if (inkPixels.Count >= 6)
			{
				// Sort by distance from bg descending and take the strongest 40% (core stroke pixels, not anti-aliased fringe)
				inkPixels.Sort(delegate(Color a, Color b)
				{
					double da = (a.R - bg.R) * (a.R - bg.R) + (a.G - bg.G) * (a.G - bg.G) + (a.B - bg.B) * (a.B - bg.B);
					double db2 = (b.R - bg.R) * (b.R - bg.R) + (b.G - bg.G) * (b.G - bg.G) + (b.B - bg.B) * (b.B - bg.B);
					return db2.CompareTo(da);
				});
				int take = Math.Max(3, inkPixels.Count * 2 / 5);
				List<int> fr = new List<int>(take);
				List<int> fgList = new List<int>(take);
				List<int> fb = new List<int>(take);
				for (int k = 0; k < take; k++)
				{
					fr.Add(inkPixels[k].R);
					fgList.Add(inkPixels[k].G);
					fb.Add(inkPixels[k].B);
				}
				fr.Sort();
				fgList.Sort();
				fb.Sort();
				int fMid = take / 2;
				Color sampled = Color.FromArgb(fr[fMid], fgList[fMid], fb[fMid]);
				double fgLuma = 0.299 * sampled.R + 0.587 * sampled.G + 0.114 * sampled.B;
				if (Math.Abs(fgLuma - luma) >= 75.0)
				{
					// Gently ensure crisp readability without harsh pure black unless original was very dark
					if (luma >= 135.0 && fgLuma > 115.0)
					{
						fg = Color.FromArgb(Math.Max(0, sampled.R - 30), Math.Max(0, sampled.G - 30), Math.Max(0, sampled.B - 30));
					}
					else if (luma < 135.0 && fgLuma < 190.0)
					{
						fg = Color.FromArgb(Math.Min(255, sampled.R + 35), Math.Min(255, sampled.G + 35), Math.Min(255, sampled.B + 35));
					}
					else
					{
						fg = sampled;
					}
				}
			}
			block.ForegroundColor = fg;

			double inkRatio = (totalSamples > 0) ? ((double)strongInkCount / (double)totalSamples) : 0.0;
			block.IsBold = block.OriginalLineHeight >= 21f || (block.OriginalLineHeight >= 16f && inkRatio >= 0.24);
		}

		private static void AddPixel(Bitmap bmp, int x, int y, List<int> rs, List<int> gs, List<int> bs)
		{
			if (x >= 0 && y >= 0 && x < bmp.Width && y < bmp.Height)
			{
				Color c = bmp.GetPixel(x, y);
				rs.Add(c.R);
				gs.Add(c.G);
				bs.Add(c.B);
			}
		}
	}
}
