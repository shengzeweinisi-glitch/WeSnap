using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;
using System.Threading;
using System.Windows.Forms;

namespace WeSnap
{
	internal sealed class TranslateOverlayForm : Form
	{
		private const int BorderPx = 2;

		private static readonly Color AccentBlue = Color.FromArgb(22, 119, 255);

		private readonly Bitmap _origImg;

		private readonly AppSettings _settings;

		private readonly ContextMenuStrip _menu;

		private readonly System.Windows.Forms.Timer _animTimer;

		private readonly System.Windows.Forms.Timer _hudTimer;

		private readonly ToolTip _blockTip;

		private Bitmap _translatedImg;

		private TranslationResult _result;

		private bool _isLoading = true;

		private bool _showOriginal;

		private bool _spacePeek;

		private float _scanY;

		private float _zoom = 1f;

		private bool _dragging;

		private Point _dragCursor;

		private Point _dragWin;

		private bool _hovered;

		private string _hud;

		private string _targetLang;

		private int _requestSeq;

		private int _lastTipBlock = -1;

		private Form _barForm;

		private Button _btnToggleOrig;

		private Button _btnCompare;

		private Button _btnCopyText;

		private Button _btnCopyImg;

		private ComboBox _cmbLang;

		private Button _btnClose;

		private Form _compareForm;

		private TextBox _txtOrig;

		private TextBox _txtTrans;

		private Label _lblMeta;

		public event Action CloseAllRequested;

		public TranslateOverlayForm(Bitmap capturedImg, Rectangle screenBounds, AppSettings settings)
		{
			_origImg = capturedImg;
			_settings = settings;
			_targetLang = (settings != null && !string.IsNullOrEmpty(settings.TranslateTargetLang)) ? settings.TranslateTargetLang : "auto";

			base.FormBorderStyle = FormBorderStyle.None;
			base.StartPosition = FormStartPosition.Manual;
			base.ShowInTaskbar = false;
			base.TopMost = true;
			base.KeyPreview = true;
			Cursor = Cursors.SizeAll;
			SetStyle(ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);

			base.Location = new Point(screenBounds.Left - BorderPx, screenBounds.Top - BorderPx);
			base.Size = new Size(Math.Max(36, _origImg.Width + BorderPx * 2), Math.Max(28, _origImg.Height + BorderPx * 2));

			_blockTip = new ToolTip();
			_blockTip.InitialDelay = 300;
			_blockTip.AutoPopDelay = 8000;

			_animTimer = new System.Windows.Forms.Timer();
			_animTimer.Interval = 28;
			_animTimer.Tick += delegate
			{
				if (!_isLoading)
				{
					_animTimer.Stop();
					return;
				}
				_scanY += Math.Max(3f, (float)base.Height / 42f);
				if (_scanY > base.Height)
				{
					_scanY = 0f;
				}
				Invalidate();
			};

			_hudTimer = new System.Windows.Forms.Timer();
			_hudTimer.Interval = 1100;
			_hudTimer.Tick += delegate
			{
				_hudTimer.Stop();
				_hud = null;
				Invalidate();
			};

			_menu = BuildContextMenu();
			ContextMenuStrip = _menu;

			BuildActionBar();
		}

