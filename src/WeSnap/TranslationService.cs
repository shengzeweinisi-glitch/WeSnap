using System;
using System.Collections;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Net;
using System.Text;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace WeSnap
{
	internal static class TranslationService
	{
		private static readonly JavaScriptSerializer Json = new JavaScriptSerializer { MaxJsonLength = 8 * 1024 * 1024 };

		static TranslationService()
		{
			try
			{
				ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072 | SecurityProtocolType.Tls;
				ServicePointManager.DefaultConnectionLimit = 12;
			}
			catch
			{
			}
		}

		public static TranslationResult TranslateImage(Bitmap bitmap, AppSettings settings, string targetLangOverride)
		{
			return TranslateImage(bitmap, settings, targetLangOverride, false);
		}

		public static TranslationResult TranslateImage(Bitmap bitmap, AppSettings settings, string targetLangOverride, bool forceCloudOcr)
		{
			TranslationResult result = new TranslationResult();
			if (bitmap == null)
			{
				result.Success = false;
				result.ErrorMessage = "截图为空，无法翻译。";
				return result;
			}

			string requestedTarget = !string.IsNullOrEmpty(targetLangOverride)
				? targetLangOverride
				: (settings != null && !string.IsNullOrEmpty(settings.TranslateTargetLang) ? settings.TranslateTargetLang : "auto");

			TranslateProviderType provider = (settings != null) ? settings.TranslateProvider : TranslateProviderType.FreeDefault;
			OcrModeType ocrMode = (settings != null) ? settings.OcrMode : OcrModeType.SmartAuto;
			bool hasAiKey = settings != null && !string.IsNullOrEmpty(settings.AiApiKey) && settings.AiApiKey.Trim().Length > 4;

			List<OcrTextBlock> ocrBlocks = new List<OcrTextBlock>();
			string ocrError = null;
			bool usedCloudOcr = false;

			bool wantCloudDirect = forceCloudOcr || ocrMode == OcrModeType.CloudMultiLang;
			if (!wantCloudDirect)
			{
				try
				{
					ocrBlocks = WindowsOcrService.Recognize(bitmap);
				}
				catch (Exception ex)
				{
					ocrError = ex.Message;
				}
			}

			// If forced cloud OCR or local Windows OCR found nothing / noise (e.g., Arabic script without Windows Arabic pack), use multi-language cloud OCR
			bool localWasNoise = WindowsOcrService.IsLikelyNoise(ocrBlocks);
			if (wantCloudDirect || (ocrMode == OcrModeType.SmartAuto && localWasNoise))
			{
				try
				{
					List<OcrTextBlock> cloudBlocks = RecognizeWithCloudMultiLang(bitmap);
					if (cloudBlocks.Count > 0)
					{
						ocrBlocks = cloudBlocks;
						usedCloudOcr = true;
						localWasNoise = false;
					}
				}
				catch (Exception ex)
				{
					if (localWasNoise || ocrBlocks.Count == 0)
					{
						ocrBlocks = new List<OcrTextBlock>();
						ocrError = ex.Message.Contains("429")
							? "未安装系统阿拉伯语 OCR 包，且云端免费 OCR 暂时限流。\r\n请在「设置→截图翻译」点击安装 Windows 阿拉伯语包（永久免费离线秒识），或配置 AI 视觉模型。"
							: ("多语 OCR 失败：" + ex.Message);
					}
				}
			}

			if (provider != TranslateProviderType.FreeDefault && hasAiKey)
			{
				try
				{
					string targetLang = ResolveTargetLanguage(ocrBlocks, requestedTarget);
					result.TargetLang = targetLang;
					if (provider == TranslateProviderType.Gemini)
					{
						TranslateWithGemini(bitmap, ocrBlocks, settings, targetLang, result);
					}
					else
					{
						TranslateWithOpenAi(bitmap, ocrBlocks, settings, targetLang, result);
					}
					if (result.Success)
					{
						return result;
					}
				}
				catch (Exception ex)
				{
					if (ocrBlocks.Count == 0)
					{
						result.Success = false;
						result.ErrorMessage = "AI 翻译请求失败：" + ex.Message;
						return result;
					}
					result.ErrorMessage = "AI 翻译失败(" + ex.Message + ")，已自动回退至免费引擎";
				}
			}

			if (ocrBlocks.Count == 0)
			{
				result.Success = false;
				result.ErrorMessage = !string.IsNullOrEmpty(ocrError)
					? ocrError
					: "未在选区内识别到文字。\r\n提示：如果是阿拉伯语/特殊字体，可右键选择「使用阿语/多语 OCR 重新识别」或配置 AI 视觉模型。";
				return result;
			}

			string resolvedTarget = ResolveTargetLanguage(ocrBlocks, requestedTarget);
			result.TargetLang = resolvedTarget;
			result.Blocks = ocrBlocks;

			try
			{
				TranslateBlocksFree(ocrBlocks, resolvedTarget, result);
				if (usedCloudOcr && !string.IsNullOrEmpty(result.ProviderUsed))
				{
					result.ProviderUsed = result.ProviderUsed.Replace("Windows OCR", "多语云端 OCR");
				}
				result.Success = true;
				return result;
			}
			catch (Exception ex)
			{
				result.Success = false;
				result.ErrorMessage = "翻译请求失败：" + ex.Message;
				return result;
			}
		}

		private static List<OcrTextBlock> RecognizeWithCloudMultiLang(Bitmap bitmap)
		{
			List<WindowsOcrService.ExternalOcrLine> extLines = new List<WindowsOcrService.ExternalOcrLine>();
			float scale = 1f;
			Bitmap sendBmp = bitmap;
			bool owns = false;
			try
			{
				int maxSide = Math.Max(bitmap.Width, bitmap.Height);
				if (maxSide > 1600)
				{
					scale = 1600f / (float)maxSide;
					int nw = Math.Max(1, (int)Math.Round(bitmap.Width * scale));
					int nh = Math.Max(1, (int)Math.Round(bitmap.Height * scale));
					Bitmap resized = new Bitmap(nw, nh);
					using (Graphics g = Graphics.FromImage(resized))
					{
						g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
						g.DrawImage(bitmap, 0, 0, nw, nh);
					}
					sendBmp = resized;
					owns = true;
				}
				string b64;
				using (MemoryStream ms = new MemoryStream())
				{
					sendBmp.Save(ms, ImageFormat.Png);
					b64 = Convert.ToBase64String(ms.ToArray());
				}

				string body = "base64Image=" + Uri.EscapeDataString("data:image/png;base64," + b64)
					+ "&language=auto&isOverlayRequired=true&OCREngine=2&scale=true";
				Dictionary<string, string> headers = new Dictionary<string, string>();
				headers["apikey"] = "helloworld";
				string resp = HttpPost("https://api.ocr.space/parse/image", body, "application/x-www-form-urlencoded; charset=utf-8", headers, 15000);

				Dictionary<string, object> root = Json.DeserializeObject(resp) as Dictionary<string, object>;
				if (root == null || !root.ContainsKey("ParsedResults"))
				{
					return new List<OcrTextBlock>();
				}
				object[] parsedResults = root["ParsedResults"] as object[];
				if (parsedResults == null || parsedResults.Length == 0)
				{
					return new List<OcrTextBlock>();
				}
				Dictionary<string, object> first = parsedResults[0] as Dictionary<string, object>;
				if (first == null || !first.ContainsKey("TextOverlay"))
				{
					return new List<OcrTextBlock>();
				}
				Dictionary<string, object> overlay = first["TextOverlay"] as Dictionary<string, object>;
				if (overlay == null || !overlay.ContainsKey("Lines"))
				{
					return new List<OcrTextBlock>();
				}
				object[] lines = overlay["Lines"] as object[];
				if (lines == null)
				{
					return new List<OcrTextBlock>();
				}
				foreach (object lineObj in lines)
				{
					Dictionary<string, object> ld = lineObj as Dictionary<string, object>;
					if (ld == null) continue;
					string text = ld.ContainsKey("LineText") && ld["LineText"] != null ? ld["LineText"].ToString().Trim() : string.Empty;
					if (string.IsNullOrEmpty(text) || text.StartsWith("[Note:", StringComparison.OrdinalIgnoreCase))
					{
						continue;
					}
					float minX = float.MaxValue;
					float minY = float.MaxValue;
					float maxX = float.MinValue;
					float maxY = float.MinValue;
					bool hasBox = false;
					object[] words = ld.ContainsKey("Words") ? (ld["Words"] as object[]) : null;
					if (words != null)
					{
						foreach (object wObj in words)
						{
							Dictionary<string, object> wd = wObj as Dictionary<string, object>;
							if (wd == null) continue;
							float wx = wd.ContainsKey("Left") ? Convert.ToSingle(wd["Left"]) : 0f;
							float wy = wd.ContainsKey("Top") ? Convert.ToSingle(wd["Top"]) : 0f;
							float ww = wd.ContainsKey("Width") ? Convert.ToSingle(wd["Width"]) : 0f;
							float wh = wd.ContainsKey("Height") ? Convert.ToSingle(wd["Height"]) : 0f;
							if (ww > 0f && wh > 0f)
							{
								if (wx < minX) minX = wx;
								if (wy < minY) minY = wy;
								if (wx + ww > maxX) maxX = wx + ww;
								if (wy + wh > maxY) maxY = wy + wh;
								hasBox = true;
							}
						}
					}
					if (hasBox && maxX > minX && maxY > minY)
					{
						extLines.Add(new WindowsOcrService.ExternalOcrLine
						{
							Bounds = new RectangleF(minX / scale, minY / scale, (maxX - minX) / scale, (maxY - minY) / scale),
							Text = text
						});
					}
				}
			}
			finally
			{
				if (owns)
				{
					sendBmp.Dispose();
				}
			}
			return WindowsOcrService.BuildBlocksFromExternal(extLines, bitmap);
		}

		public static string ResolveTargetLanguage(List<OcrTextBlock> blocks, string requested)
		{
			if (!string.IsNullOrEmpty(requested) && !string.Equals(requested, "auto", StringComparison.OrdinalIgnoreCase))
			{
				return requested;
			}
			int cjkCount = 0;
			int latinCount = 0;
			if (blocks != null)
			{
				foreach (OcrTextBlock b in blocks)
				{
					if (string.IsNullOrEmpty(b.OriginalText))
					{
						continue;
					}
					foreach (char c in b.OriginalText)
					{
						if (c >= '\u4E00' && c <= '\u9FFF')
						{
							cjkCount++;
						}
						else if ((c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z'))
						{
							latinCount++;
						}
					}
				}
			}
			int total = cjkCount + latinCount;
			if (total > 0 && (double)cjkCount / (double)total >= 0.30)
			{
				return "en";
			}
			return "zh-CN";
		}

		public static string GetLanguageDisplayName(string langCode)
		{
			switch (langCode)
			{
				case "zh-CN": return "简体中文";
				case "en": return "English";
				case "ar": return "العربية (阿拉伯语)";
				case "ja": return "日本語";
				case "ko": return "한국어";
				default: return "自动检测";
			}
		}

		private static void TranslateBlocksFree(List<OcrTextBlock> blocks, string targetLang, TranslationResult result)
		{
			if (blocks.Count == 1)
			{
				string provider;
				blocks[0].TranslatedText = TranslateSingleFree(blocks[0].OriginalText, targetLang, out provider);
				result.ProviderUsed = provider;
				return;
			}

			// First try fast batched Google GTX request using numeric sentinel markers
			try
			{
				StringBuilder sb = new StringBuilder();
				for (int i = 0; i < blocks.Count; i++)
				{
					if (i > 0)
					{
						sb.Append("\n#9900" + i + "#\n");
					}
					sb.Append(blocks[i].OriginalText.Replace("\r", " ").Replace("\n", " "));
				}
				string joined = sb.ToString();
				if (joined.Length <= 3800)
				{
					string translatedAll = CallGoogleGtx(joined, targetLang);
					string[] parts = SplitBySentinels(translatedAll, blocks.Count);
					if (parts != null && parts.Length == blocks.Count)
					{
						for (int i = 0; i < blocks.Count; i++)
						{
							blocks[i].TranslatedText = parts[i].Trim();
						}
						result.ProviderUsed = "Windows OCR + Google 免费翻译";
						return;
					}
				}
			}
			catch
			{
			}

			// Parallel per-block translation (bounded concurrency = 4) for 100% alignment
			string usedProvider = "Windows OCR + Google 免费翻译";
			ParallelOptions opts = new ParallelOptions { MaxDegreeOfParallelism = 4 };
			Exception firstErr = null;
			Parallel.For(0, blocks.Count, opts, delegate(int idx)
			{
				try
				{
					string p;
					blocks[idx].TranslatedText = TranslateSingleFree(blocks[idx].OriginalText, targetLang, out p);
					if (!string.IsNullOrEmpty(p))
					{
						usedProvider = p;
					}
				}
				catch (Exception ex)
				{
					if (firstErr == null)
					{
						firstErr = ex;
					}
					blocks[idx].TranslatedText = blocks[idx].OriginalText;
				}
			});

			result.ProviderUsed = usedProvider;
			if (firstErr != null && AllUnchanged(blocks))
			{
				throw firstErr;
			}
		}

		private static bool AllUnchanged(List<OcrTextBlock> blocks)
		{
			foreach (OcrTextBlock b in blocks)
			{
				if (!string.Equals(b.OriginalText, b.TranslatedText, StringComparison.Ordinal))
				{
					return false;
				}
			}
			return true;
		}

		private static string[] SplitBySentinels(string translated, int count)
		{
			string[] res = new string[count];
			int pos = 0;
			for (int i = 1; i < count; i++)
			{
				string marker = "#9900" + i + "#";
				int idx = translated.IndexOf(marker, pos, StringComparison.Ordinal);
				if (idx < 0)
				{
					// Try with spaces that translators sometimes insert
					string markerSpaced = "# 9900" + i + " #";
					idx = translated.IndexOf(markerSpaced, pos, StringComparison.Ordinal);
					if (idx < 0)
					{
						return null;
					}
					res[i - 1] = translated.Substring(pos, idx - pos).Trim();
					pos = idx + markerSpaced.Length;
				}
				else
				{
					res[i - 1] = translated.Substring(pos, idx - pos).Trim();
					pos = idx + marker.Length;
				}
			}
			res[count - 1] = translated.Substring(pos).Trim();
			return res;
		}

		private static string TranslateSingleFree(string text, string targetLang, out string providerUsed)
		{
			if (string.IsNullOrEmpty(text) || string.IsNullOrEmpty(text.Trim()))
			{
				providerUsed = "Windows OCR";
				return string.Empty;
			}
			try
			{
				providerUsed = "Windows OCR + Google 免费翻译";
				return CallGoogleGtx(text, targetLang);
			}
			catch
			{
				providerUsed = "Windows OCR + MyMemory 免费翻译";
				return CallMyMemory(text, targetLang);
			}
		}

		private static string CallGoogleGtx(string text, string targetLang)
		{
			string url = "https://translate.googleapis.com/translate_a/single?client=gtx&sl=auto&tl=" + Uri.EscapeDataString(targetLang) + "&dt=t";
			string formBody = "q=" + Uri.EscapeDataString(text);
			string resp = HttpPost(url, formBody, "application/x-www-form-urlencoded; charset=utf-8", null, 10000);

			object parsed = Json.DeserializeObject(resp);
			object[] root = parsed as object[];
			if (root == null || root.Length == 0)
			{
				throw new InvalidOperationException("Google 翻译返回格式异常");
			}
			object[] segments = root[0] as object[];
			if (segments == null)
			{
				throw new InvalidOperationException("Google 翻译未返回译文");
			}
			StringBuilder sb = new StringBuilder();
			foreach (object segObj in segments)
			{
				object[] seg = segObj as object[];
				if (seg != null && seg.Length > 0 && seg[0] != null)
				{
					sb.Append(seg[0].ToString());
				}
			}
			return sb.ToString();
		}

		private static string CallMyMemory(string text, string targetLang)
		{
			string src = WindowsOcrService.ContainsArabic(text) ? "ar" : ((targetLang == "en") ? "zh-CN" : "en");
			if (string.Equals(src, targetLang, StringComparison.OrdinalIgnoreCase))
			{
				src = (targetLang == "ar") ? "en" : "ar";
			}
			string url = "https://api.mymemory.translated.net/get?q=" + Uri.EscapeDataString(text) + "&langpair=" + Uri.EscapeDataString(src + "|" + targetLang);
			string resp = HttpGet(url, 10000);
			Dictionary<string, object> dict = Json.DeserializeObject(resp) as Dictionary<string, object>;
			if (dict != null && dict.ContainsKey("responseData"))
			{
				Dictionary<string, object> rd = dict["responseData"] as Dictionary<string, object>;
				if (rd != null && rd.ContainsKey("translatedText") && rd["translatedText"] != null)
				{
					return rd["translatedText"].ToString();
				}
			}
			throw new InvalidOperationException("MyMemory 翻译失败");
		}

		private static void TranslateWithOpenAi(Bitmap bitmap, List<OcrTextBlock> ocrBlocks, AppSettings settings, string targetLang, TranslationResult result)
		{
			string endpoint = string.IsNullOrEmpty(settings.AiApiEndpoint)
				? "https://api.openai.com/v1/chat/completions"
				: settings.AiApiEndpoint.Trim();
			string model = string.IsNullOrEmpty(settings.AiModel) ? "gpt-4o-mini" : settings.AiModel.Trim();
			string apiKey = settings.AiApiKey.Trim();
			string targetDesc = GetLanguageDisplayName(targetLang);

			string b64 = EncodeBitmapToBase64Jpeg(bitmap, 1600);
			string prompt = BuildAiPrompt(ocrBlocks, targetDesc, ocrBlocks.Count == 0);

			Dictionary<string, string> headers = new Dictionary<string, string>();
			headers["Authorization"] = "Bearer " + apiKey;

			string rawContent;
			try
			{
				Dictionary<string, object> payload = new Dictionary<string, object>();
				payload["model"] = model;
				payload["temperature"] = 0.1;
				List<object> contentParts = new List<object>();
				contentParts.Add(new Dictionary<string, object> { { "type", "text" }, { "text", prompt } });
				contentParts.Add(new Dictionary<string, object>
				{
					{ "type", "image_url" },
					{ "image_url", new Dictionary<string, object> { { "url", "data:image/jpeg;base64," + b64 } } }
				});
				payload["messages"] = new object[]
				{
					new Dictionary<string, object> { { "role", "user" }, { "content", contentParts.ToArray() } }
				};
				string resp = HttpPost(endpoint, Json.Serialize(payload), "application/json; charset=utf-8", headers, 25000);
				rawContent = ExtractOpenAiText(resp);
			}
			catch
			{
				// Fallback to text-only if user configured a non-vision model (e.g. deepseek-chat) and OCR succeeded
				if (ocrBlocks.Count == 0)
				{
					throw;
				}
				Dictionary<string, object> textPayload = new Dictionary<string, object>();
				textPayload["model"] = model;
				textPayload["temperature"] = 0.1;
				textPayload["messages"] = new object[]
				{
					new Dictionary<string, object> { { "role", "user" }, { "content", prompt } }
				};
				string resp = HttpPost(endpoint, Json.Serialize(textPayload), "application/json; charset=utf-8", headers, 25000);
				rawContent = ExtractOpenAiText(resp);
			}

			ApplyAiJsonResponse(rawContent, bitmap, ocrBlocks, result);
			result.ProviderUsed = "AI (" + model + ")";
			result.Success = result.Blocks.Count > 0;
		}

		private static void TranslateWithGemini(Bitmap bitmap, List<OcrTextBlock> ocrBlocks, AppSettings settings, string targetLang, TranslationResult result)
		{
			string model = string.IsNullOrEmpty(settings.AiModel) ? "gemini-2.5-flash" : settings.AiModel.Trim();
			string apiKey = settings.AiApiKey.Trim();
			string baseEndpoint = string.IsNullOrEmpty(settings.AiApiEndpoint)
				? "https://generativelanguage.googleapis.com"
				: settings.AiApiEndpoint.Trim().TrimEnd('/');
			string url = baseEndpoint.Contains(":generateContent")
				? baseEndpoint
				: (baseEndpoint + "/v1beta/models/" + Uri.EscapeDataString(model) + ":generateContent?key=" + Uri.EscapeDataString(apiKey));
			if (!url.Contains("key="))
			{
				url += (url.Contains("?") ? "&" : "?") + "key=" + Uri.EscapeDataString(apiKey);
			}

			string targetDesc = GetLanguageDisplayName(targetLang);
			string b64 = EncodeBitmapToBase64Jpeg(bitmap, 1600);
			string prompt = BuildAiPrompt(ocrBlocks, targetDesc, ocrBlocks.Count == 0);

			Dictionary<string, object> payload = new Dictionary<string, object>
			{
				{
					"contents",
					new object[]
					{
						new Dictionary<string, object>
						{
							{
								"parts",
								new object[]
								{
									new Dictionary<string, object> { { "text", prompt } },
									new Dictionary<string, object>
									{
										{
											"inline_data",
											new Dictionary<string, object>
											{
												{ "mime_type", "image/jpeg" },
												{ "data", b64 }
											}
										}
									}
								}
							}
						}
					}
				}
			};

			string resp = HttpPost(url, Json.Serialize(payload), "application/json; charset=utf-8", null, 25000);
			string rawContent = ExtractGeminiText(resp);
			ApplyAiJsonResponse(rawContent, bitmap, ocrBlocks, result);
			result.ProviderUsed = "Gemini (" + model + ")";
			result.Success = result.Blocks.Count > 0;
		}

		private static string BuildAiPrompt(List<OcrTextBlock> ocrBlocks, string targetDesc, bool detectBoxes)
		{
			StringBuilder sb = new StringBuilder();
			if (!detectBoxes && ocrBlocks.Count > 0)
			{
				sb.AppendLine("You are a precise screenshot OCR & translation assistant.");
				sb.AppendLine("Translate each numbered text block below into " + targetDesc + ". Look at the attached image to fix any OCR typos, keep translations concise and natural so they fit the original layout.");
				sb.AppendLine("Return ONLY a valid JSON array with no markdown or extra prose, format: [{\"id\":0,\"original\":\"...\",\"translated\":\"...\"}]");
				sb.AppendLine("Blocks:");
				for (int i = 0; i < ocrBlocks.Count; i++)
				{
					sb.AppendLine(i + ": " + ocrBlocks[i].OriginalText);
				}
			}
			else
			{
				sb.AppendLine("Read all visible text blocks in this screenshot and translate each block into " + targetDesc + ".");
				sb.AppendLine("Return ONLY a valid JSON array with no markdown or extra prose. Each item must have: {\"box\":[x,y,w,h],\"original\":\"...\",\"translated\":\"...\"} where x,y,w,h are normalized 0-1000 integers relative to image width/height.");
			}
			return sb.ToString();
		}

		private static string ExtractOpenAiText(string jsonResp)
		{
			Dictionary<string, object> root = Json.DeserializeObject(jsonResp) as Dictionary<string, object>;
			if (root == null || !root.ContainsKey("choices"))
			{
				throw new InvalidOperationException("AI 响应缺少 choices 字段");
			}
			object[] choices = root["choices"] as object[];
			if (choices == null || choices.Length == 0)
			{
				throw new InvalidOperationException("AI 未返回候选结果");
			}
			Dictionary<string, object> first = choices[0] as Dictionary<string, object>;
			Dictionary<string, object> msg = first["message"] as Dictionary<string, object>;
			return msg["content"].ToString();
		}

		private static string ExtractGeminiText(string jsonResp)
		{
			Dictionary<string, object> root = Json.DeserializeObject(jsonResp) as Dictionary<string, object>;
			if (root == null || !root.ContainsKey("candidates"))
			{
				throw new InvalidOperationException("Gemini 响应缺少 candidates 字段");
			}
			object[] candidates = root["candidates"] as object[];
			if (candidates == null || candidates.Length == 0)
			{
				throw new InvalidOperationException("Gemini 未返回结果");
			}
			Dictionary<string, object> c0 = candidates[0] as Dictionary<string, object>;
			Dictionary<string, object> content = c0["content"] as Dictionary<string, object>;
			object[] parts = content["parts"] as object[];
			StringBuilder sb = new StringBuilder();
			foreach (object p in parts)
			{
				Dictionary<string, object> pd = p as Dictionary<string, object>;
				if (pd != null && pd.ContainsKey("text") && pd["text"] != null)
				{
					sb.Append(pd["text"].ToString());
				}
			}
			return sb.ToString();
		}

		private static void ApplyAiJsonResponse(string rawText, Bitmap bitmap, List<OcrTextBlock> ocrBlocks, TranslationResult result)
		{
			string cleaned = ExtractJsonArray(rawText);
			object[] items = Json.DeserializeObject(cleaned) as object[];
			if (items == null || items.Length == 0)
			{
				throw new InvalidOperationException("AI 返回内容无法解析为 JSON 数组");
			}

			if (ocrBlocks != null && ocrBlocks.Count > 0)
			{
				for (int i = 0; i < items.Length; i++)
				{
					Dictionary<string, object> d = items[i] as Dictionary<string, object>;
					if (d == null) continue;
					int id = d.ContainsKey("id") ? Convert.ToInt32(d["id"]) : i;
					if (id >= 0 && id < ocrBlocks.Count)
					{
						if (d.ContainsKey("original") && d["original"] != null && !string.IsNullOrEmpty(d["original"].ToString().Trim()))
						{
							ocrBlocks[id].OriginalText = d["original"].ToString().Trim();
						}
						if (d.ContainsKey("translated") && d["translated"] != null)
						{
							ocrBlocks[id].TranslatedText = d["translated"].ToString().Trim();
						}
					}
				}
				result.Blocks = ocrBlocks;
				return;
			}

			List<OcrTextBlock> created = new List<OcrTextBlock>();
			foreach (object item in items)
			{
				Dictionary<string, object> d = item as Dictionary<string, object>;
				if (d == null || !d.ContainsKey("translated")) continue;
				string orig = d.ContainsKey("original") && d["original"] != null ? d["original"].ToString().Trim() : string.Empty;
				string trans = d["translated"] != null ? d["translated"].ToString().Trim() : string.Empty;
				if (string.IsNullOrEmpty(trans)) continue;

				RectangleF rect = new RectangleF(8f, 8f + created.Count * 28f, Math.Max(40f, bitmap.Width - 16f), 26f);
				if (d.ContainsKey("box") && d["box"] is object[])
				{
					object[] arr = (object[])d["box"];
					if (arr.Length >= 4)
					{
						float bx = Convert.ToSingle(arr[0]) / 1000f * bitmap.Width;
						float by = Convert.ToSingle(arr[1]) / 1000f * bitmap.Height;
						float bw = Convert.ToSingle(arr[2]) / 1000f * bitmap.Width;
						float bh = Convert.ToSingle(arr[3]) / 1000f * bitmap.Height;
						if (bw > 4f && bh > 4f)
						{
							rect = new RectangleF(bx, by, bw, bh);
						}
					}
				}
				OcrTextBlock blk = new OcrTextBlock
				{
					Bounds = rect,
					OriginalText = orig,
					TranslatedText = trans,
					OriginalLineHeight = Math.Min(32f, rect.Height)
				};
				WindowsOcrService.SampleBlockColors(bitmap, blk);
				created.Add(blk);
			}
			result.Blocks = created;
		}

		private static string ExtractJsonArray(string text)
		{
			if (string.IsNullOrEmpty(text))
			{
				return "[]";
			}
			int start = text.IndexOf('[');
			int end = text.LastIndexOf(']');
			if (start >= 0 && end > start)
			{
				return text.Substring(start, end - start + 1);
			}
			return text.Trim();
		}

		private static string EncodeBitmapToBase64Jpeg(Bitmap bmp, int maxDim)
		{
			Bitmap toEncode = bmp;
			bool owns = false;
			try
			{
				int maxSide = Math.Max(bmp.Width, bmp.Height);
				if (maxSide > maxDim)
				{
					float ratio = (float)maxDim / (float)maxSide;
					int nw = Math.Max(1, (int)Math.Round(bmp.Width * ratio));
					int nh = Math.Max(1, (int)Math.Round(bmp.Height * ratio));
					Bitmap resized = new Bitmap(nw, nh);
					using (Graphics g = Graphics.FromImage(resized))
					{
						g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
						g.DrawImage(bmp, 0, 0, nw, nh);
					}
					toEncode = resized;
					owns = true;
				}
				using (MemoryStream ms = new MemoryStream())
				{
					toEncode.Save(ms, ImageFormat.Jpeg);
					return Convert.ToBase64String(ms.ToArray());
				}
			}
			finally
			{
				if (owns)
				{
					toEncode.Dispose();
				}
			}
		}

		private static string HttpGet(string url, int timeoutMs)
		{
			HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
			req.Method = "GET";
			req.Timeout = timeoutMs;
			req.ReadWriteTimeout = timeoutMs;
			req.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) WeSnap/1.2";
			using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
			using (StreamReader sr = new StreamReader(resp.GetResponseStream(), Encoding.UTF8))
			{
				return sr.ReadToEnd();
			}
		}

		private static string HttpPost(string url, string body, string contentType, Dictionary<string, string> headers, int timeoutMs)
		{
			HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
			req.Method = "POST";
			req.Timeout = timeoutMs;
			req.ReadWriteTimeout = timeoutMs;
			req.ContentType = contentType;
			req.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) WeSnap/1.2";
			if (headers != null)
			{
				foreach (KeyValuePair<string, string> kv in headers)
				{
					req.Headers[kv.Key] = kv.Value;
				}
			}
			byte[] data = Encoding.UTF8.GetBytes(body);
			req.ContentLength = data.Length;
			using (Stream s = req.GetRequestStream())
			{
				s.Write(data, 0, data.Length);
			}
			try
			{
				using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
				using (StreamReader sr = new StreamReader(resp.GetResponseStream(), Encoding.UTF8))
				{
					return sr.ReadToEnd();
				}
			}
			catch (WebException wex)
			{
				if (wex.Response != null)
				{
					try
					{
						using (StreamReader sr = new StreamReader(wex.Response.GetResponseStream(), Encoding.UTF8))
						{
							string errBody = sr.ReadToEnd();
							if (!string.IsNullOrEmpty(errBody))
							{
								throw new InvalidOperationException(wex.Message + " -> " + (errBody.Length > 200 ? errBody.Substring(0, 200) : errBody));
							}
						}
					}
					catch (InvalidOperationException)
					{
						throw;
					}
					catch
					{
					}
				}
				throw;
			}
		}
	}
}
