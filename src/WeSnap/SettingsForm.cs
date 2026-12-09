using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace WeSnap
{
	internal sealed class SettingsForm : Form
	{
		private readonly AppSettings _copy;

		private readonly TextBox _hkBox;

		private readonly Label _hkHint;

		private readonly TextBox _trHkBox;

		private readonly Label _trHkHint;

		private readonly CheckBox _chkDetect;

		private readonly CheckBox _chkNotify;

		private readonly CheckBox _chkStartup;

		private readonly CheckBox _chkAutoSave;

		private readonly TextBox _txtDir;

		private readonly Button _btnBrowse;

		private readonly ComboBox _cmbSize;

		private readonly ComboBox _cmbHex;

		private readonly Panel _colorPanel;

		private readonly ComboBox _cmbProvider;

		private readonly ComboBox _cmbOcrMode;

		private readonly ComboBox _cmbTargetLang;

		private readonly TextBox _txtEndpoint;

		private readonly TextBox _txtApiKey;

		private readonly TextBox _txtModel;

		private readonly CheckBox _chkShowKey;

		private readonly Panel _aiPanel;

		private Color _selectedColor;

		public AppSettings UpdatedSettings
		{
			get
			{
				return _copy;
			}
		}

		public SettingsForm(AppSettings current, Icon icon)
		{
			_copy = current.Clone();
			_selectedColor = _copy.DefaultColor;
			Text = "WeSnap 设置";
			base.Icon = icon;
			Font = new Font("Microsoft YaHei UI", 9.5f);
			base.FormBorderStyle = FormBorderStyle.FixedDialog;
			base.MaximizeBox = false;
			base.MinimizeBox = false;
			base.StartPosition = FormStartPosition.CenterScreen;
			BackColor = Color.White;
			base.ClientSize = new Size(510, 560);

			TabControl tabs = new TabControl();
			tabs.Location = new Point(12, 12);
			tabs.Size = new Size(486, 492);

			TabPage tabGeneral = new TabPage("常规与截图");
			tabGeneral.BackColor = Color.White;
			TabPage tabTranslate = new TabPage("截图翻译 (Alt+D)");
			tabTranslate.BackColor = Color.White;

			tabs.TabPages.Add(tabGeneral);
			tabs.TabPages.Add(tabTranslate);
			base.Controls.Add(tabs);

			// ===== Tab 1: General & Capture =====
			int y = 14;
			tabGeneral.Controls.Add(MakeHeader("全局截图快捷键", 14, y));
			y += 26;
			tabGeneral.Controls.Add(new Label
			{
				Text = "触发快捷键：",
				Location = new Point(16, y + 4),
				AutoSize = true
			});
			_hkBox = new TextBox
			{
				Location = new Point(112, y),
				Size = new Size(210, 28),
				ReadOnly = true,
				BackColor = Color.FromArgb(245, 248, 250),
				TextAlign = HorizontalAlignment.Center,
				Font = new Font("Segoe UI", 10f, FontStyle.Bold),
				Text = _copy.CaptureHotkey.ToDisplayString()
			};
			_hkBox.KeyDown += OnCaptureHotkeyKeyDown;
			tabGeneral.Controls.Add(_hkBox);

			Button btnResetCap = new Button
			{
				Text = "恢复默认",
				Location = new Point(334, y - 1),
				Size = new Size(120, 29),
				FlatStyle = FlatStyle.System
			};
			btnResetCap.Click += delegate
			{
				_copy.CaptureHotkey = HotkeyBinding.DefaultCapture();
				_hkBox.Text = _copy.CaptureHotkey.ToDisplayString();
				_hkHint.Text = "已恢复默认截图快捷键 Alt + A";
				_hkHint.ForeColor = Color.FromArgb(7, 160, 80);
			};
			tabGeneral.Controls.Add(btnResetCap);

			_hkHint = new Label
			{
				Text = "点击输入框直接按下新组合键（如 Alt+A、Ctrl+Shift+A、F1）",
				Location = new Point(112, y + 32),
				Size = new Size(350, 18),
				ForeColor = Color.Gray,
				Font = new Font("Microsoft YaHei UI", 8.2f)
			};
			tabGeneral.Controls.Add(_hkHint);

			y += 58;
			tabGeneral.Controls.Add(MakeHeader("常规与行为", 14, y));
			y += 26;
			_chkDetect = new CheckBox
			{
				Text = "鼠标悬停时自动识别窗口边界",
				Location = new Point(18, y),
				AutoSize = true,
				Checked = _copy.EnableWindowAutoDetect
			};
			tabGeneral.Controls.Add(_chkDetect);
			y += 26;
			_chkNotify = new CheckBox
			{
				Text = "截图复制到剪贴板后显示托盘气泡提示",
				Location = new Point(18, y),
				AutoSize = true,
				Checked = _copy.ShowCopyNotification
			};
			tabGeneral.Controls.Add(_chkNotify);
			y += 26;
			_chkStartup = new CheckBox
			{
				Text = "开机自动启动 WeSnap（静默常驻托盘）",
				Location = new Point(18, y),
				AutoSize = true,
				Checked = _copy.LaunchAtStartup
			};
			tabGeneral.Controls.Add(_chkStartup);
			y += 26;
			_chkAutoSave = new CheckBox
			{
				Text = "每次复制截图时自动保存 PNG 副本到文件夹：",
				Location = new Point(18, y),
				AutoSize = true,
				Checked = _copy.AutoSaveEnabled
			};
			_chkAutoSave.CheckedChanged += delegate
			{
				_txtDir.Enabled = _chkAutoSave.Checked;
				_btnBrowse.Enabled = _chkAutoSave.Checked;
			};
			tabGeneral.Controls.Add(_chkAutoSave);
			y += 26;
			string dirText = (string.IsNullOrEmpty(_copy.AutoSaveDirectory) ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "WeSnap") : _copy.AutoSaveDirectory);
			_txtDir = new TextBox
			{
				Location = new Point(36, y),
				Size = new Size(326, 26),
				Text = dirText,
				Enabled = _chkAutoSave.Checked
			};
			tabGeneral.Controls.Add(_txtDir);
			_btnBrowse = new Button
			{
				Text = "浏览...",
				Location = new Point(370, y - 1),
				Size = new Size(84, 28),
				FlatStyle = FlatStyle.System,
				Enabled = _chkAutoSave.Checked
			};
			_btnBrowse.Click += delegate
			{
				using (FolderBrowserDialog dlg = new FolderBrowserDialog())
				{
					dlg.Description = "选择截图自动保存目录";
					if (Directory.Exists(_txtDir.Text))
					{
						dlg.SelectedPath = _txtDir.Text;
					}
					if (dlg.ShowDialog(this) == DialogResult.OK)
					{
						_txtDir.Text = dlg.SelectedPath;
					}
				}
			};
			tabGeneral.Controls.Add(_btnBrowse);

			y += 38;
			tabGeneral.Controls.Add(MakeHeader("默认标注与放大镜", 14, y));
			y += 26;
			tabGeneral.Controls.Add(new Label
			{
				Text = "默认线条粗细：",
				Location = new Point(18, y + 4),
				AutoSize = true
			});
			_cmbSize = new ComboBox
			{
				Location = new Point(118, y),
				Size = new Size(100, 26),
				DropDownStyle = ComboBoxStyle.DropDownList
			};
			_cmbSize.Items.AddRange(new object[3] { "小", "中", "大" });
			_cmbSize.SelectedIndex = MathUtil.Clamp(_copy.DefaultSizePreset, 0, 2);
			tabGeneral.Controls.Add(_cmbSize);

			tabGeneral.Controls.Add(new Label
			{
				Text = "放大镜色值：",
				Location = new Point(242, y + 4),
				AutoSize = true
			});
			_cmbHex = new ComboBox
			{
				Location = new Point(332, y),
				Size = new Size(122, 26),
				DropDownStyle = ComboBoxStyle.DropDownList
			};
			_cmbHex.Items.AddRange(new object[2] { "HEX (#RRGGBB)", "RGB (R,G,B)" });
			_cmbHex.SelectedIndex = ((!_copy.MagnifierUseHex) ? 1 : 0);
			tabGeneral.Controls.Add(_cmbHex);

			y += 34;
			tabGeneral.Controls.Add(new Label
			{
				Text = "默认标注颜色：",
				Location = new Point(18, y + 4),
				AutoSize = true
			});
			_colorPanel = new Panel
			{
				Location = new Point(118, y + 2),
				Size = new Size(220, 26)
			};
			BuildSwatches();
			tabGeneral.Controls.Add(_colorPanel);

			y += 36;
			Label tipBox = new Label
			{
				Location = new Point(16, y),
				Size = new Size(442, 74),
				BackColor = Color.FromArgb(246, 248, 250),
				BorderStyle = BorderStyle.FixedSingle,
				Padding = new Padding(8),
				Font = new Font("Microsoft YaHei UI", 8.4f),
				ForeColor = Color.FromArgb(65, 72, 80),
				Text = "截图内快捷操作：\r\n• 双击 / Enter / Ctrl+C：复制截图  • Ctrl+T：立即原位翻译  • Ctrl+P：贴图置顶\r\n• Ctrl+S：保存  • Ctrl+Z：撤销  • 方向键：1px 微调  • C：取色  • Esc：取消"
			};
			tabGeneral.Controls.Add(tipBox);

			// ===== Tab 2: Screenshot Translation =====
			int ty = 14;
			tabTranslate.Controls.Add(MakeHeader("截图翻译快捷键", 14, ty));
			ty += 26;
			tabTranslate.Controls.Add(new Label
			{
				Text = "翻译快捷键：",
				Location = new Point(16, ty + 4),
				AutoSize = true
			});
			_trHkBox = new TextBox
			{
				Location = new Point(112, ty),
				Size = new Size(210, 28),
				ReadOnly = true,
				BackColor = Color.FromArgb(240, 247, 255),
				TextAlign = HorizontalAlignment.Center,
				Font = new Font("Segoe UI", 10f, FontStyle.Bold),
				Text = _copy.TranslateHotkey.ToDisplayString()
			};
			_trHkBox.KeyDown += OnTranslateHotkeyKeyDown;
			tabTranslate.Controls.Add(_trHkBox);

			Button btnResetTr = new Button
			{
				Text = "恢复 Alt+D",
				Location = new Point(334, ty - 1),
				Size = new Size(120, 29),
				FlatStyle = FlatStyle.System
			};
			btnResetTr.Click += delegate
			{
				_copy.TranslateHotkey = HotkeyBinding.DefaultTranslate();
				_trHkBox.Text = _copy.TranslateHotkey.ToDisplayString();
				_trHkHint.Text = "已恢复默认截图翻译快捷键 Alt + D";
				_trHkHint.ForeColor = Color.FromArgb(22, 119, 255);
			};
			tabTranslate.Controls.Add(btnResetTr);

			_trHkHint = new Label
			{
				Text = "按下后框选或点击窗口，松手即在截图原位覆盖译文（类似有道截图翻译）",
				Location = new Point(16, ty + 32),
				Size = new Size(446, 18),
				ForeColor = Color.Gray,
				Font = new Font("Microsoft YaHei UI", 8.2f)
			};
			tabTranslate.Controls.Add(_trHkHint);

			ty += 60;
			tabTranslate.Controls.Add(MakeHeader("识别与翻译引擎", 14, ty));
			ty += 28;
			tabTranslate.Controls.Add(new Label
			{
				Text = "翻译引擎：",
				Location = new Point(16, ty + 4),
				AutoSize = true
			});
			_cmbProvider = new ComboBox
			{
				Location = new Point(112, ty),
				Size = new Size(342, 26),
				DropDownStyle = ComboBoxStyle.DropDownList
			};
			_cmbProvider.Items.AddRange(new object[]
			{
				"默认免费引擎（Windows 原生 OCR + 免费在线翻译）",
				"AI 视觉/大模型（OpenAI 兼容：GPT-4o / DeepSeek / Qwen-VL）",
				"AI 视觉大模型（Google Gemini API）"
			});
			_cmbProvider.SelectedIndex = MathUtil.Clamp((int)_copy.TranslateProvider, 0, 2);
			tabTranslate.Controls.Add(_cmbProvider);

			ty += 32;
			tabTranslate.Controls.Add(new Label
			{
				Text = "OCR 识别：",
				Location = new Point(16, ty + 4),
				AutoSize = true
			});
			_cmbOcrMode = new ComboBox
			{
				Location = new Point(112, ty),
				Size = new Size(342, 26),
				DropDownStyle = ComboBoxStyle.DropDownList
			};
			_cmbOcrMode.Items.AddRange(new object[]
			{
				"智能自动（本地优先，阿语等自动切换多语云端 OCR）",
				"多语云端 OCR（适合阿拉伯语 / 阿英混排页面）",
				"仅本地 Windows OCR（最快离线，需安装系统语言包）"
			});
			_cmbOcrMode.SelectedIndex = MathUtil.Clamp((int)_copy.OcrMode, 0, 2);
			tabTranslate.Controls.Add(_cmbOcrMode);

			ty += 32;
			tabTranslate.Controls.Add(new Label
			{
				Text = "默认目标语言：",
				Location = new Point(16, ty + 4),
				AutoSize = true
			});
			_cmbTargetLang = new ComboBox
			{
				Location = new Point(112, ty),
				Size = new Size(240, 26),
				DropDownStyle = ComboBoxStyle.DropDownList
			};
			_cmbTargetLang.Items.AddRange(new object[]
			{
				"自动检测（外语→中文 / 中文→英文）",
				"简体中文 (zh-CN)",
				"English (en)",
				"العربية 阿拉伯语 (ar)",
				"日本語 (ja)",
				"한국어 (ko)"
			});
			_cmbTargetLang.SelectedIndex = TargetLangToIndex(_copy.TranslateTargetLang);
			tabTranslate.Controls.Add(_cmbTargetLang);

			ty += 34;
			_aiPanel = new Panel
			{
				Location = new Point(14, ty),
				Size = new Size(448, 152),
				BorderStyle = BorderStyle.FixedSingle,
				BackColor = Color.FromArgb(249, 251, 254)
			};

			_aiPanel.Controls.Add(new Label
			{
				Text = "AI 模型接口配置（选填，仅在选择 AI 引擎时生效）",
				Location = new Point(10, 8),
				AutoSize = true,
				Font = new Font("Microsoft YaHei UI", 8.8f, FontStyle.Bold),
				ForeColor = Color.FromArgb(40, 50, 65)
			});

			_aiPanel.Controls.Add(new Label { Text = "API 地址：", Location = new Point(10, 35), AutoSize = true });
			_txtEndpoint = new TextBox
			{
				Location = new Point(92, 32),
				Size = new Size(342, 24),
				Text = _copy.AiApiEndpoint ?? string.Empty
			};
			_aiPanel.Controls.Add(_txtEndpoint);

			_aiPanel.Controls.Add(new Label { Text = "API Key：", Location = new Point(10, 67), AutoSize = true });
			_txtApiKey = new TextBox
			{
				Location = new Point(92, 64),
				Size = new Size(280, 24),
				UseSystemPasswordChar = true,
				Text = _copy.AiApiKey ?? string.Empty
			};
			_aiPanel.Controls.Add(_txtApiKey);

			_chkShowKey = new CheckBox
			{
				Text = "显示",
				Location = new Point(378, 66),
				AutoSize = true
			};
			_chkShowKey.CheckedChanged += delegate
			{
				_txtApiKey.UseSystemPasswordChar = !_chkShowKey.Checked;
			};
			_aiPanel.Controls.Add(_chkShowKey);

			_aiPanel.Controls.Add(new Label { Text = "模型名称：", Location = new Point(10, 99), AutoSize = true });
			_txtModel = new TextBox
			{
				Location = new Point(92, 96),
				Size = new Size(210, 24),
				Text = _copy.AiModel ?? string.Empty
			};
			_aiPanel.Controls.Add(_txtModel);

			_aiPanel.Controls.Add(new Label
			{
				Text = "提示：支持多模态视觉直译，若 AI 请求失败会自动回退免费引擎。",
				Location = new Point(10, 127),
				AutoSize = true,
				ForeColor = Color.FromArgb(100, 110, 125),
				Font = new Font("Microsoft YaHei UI", 8.1f)
			});

			tabTranslate.Controls.Add(_aiPanel);

			_cmbProvider.SelectedIndexChanged += delegate
			{
				SyncAiPanelState(true);
			};
			SyncAiPanelState(false);

			ty += 160;
			List<string> ocrTags = WindowsOcrService.GetInstalledOcrLanguageTags();
			bool hasArabicOcr = false;
			foreach (string t in ocrTags)
			{
				if (t.StartsWith("ar", StringComparison.OrdinalIgnoreCase))
				{
					hasArabicOcr = true;
					break;
				}
			}
			string ocrSummary = (ocrTags.Count > 0) ? string.Join(", ", ocrTags.ToArray()) : "无";
			LinkLabel lnkLang = new LinkLabel
			{
				Location = new Point(14, ty),
				Size = new Size(448, 20),
				Font = new Font("Microsoft YaHei UI", 8.2f),
				LinkColor = Color.FromArgb(22, 119, 255),
				Text = hasArabicOcr
					? ("已安装本地 Windows OCR 语言：" + ocrSummary + "（已支持离线阿语识别）")
					: ("本地 OCR 语言：" + ocrSummary + "（点此打开系统语言设置添加「阿拉伯语」即可离线秒识）")
			};
			if (!hasArabicOcr)
			{
				lnkLang.LinkClicked += delegate
				{
					try
					{
						System.Diagnostics.Process.Start("ms-settings:regionlanguage");
					}
					catch
					{
					}
				};
			}
			else
			{
				lnkLang.LinkArea = new LinkArea(0, 0);
			}
			tabTranslate.Controls.Add(lnkLang);

			ty += 22;
			Label trTips = new Label
			{
				Location = new Point(14, ty),
				Size = new Size(448, 42),
				BackColor = Color.FromArgb(244, 249, 255),
				BorderStyle = BorderStyle.FixedSingle,
				Padding = new Padding(6, 4, 6, 4),
				Font = new Font("Microsoft YaHei UI", 8.1f),
				ForeColor = Color.FromArgb(50, 68, 92),
				Text = "按住 Space 对照原图 · 悬停查看原文 · 右键可切换阿语/多语 OCR 重识 · Ctrl+C 复制译文"
			};
			tabTranslate.Controls.Add(trTips);

			// ===== Bottom Save / Cancel Buttons =====
			Button btnSave = new Button
			{
				Text = "保存设置",
				Location = new Point(304, 515),
				Size = new Size(92, 32),
				BackColor = Color.FromArgb(7, 193, 96),
				ForeColor = Color.White,
				FlatStyle = FlatStyle.Flat
			};
			btnSave.FlatAppearance.BorderSize = 0;
			btnSave.Click += delegate
			{
				if (_copy.CaptureHotkey.SameAs(_copy.TranslateHotkey))
				{
					MessageBox.Show(this, "普通截图快捷键与截图翻译快捷键不能相同，请修改其中一个。", "快捷键冲突", MessageBoxButtons.OK, MessageBoxIcon.Warning);
					return;
				}
				_copy.EnableWindowAutoDetect = _chkDetect.Checked;
				_copy.ShowCopyNotification = _chkNotify.Checked;
				_copy.LaunchAtStartup = _chkStartup.Checked;
				_copy.AutoSaveEnabled = _chkAutoSave.Checked;
				_copy.AutoSaveDirectory = _txtDir.Text.Trim();
				_copy.DefaultSizePreset = _cmbSize.SelectedIndex;
				_copy.MagnifierUseHex = _cmbHex.SelectedIndex == 0;
				_copy.DefaultColor = _selectedColor;

				_copy.TranslateProvider = (TranslateProviderType)MathUtil.Clamp(_cmbProvider.SelectedIndex, 0, 2);
				_copy.OcrMode = (OcrModeType)MathUtil.Clamp(_cmbOcrMode.SelectedIndex, 0, 2);
				_copy.TranslateTargetLang = IndexToTargetLang(_cmbTargetLang.SelectedIndex);
				_copy.AiApiEndpoint = _txtEndpoint.Text.Trim();
				_copy.AiApiKey = _txtApiKey.Text.Trim();
				_copy.AiModel = _txtModel.Text.Trim();

				base.DialogResult = DialogResult.OK;
				Close();
			};
			base.Controls.Add(btnSave);

			Button btnCancel = new Button
			{
				Text = "取消",
				Location = new Point(406, 515),
				Size = new Size(90, 32),
				FlatStyle = FlatStyle.System,
				DialogResult = DialogResult.Cancel
			};
			base.Controls.Add(btnCancel);
			base.AcceptButton = btnSave;
			base.CancelButton = btnCancel;
		}

		private void SyncAiPanelState(bool fillDefaults)
		{
			bool isAi = _cmbProvider.SelectedIndex != 0;
			_aiPanel.Enabled = isAi;
			if (!fillDefaults || !isAi)
			{
				return;
			}
			if (_cmbProvider.SelectedIndex == 2)
			{
				if (string.IsNullOrEmpty(_txtEndpoint.Text.Trim()) || _txtEndpoint.Text.Contains("openai.com"))
				{
					_txtEndpoint.Text = "https://generativelanguage.googleapis.com";
				}
				if (string.IsNullOrEmpty(_txtModel.Text.Trim()) || _txtModel.Text.StartsWith("gpt-"))
				{
					_txtModel.Text = "gemini-2.5-flash";
				}
			}
			else if (_cmbProvider.SelectedIndex == 1)
			{
				if (string.IsNullOrEmpty(_txtEndpoint.Text.Trim()) || _txtEndpoint.Text.Contains("googleapis.com"))
				{
					_txtEndpoint.Text = "https://api.openai.com/v1/chat/completions";
				}
				if (string.IsNullOrEmpty(_txtModel.Text.Trim()) || _txtModel.Text.StartsWith("gemini-"))
				{
					_txtModel.Text = "gpt-4o-mini";
				}
			}
		}

		private static int TargetLangToIndex(string code)
		{
			switch (code)
			{
				case "zh-CN": return 1;
				case "en": return 2;
				case "ar": return 3;
				case "ja": return 4;
				case "ko": return 5;
				default: return 0;
			}
		}

		private static string IndexToTargetLang(int idx)
		{
			switch (idx)
			{
				case 1: return "zh-CN";
				case 2: return "en";
				case 3: return "ar";
				case 4: return "ja";
				case 5: return "ko";
				default: return "auto";
			}
		}

		protected override void OnHandleCreated(EventArgs e)
		{
			base.OnHandleCreated(e);
			NativeMethods.TryApplyRoundedCorners(base.Handle);
		}

		private static Label MakeHeader(string text, int x, int y)
		{
			Label label = new Label();
			label.Text = text;
			label.Location = new Point(x, y);
			label.AutoSize = true;
			label.Font = new Font("Microsoft YaHei UI", 10f, FontStyle.Bold);
			label.ForeColor = Color.FromArgb(30, 35, 42);
			return label;
		}

		private void BuildSwatches()
		{
			_colorPanel.Controls.Clear();
			int num = 0;
			Color[] palette = AppIconFactory.Palette;
			foreach (Color color in palette)
			{
				Color captured = color;
				Panel panel = new Panel();
				panel.Location = new Point(num, 2);
				panel.Size = new Size(22, 22);
				panel.BackColor = captured;
				panel.Cursor = Cursors.Hand;
				panel.BorderStyle = ((captured.ToArgb() != _selectedColor.ToArgb()) ? BorderStyle.FixedSingle : BorderStyle.Fixed3D);
				panel.Click += delegate
				{
					_selectedColor = captured;
					BuildSwatches();
				};
				_colorPanel.Controls.Add(panel);
				num += 30;
			}
		}

		private void OnCaptureHotkeyKeyDown(object sender, KeyEventArgs e)
		{
			HandleHotkeyInput(e, false);
		}

		private void OnTranslateHotkeyKeyDown(object sender, KeyEventArgs e)
		{
			HandleHotkeyInput(e, true);
		}

		private void HandleHotkeyInput(KeyEventArgs e, bool isTranslate)
		{
			e.SuppressKeyPress = true;
			e.Handled = true;
			int keyCode = (int)e.KeyCode;
			if (HotkeyBinding.IsModifierVirtualKey(keyCode))
			{
				return;
			}
			HotkeyModifiers mods = HotkeyModifiers.None;
			if (e.Control) mods |= HotkeyModifiers.Control;
			if (e.Alt) mods |= HotkeyModifiers.Alt;
			if (e.Shift) mods |= HotkeyModifiers.Shift;
			HotkeyBinding binding = new HotkeyBinding
			{
				Modifiers = mods,
				VirtualKey = keyCode
			};
			Label hint = isTranslate ? _trHkHint : _hkHint;
			TextBox box = isTranslate ? _trHkBox : _hkBox;
			if (!binding.IsValid())
			{
				hint.Text = "请配合 Ctrl / Alt / Shift，或单独使用 F1-F12 / PrtSc";
				hint.ForeColor = Color.FromArgb(220, 60, 60);
				return;
			}
			if (isTranslate)
			{
				_copy.TranslateHotkey = binding;
			}
			else
			{
				_copy.CaptureHotkey = binding;
			}
			box.Text = binding.ToDisplayString();
			hint.Text = "已录入新快捷键：" + binding.ToDisplayString() + "（保存后生效）";
			hint.ForeColor = isTranslate ? Color.FromArgb(22, 119, 255) : Color.FromArgb(7, 160, 80);
		}
	}
}