		private ContextMenuStrip BuildContextMenu()
		{
			ContextMenuStrip m = new ContextMenuStrip();
			m.Items.Add("复制译文 (Ctrl+C)", null, delegate { CopyTranslatedText(); });
			m.Items.Add("复制译文图片 (Ctrl+Shift+C)", null, delegate { CopyCurrentImage(); });
			m.Items.Add("复制识别原文", null, delegate { CopyOriginalText(); });
			m.Items.Add(new ToolStripSeparator());
			m.Items.Add("切换 原图 / 译文 (Space)", null, delegate { ToggleOriginalView(); });
			m.Items.Add("打开 / 关闭 文本对照面板", null, delegate { ToggleCompareDrawer(); });
			m.Items.Add("重新翻译", null, delegate { StartTranslation(false); });
			m.Items.Add("使用阿语 / 多语 OCR 重新识别", null, delegate { StartTranslation(true); });
			m.Items.Add(new ToolStripSeparator());
			m.Items.Add("另存为译文图片... (Ctrl+S)", null, delegate { SaveCurrentImage(); });
			m.Items.Add("还原 100% 大小 (0)", null, delegate
			{
				_zoom = 1f;
				base.Opacity = 1.0;
				ApplyZoom();
				ShowHud("100%");
			});
			ToolStripMenuItem topItem = new ToolStripMenuItem("始终置顶");
			topItem.Checked = true;
			topItem.CheckOnClick = true;
			topItem.CheckedChanged += delegate
			{
				base.TopMost = topItem.Checked;
				if (_barForm != null && !_barForm.IsDisposed) _barForm.TopMost = topItem.Checked;
				if (_compareForm != null && !_compareForm.IsDisposed) _compareForm.TopMost = topItem.Checked;
			};
			m.Items.Add(topItem);
			m.Items.Add(new ToolStripSeparator());
			m.Items.Add("关闭此翻译贴图 (Esc)", null, delegate { Close(); });
			m.Items.Add("关闭所有翻译贴图", null, delegate
			{
				Action h = this.CloseAllRequested;
				if (h != null) h();
			});
			return m;
		}

		private void BuildActionBar()
		{
			_barForm = new Form();
			_barForm.FormBorderStyle = FormBorderStyle.None;
			_barForm.StartPosition = FormStartPosition.Manual;
			_barForm.ShowInTaskbar = false;
			_barForm.TopMost = true;
			_barForm.BackColor = Color.White;
			_barForm.Font = new Font("Microsoft YaHei UI", 8.5f);
			_barForm.KeyPreview = true;
			_barForm.KeyDown += delegate(object s, KeyEventArgs e)
			{
				if (e.KeyCode == Keys.Escape)
				{
					Close();
				}
			};
			_barForm.Paint += delegate(object s, PaintEventArgs e)
			{
				e.Graphics.SmoothingMode = SmoothingMode.HighQuality;
				using (GraphicsPath p = AppIconFactory.CreateRoundedRect(new RectangleF(0.5f, 0.5f, _barForm.Width - 1.5f, _barForm.Height - 1.5f), 8f))
				using (Pen pen = new Pen(Color.FromArgb(212, 220, 230), 1f))
				{
					e.Graphics.DrawPath(pen, p);
				}
			};

			int x = 8;
			_btnToggleOrig = MakeBarButton("原图", x, 44);
			_btnToggleOrig.Click += delegate { ToggleOriginalView(); };
			_barForm.Controls.Add(_btnToggleOrig);
			x += 48;

			_btnCompare = MakeBarButton("对照", x, 44);
			_btnCompare.Click += delegate { ToggleCompareDrawer(); };
			_barForm.Controls.Add(_btnCompare);
			x += 48;

			_btnCopyText = MakeBarButton("复制译文", x, 66);
			_btnCopyText.Click += delegate { CopyTranslatedText(); };
			_barForm.Controls.Add(_btnCopyText);
			x += 70;

			_btnCopyImg = MakeBarButton("复制译图", x, 66);
			_btnCopyImg.Click += delegate { CopyCurrentImage(); };
			_barForm.Controls.Add(_btnCopyImg);
			x += 70;

			_cmbLang = new ComboBox();
			_cmbLang.Location = new Point(x, 7);
			_cmbLang.Size = new Size(58, 22);
			_cmbLang.DropDownStyle = ComboBoxStyle.DropDownList;
			_cmbLang.Font = new Font("Microsoft YaHei UI", 8.2f);
			_cmbLang.Items.AddRange(new object[] { "自动", "中文", "英文", "阿语", "日文", "韩文" });
			_cmbLang.SelectedIndex = LangCodeToIndex(_targetLang);
			_cmbLang.SelectedIndexChanged += delegate
			{
				string nextLang = IndexToLangCode(_cmbLang.SelectedIndex);
				if (!string.Equals(nextLang, _targetLang, StringComparison.OrdinalIgnoreCase))
				{
					_targetLang = nextLang;
					StartTranslation(false);
				}
			};
			_barForm.Controls.Add(_cmbLang);
			x += 64;

			_btnClose = MakeBarButton("×", x, 28);
			_btnClose.Font = new Font("Segoe UI", 10.5f, FontStyle.Bold);
			_btnClose.ForeColor = Color.FromArgb(120, 128, 138);
			_btnClose.FlatAppearance.MouseOverBackColor = Color.FromArgb(255, 236, 236);
			_btnClose.MouseEnter += delegate { _btnClose.ForeColor = Color.FromArgb(229, 57, 53); };
			_btnClose.MouseLeave += delegate { _btnClose.ForeColor = Color.FromArgb(120, 128, 138); };
			_btnClose.Click += delegate { Close(); };
			_barForm.Controls.Add(_btnClose);
			x += 34;

			_barForm.Size = new Size(x + 4, 36);
			using (GraphicsPath rPath = AppIconFactory.CreateRoundedRect(new RectangleF(0f, 0f, _barForm.Width, _barForm.Height), 8f))
			{
				_barForm.Region = new Region(rPath);
			}
		}

		private static Button MakeBarButton(string text, int x, int w)
		{
			Button b = new Button();
			b.Text = text;
			b.Location = new Point(x, 5);
			b.Size = new Size(w, 26);
			b.FlatStyle = FlatStyle.Flat;
			b.FlatAppearance.BorderSize = 0;
			b.FlatAppearance.MouseOverBackColor = Color.FromArgb(234, 243, 255);
			b.FlatAppearance.MouseDownBackColor = Color.FromArgb(212, 229, 253);
			b.BackColor = Color.Transparent;
			b.ForeColor = Color.FromArgb(46, 54, 66);
			b.Cursor = Cursors.Hand;
			b.TabStop = false;
			return b;
		}

		private static int LangCodeToIndex(string code)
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

		private static string IndexToLangCode(int idx)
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

		protected override void OnShown(EventArgs e)
		{
			base.OnShown(e);
			PositionDockedForms();
			if (_barForm != null && !_barForm.IsDisposed)
			{
				_barForm.Owner = this;
				_barForm.Show();
				NativeMethods.TryApplyRoundedCorners(_barForm.Handle);
			}
			StartTranslation(false);
		}

		protected override void OnLocationChanged(EventArgs e)
		{
			base.OnLocationChanged(e);
			PositionDockedForms();
		}

		protected override void OnSizeChanged(EventArgs e)
		{
			base.OnSizeChanged(e);
			PositionDockedForms();
		}

		private void PositionDockedForms()
		{
			if (_barForm == null || _barForm.IsDisposed)
			{
				return;
			}
			Rectangle wa = Screen.FromControl(this).WorkingArea;
			int barW = _barForm.Width;
			int barH = _barForm.Height;

			int bx = MathUtil.Clamp(base.Right - barW, wa.Left + 4, Math.Max(wa.Left + 4, wa.Right - barW - 4));
			int by = base.Bottom + 6;
			if (by + barH > wa.Bottom - 4)
			{
				by = Math.Max(wa.Top + 4, base.Top - barH - 6);
			}
			_barForm.Location = new Point(bx, by);

			if (_compareForm != null && !_compareForm.IsDisposed && _compareForm.Visible)
			{
				int cw = _compareForm.Width;
				int ch = _compareForm.Height;
				int cx = MathUtil.Clamp(bx, wa.Left + 4, Math.Max(wa.Left + 4, wa.Right - cw - 4));
				int cy = (by >= base.Bottom) ? (by + barH + 6) : (by - ch - 6);
				if (cy + ch > wa.Bottom - 4)
				{
					cy = Math.Max(wa.Top + 4, base.Top - ch - barH - 12);
				}
				if (cy < wa.Top + 4)
				{
					cy = wa.Top + 4;
				}
				_compareForm.Location = new Point(cx, cy);
			}
		}

		private void StartTranslation(bool forceCloudOcr)
		{
			int seq = Interlocked.Increment(ref _requestSeq);
			_isLoading = true;
			_showOriginal = false;
			_scanY = 0f;
			UpdateToggleButtonLabel();
			_animTimer.Start();
			Invalidate();

			Bitmap cloneForWorker = new Bitmap(_origImg);
			string targetLang = _targetLang;
			AppSettings settingsCopy = (_settings != null) ? _settings.Clone() : new AppSettings();

			ThreadPool.QueueUserWorkItem(delegate
			{
				TranslationResult res = null;
				Bitmap rendered = null;
				try
				{
					res = TranslationService.TranslateImage(cloneForWorker, settingsCopy, targetLang, forceCloudOcr);
					if (res.Success && res.Blocks.Count > 0)
					{
						rendered = TranslationOverlayRenderer.RenderInPlace(cloneForWorker, res.Blocks);
					}
				}
				catch (Exception ex)
				{
					res = new TranslationResult
					{
						Success = false,
						ErrorMessage = "翻译异常：" + ex.Message
					};
				}
				finally
				{
					cloneForWorker.Dispose();
				}

				try
				{
					if (base.IsDisposed || !base.IsHandleCreated)
					{
						if (rendered != null) rendered.Dispose();
						return;
					}
					BeginInvoke((Action)delegate
					{
						if (base.IsDisposed || seq != _requestSeq)
						{
							if (rendered != null) rendered.Dispose();
							return;
						}
						_isLoading = false;
						_animTimer.Stop();
						_result = res;
						if (_translatedImg != null)
						{
							_translatedImg.Dispose();
							_translatedImg = null;
						}
						_translatedImg = rendered;

						if (_result != null && _result.Success)
						{
							if (!string.IsNullOrEmpty(_result.ErrorMessage))
							{
								ShowHud(_result.ErrorMessage);
							}
						}
						else if (_result != null && !string.IsNullOrEmpty(_result.ErrorMessage))
						{
							ShowHud(_result.ErrorMessage);
						}

						SyncCompareDrawerContent();
						Invalidate();
					});
				}
				catch
				{
					if (rendered != null) rendered.Dispose();
				}
			});
		}

		private void ToggleOriginalView()
		{
			if (_isLoading || _translatedImg == null)
			{
				return;
			}
			_showOriginal = !_showOriginal;
			UpdateToggleButtonLabel();
			ShowHud(_showOriginal ? "正在查看原图" : "已恢复译文覆盖");
			Invalidate();
		}

		private void UpdateToggleButtonLabel()
		{
			if (_btnToggleOrig == null || _btnToggleOrig.IsDisposed) return;
			bool showingOrig = _showOriginal || _spacePeek;
			_btnToggleOrig.Text = showingOrig ? "译文" : "原图";
			_btnToggleOrig.ForeColor = showingOrig ? AccentBlue : Color.FromArgb(44, 52, 64);
		}

		private void ToggleCompareDrawer()
		{
			if (_compareForm != null && !_compareForm.IsDisposed && _compareForm.Visible)
			{
				_compareForm.Hide();
				_btnCompare.ForeColor = Color.FromArgb(44, 52, 64);
				return;
			}

			if (_compareForm == null || _compareForm.IsDisposed)
			{
				_compareForm = new Form();
				_compareForm.FormBorderStyle = FormBorderStyle.None;
				_compareForm.StartPosition = FormStartPosition.Manual;
				_compareForm.ShowInTaskbar = false;
				_compareForm.TopMost = base.TopMost;
				_compareForm.BackColor = Color.White;
				_compareForm.Font = new Font("Microsoft YaHei UI", 9f);
				_compareForm.Size = new Size(Math.Max(360, Math.Min(520, base.Width)), 220);
				_compareForm.KeyPreview = true;
				_compareForm.KeyDown += delegate(object s, KeyEventArgs e)
				{
					if (e.KeyCode == Keys.Escape)
					{
						_compareForm.Hide();
						_btnCompare.ForeColor = Color.FromArgb(44, 52, 64);
					}
				};
				_compareForm.Paint += delegate(object s, PaintEventArgs e)
				{
					using (Pen p = new Pen(Color.FromArgb(206, 214, 224), 1f))
					{
						e.Graphics.DrawRectangle(p, 0, 0, _compareForm.Width - 1, _compareForm.Height - 1);
					}
				};

				_lblMeta = new Label();
				_lblMeta.Location = new Point(10, 8);
				_lblMeta.Size = new Size(_compareForm.Width - 20, 18);
				_lblMeta.ForeColor = Color.FromArgb(100, 110, 122);
				_lblMeta.Font = new Font("Microsoft YaHei UI", 8f);
				_compareForm.Controls.Add(_lblMeta);

				Label lbl1 = new Label { Text = "识别原文", Location = new Point(10, 28), AutoSize = true, ForeColor = Color.FromArgb(80, 88, 98), Font = new Font("Microsoft YaHei UI", 8.2f, FontStyle.Bold) };
				_compareForm.Controls.Add(lbl1);

				_txtOrig = new TextBox();
				_txtOrig.Multiline = true;
				_txtOrig.ReadOnly = true;
				_txtOrig.ScrollBars = ScrollBars.Vertical;
				_txtOrig.BackColor = Color.FromArgb(247, 249, 252);
				_txtOrig.BorderStyle = BorderStyle.FixedSingle;
				_txtOrig.Location = new Point(10, 46);
				_txtOrig.Size = new Size(_compareForm.Width - 20, 68);
				_compareForm.Controls.Add(_txtOrig);

				Label lbl2 = new Label { Text = "翻译结果", Location = new Point(10, 120), AutoSize = true, ForeColor = AccentBlue, Font = new Font("Microsoft YaHei UI", 8.2f, FontStyle.Bold) };
				_compareForm.Controls.Add(lbl2);

				_txtTrans = new TextBox();
				_txtTrans.Multiline = true;
				_txtTrans.ReadOnly = true;
				_txtTrans.ScrollBars = ScrollBars.Vertical;
				_txtTrans.BackColor = Color.FromArgb(244, 249, 255);
				_txtTrans.BorderStyle = BorderStyle.FixedSingle;
				_txtTrans.Location = new Point(10, 138);
				_txtTrans.Size = new Size(_compareForm.Width - 20, 72);
				_compareForm.Controls.Add(_txtTrans);

				_compareForm.Owner = this;
			}

			SyncCompareDrawerContent();
			PositionDockedForms();
			_compareForm.Show();
			NativeMethods.TryApplyRoundedCorners(_compareForm.Handle);
			_btnCompare.ForeColor = AccentBlue;
		}

		private void SyncCompareDrawerContent()
		{
			if (_compareForm == null || _compareForm.IsDisposed)
			{
				return;
			}
			if (_result == null)
			{
				_lblMeta.Text = "正在翻译...";
				_txtOrig.Text = string.Empty;
				_txtTrans.Text = string.Empty;
				return;
			}
			if (!_result.Success)
			{
				_lblMeta.Text = "翻译未完成";
				_txtOrig.Text = _result.GetFullOriginalText();
				_txtTrans.Text = _result.ErrorMessage;
				return;
			}
			_lblMeta.Text = "引擎：" + _result.ProviderUsed + "  |  目标语言：" + TranslationService.GetLanguageDisplayName(_result.TargetLang);
			string origTxt = _result.GetFullOriginalText();
			string transTxt = _result.GetFullTranslatedText();
			_txtOrig.RightToLeft = WindowsOcrService.ContainsArabic(origTxt) ? RightToLeft.Yes : RightToLeft.No;
			_txtTrans.RightToLeft = WindowsOcrService.ContainsArabic(transTxt) ? RightToLeft.Yes : RightToLeft.No;
			_txtOrig.Text = origTxt;
			_txtTrans.Text = transTxt;
		}

		private void CopyTranslatedText()
		{
			if (_result == null || !_result.Success)
			{
				ShowHud("暂无可复制译文");
				return;
			}
			string txt = _result.GetFullTranslatedText();
			if (ClipboardService.CopyText(txt))
			{
				ShowHud("已复制全部译文");
			}
		}

		private void CopyOriginalText()
		{
			if (_result == null)
			{
				ShowHud("暂无可复制原文");
				return;
			}
			string txt = _result.GetFullOriginalText();
			if (ClipboardService.CopyText(txt))
			{
				ShowHud("已复制识别原文");
			}
		}

		private void CopyCurrentImage()
		{
			Bitmap img = (_translatedImg != null && !_showOriginal) ? _translatedImg : _origImg;
			if (ClipboardService.CopyImage(img))
			{
				ShowHud((_translatedImg != null && !_showOriginal) ? "已复制译文图片" : "已复制原图");
			}
		}

		private void SaveCurrentImage()
		{
			Bitmap img = (_translatedImg != null && !_showOriginal) ? _translatedImg : _origImg;
			using (SaveFileDialog dlg = new SaveFileDialog())
			{
				dlg.Title = "保存翻译截图";
				dlg.InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyPictures);
				dlg.FileName = "WeSnap_Translate_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".png";
				dlg.Filter = "PNG 图片 (*.png)|*.png|JPEG 图片 (*.jpg)|*.jpg|BMP 位图 (*.bmp)|*.bmp";
				bool prevTop = base.TopMost;
				SetAllTopMost(false);
				try
				{
					if (dlg.ShowDialog(this) == DialogResult.OK)
					{
						ImageFormat fmt = ImageFormat.Png;
						string ext = Path.GetExtension(dlg.FileName).ToLowerInvariant();
						if (ext == ".jpg" || ext == ".jpeg") fmt = ImageFormat.Jpeg;
						else if (ext == ".bmp") fmt = ImageFormat.Bmp;
						img.Save(dlg.FileName, fmt);
						ShowHud("已保存");
					}
				}
				finally
				{
					SetAllTopMost(prevTop);
				}
			}
		}

		private void SetAllTopMost(bool top)
		{
			base.TopMost = top;
			if (_barForm != null && !_barForm.IsDisposed) _barForm.TopMost = top;
			if (_compareForm != null && !_compareForm.IsDisposed) _compareForm.TopMost = top;
		}

		private void ShowHud(string text)
		{
			_hud = text;
			_hudTimer.Stop();
			_hudTimer.Interval = (text != null && text.Length > 18) ? 2600 : 1100;
			_hudTimer.Start();
			Invalidate();
		}

		private void ApplyZoom()
		{
			int cx = base.Left + base.Width / 2;
			int cy = base.Top + base.Height / 2;
			int nw = Math.Max(36, (int)Math.Round(_origImg.Width * _zoom) + BorderPx * 2);
			int nh = Math.Max(28, (int)Math.Round(_origImg.Height * _zoom) + BorderPx * 2);
			base.Bounds = new Rectangle(cx - nw / 2, cy - nh / 2, nw, nh);
			Invalidate();
		}

		protected override void OnMouseEnter(EventArgs e)
		{
			base.OnMouseEnter(e);
			_hovered = true;
			Invalidate();
		}

		protected override void OnMouseLeave(EventArgs e)
		{
			base.OnMouseLeave(e);
			_hovered = false;
			_lastTipBlock = -1;
			_blockTip.SetToolTip(this, string.Empty);
			Invalidate();
		}

		protected override void OnMouseDown(MouseEventArgs e)
		{
			base.OnMouseDown(e);
			if (e.Button == MouseButtons.Left)
			{
				_dragging = true;
				_dragCursor = Cursor.Position;
				_dragWin = base.Location;
			}
		}

		protected override void OnMouseMove(MouseEventArgs e)
		{
			base.OnMouseMove(e);
			if (_dragging)
			{
				Point p = Cursor.Position;
				base.Location = new Point(_dragWin.X + p.X - _dragCursor.X, _dragWin.Y + p.Y - _dragCursor.Y);
				return;
			}

			// Hover tooltip showing original text for the hovered translated block
			if (!_isLoading && _result != null && _result.Success && _result.Blocks.Count > 0)
			{
				float imgX = (float)(e.X - BorderPx) / _zoom;
				float imgY = (float)(e.Y - BorderPx) / _zoom;
				int hit = -1;
				for (int i = 0; i < _result.Blocks.Count; i++)
				{
					RectangleF b = _result.Blocks[i].Bounds;
					if (imgX >= b.Left - 4f && imgX <= b.Right + 4f && imgY >= b.Top - 4f && imgY <= b.Bottom + 4f)
					{
						hit = i;
						break;
					}
				}
				if (hit != _lastTipBlock)
				{
					_lastTipBlock = hit;
					if (hit >= 0)
					{
						_blockTip.SetToolTip(this, "原文：" + _result.Blocks[hit].OriginalText);
					}
					else
					{
						_blockTip.SetToolTip(this, string.Empty);
					}
				}
			}
		}

		protected override void OnMouseUp(MouseEventArgs e)
		{
			base.OnMouseUp(e);
			if (e.Button == MouseButtons.Left)
			{
				_dragging = false;
			}
		}

		protected override void OnMouseWheel(MouseEventArgs e)
		{
			base.OnMouseWheel(e);
			if ((Control.ModifierKeys & Keys.Control) == Keys.Control)
			{
				base.Opacity = MathUtil.Clamp(Math.Round(base.Opacity + ((e.Delta > 0) ? 0.1 : (-0.1)), 2), 0.25, 1.0);
				ShowHud("透明度 " + (int)Math.Round(base.Opacity * 100.0) + "%");
			}
			else
			{
				_zoom = MathUtil.Clamp(_zoom * ((e.Delta > 0) ? 1.1f : 0.9090909f), 0.25f, 4f);
				ApplyZoom();
				ShowHud((int)Math.Round(_zoom * 100f) + "%");
			}
		}

		protected override void OnKeyDown(KeyEventArgs e)
		{
			base.OnKeyDown(e);
			if (e.KeyCode == Keys.Escape)
			{
				Close();
			}
			else if (e.KeyCode == Keys.Space && !_isLoading && _translatedImg != null)
			{
				if (!_spacePeek)
				{
					_spacePeek = true;
					UpdateToggleButtonLabel();
					Invalidate();
				}
			}
			else if (e.Control && e.Shift && e.KeyCode == Keys.C)
			{
				CopyCurrentImage();
			}
			else if (e.Control && e.KeyCode == Keys.C)
			{
				CopyTranslatedText();
			}
			else if (e.Control && e.KeyCode == Keys.S)
			{
				SaveCurrentImage();
			}
			else if (e.KeyCode == Keys.D0 || e.KeyCode == Keys.NumPad0)
			{
				_zoom = 1f;
				base.Opacity = 1.0;
				ApplyZoom();
				ShowHud("100%");
			}
		}

		protected override void OnKeyUp(KeyEventArgs e)
		{
			base.OnKeyUp(e);
			if (e.KeyCode == Keys.Space && _spacePeek)
			{
				_spacePeek = false;
				UpdateToggleButtonLabel();
				Invalidate();
			}
		}

		protected override void OnPaint(PaintEventArgs e)
		{
			Graphics g = e.Graphics;
			Bitmap toDraw = (!_isLoading && _translatedImg != null && !_showOriginal && !_spacePeek) ? _translatedImg : _origImg;

			g.InterpolationMode = (Math.Abs(_zoom - 1f) < 0.01f) ? InterpolationMode.NearestNeighbor : InterpolationMode.HighQualityBicubic;
			g.DrawImage(toDraw, new Rectangle(BorderPx, BorderPx, base.Width - BorderPx * 2, base.Height - BorderPx * 2));

			if (_isLoading)
			{
				using (SolidBrush dim = new SolidBrush(Color.FromArgb(65, 12, 24, 48)))
				{
					g.FillRectangle(dim, BorderPx, BorderPx, base.Width - BorderPx * 2, base.Height - BorderPx * 2);
				}
				// Animated scanning bar
				float bandH = 26f;
				RectangleF scanRect = new RectangleF(BorderPx, _scanY - bandH, base.Width - BorderPx * 2, bandH);
				using (LinearGradientBrush lgb = new LinearGradientBrush(
					new PointF(0f, scanRect.Top),
					new PointF(0f, scanRect.Bottom + 0.1f),
					Color.FromArgb(0, AccentBlue),
					Color.FromArgb(140, AccentBlue)))
				{
					g.FillRectangle(lgb, scanRect);
				}
				using (Pen linePen = new Pen(Color.FromArgb(230, 80, 170, 255), 2f))
				{
					g.DrawLine(linePen, BorderPx, _scanY, base.Width - BorderPx, _scanY);
				}
				DrawPill(g, "正在识别并翻译...", Color.FromArgb(220, 22, 119, 255));
			}
			else if (!string.IsNullOrEmpty(_hud))
			{
				DrawPill(g, _hud, Color.FromArgb(215, 22, 26, 32));
			}

			Color borderCol = _isLoading ? AccentBlue : (_hovered ? Color.FromArgb(64, 150, 255) : Color.FromArgb(196, 206, 218));
			using (Pen pen = new Pen(borderCol, _isLoading ? 2f : 1.5f))
			{
				g.DrawRectangle(pen, 0.75f, 0.75f, base.Width - 1.5f, base.Height - 1.5f);
			}
		}

		private void DrawPill(Graphics g, string text, Color bgColor)
		{
			g.SmoothingMode = SmoothingMode.AntiAlias;
			g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
			using (Font font = new Font("Microsoft YaHei UI", 12f, FontStyle.Bold, GraphicsUnit.Pixel))
			{
				float maxW = Math.Max(80f, base.Width - 24f);
				SizeF sz = g.MeasureString(text, font, new SizeF(maxW, 200f));
				float pw = Math.Min(maxW + 18f, sz.Width + 20f);
				float ph = Math.Max(28f, sz.Height + 12f);
				RectangleF r = new RectangleF((base.Width - pw) * 0.5f, Math.Max(6f, (base.Height - ph) * 0.5f), pw, ph);
				using (GraphicsPath path = AppIconFactory.CreateRoundedRect(r, 6f))
				using (SolidBrush br = new SolidBrush(bgColor))
				{
					g.FillPath(br, path);
				}
				using (StringFormat sf = new StringFormat())
				{
					sf.Alignment = StringAlignment.Center;
					sf.LineAlignment = StringAlignment.Center;
					g.DrawString(text, font, Brushes.White, r, sf);
				}
			}
		}

		protected override void OnFormClosing(FormClosingEventArgs e)
		{
			base.OnFormClosing(e);
			Interlocked.Increment(ref _requestSeq);
			_animTimer.Stop();
			if (_compareForm != null && !_compareForm.IsDisposed)
			{
				_compareForm.Close();
			}
			if (_barForm != null && !_barForm.IsDisposed)
			{
				_barForm.Close();
			}
		}

		protected override void Dispose(bool disposing)
		{
			if (disposing)
			{
				_animTimer.Dispose();
				_hudTimer.Dispose();
				_blockTip.Dispose();
				_menu.Dispose();
				if (_translatedImg != null) _translatedImg.Dispose();
				if (_origImg != null) _origImg.Dispose();
				if (_compareForm != null && !_compareForm.IsDisposed) _compareForm.Dispose();
				if (_barForm != null && !_barForm.IsDisposed) _barForm.Dispose();
			}
			base.Dispose(disposing);
		}
	}
}
