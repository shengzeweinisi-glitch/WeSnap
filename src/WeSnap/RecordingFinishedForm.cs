using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using System.Windows.Forms;

namespace WeSnap
{
	internal sealed class RecordingFinishedForm : Form
	{
		private static readonly Color WeChatGreen = Color.FromArgb(7, 193, 96);

		private string _filePath;

		private readonly TimeSpan _duration;

		private readonly Label _statusLabel;

		private readonly Label _metaLabel;

		private bool _dragging;

		private Point _dragCursor;

		private Point _dragOrigin;

		public RecordingFinishedForm(string filePath, TimeSpan duration, bool copiedToClipboard)
		{
			_filePath = filePath;
			_duration = duration;

			base.FormBorderStyle = FormBorderStyle.None;
			base.StartPosition = FormStartPosition.Manual;
			base.ShowInTaskbar = true;
			base.TopMost = true;
			base.KeyPreview = true;
			base.BackColor = Color.White;
			base.Size = new Size(412, 148);
			base.Text = "WeSnap 录屏完成";

			Screen primary = Screen.FromPoint(Cursor.Position);
			Rectangle wa = primary.WorkingArea;
			base.Location = new Point(wa.Right - base.Width - 20, wa.Bottom - base.Height - 20);

			SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);

			// Close button '×'
			Label closeBtn = new Label();
			closeBtn.Text = "×";
			closeBtn.Font = new Font("Microsoft YaHei UI", 14f, FontStyle.Regular, GraphicsUnit.Pixel);
			closeBtn.ForeColor = Color.FromArgb(130, 140, 152);
			closeBtn.BackColor = Color.Transparent;
			closeBtn.TextAlign = ContentAlignment.MiddleCenter;
			closeBtn.Bounds = new Rectangle(base.Width - 34, 8, 26, 26);
			closeBtn.Cursor = Cursors.Hand;
			closeBtn.Click += delegate { Close(); };
			closeBtn.MouseEnter += delegate { closeBtn.ForeColor = Color.FromArgb(220, 38, 38); };
			closeBtn.MouseLeave += delegate { closeBtn.ForeColor = Color.FromArgb(130, 140, 152); };
			base.Controls.Add(closeBtn);

			Label titleLabel = new Label();
			titleLabel.Text = copiedToClipboard ? "录屏完成 · 已复制视频文件" : "录屏已完成保存";
			titleLabel.Font = new Font("Microsoft YaHei UI", 14f, FontStyle.Bold, GraphicsUnit.Pixel);
			titleLabel.ForeColor = Color.FromArgb(24, 30, 38);
			titleLabel.BackColor = Color.Transparent;
			titleLabel.Bounds = new Rectangle(46, 15, base.Width - 90, 24);
			BindDrag(titleLabel);
			base.Controls.Add(titleLabel);

			_metaLabel = new Label();
			_metaLabel.Font = new Font("Microsoft YaHei UI", 11.5f, FontStyle.Regular, GraphicsUnit.Pixel);
			_metaLabel.ForeColor = Color.FromArgb(95, 105, 118);
			_metaLabel.BackColor = Color.Transparent;
			_metaLabel.Bounds = new Rectangle(46, 41, base.Width - 62, 20);
			_metaLabel.AutoEllipsis = true;
			BindDrag(_metaLabel);
			base.Controls.Add(_metaLabel);

			_statusLabel = new Label();
			_statusLabel.Text = copiedToClipboard ? "可直接切换到微信 / 飞书 / 文件夹按 Ctrl+V 粘贴发送" : "点击下方按钮可播放、定位或另存为";
			_statusLabel.Font = new Font("Microsoft YaHei UI", 11f, FontStyle.Regular, GraphicsUnit.Pixel);
			_statusLabel.ForeColor = Color.FromArgb(7, 150, 76);
			_statusLabel.BackColor = Color.Transparent;
			_statusLabel.Bounds = new Rectangle(46, 63, base.Width - 62, 20);
			BindDrag(_statusLabel);
			base.Controls.Add(_statusLabel);

			int btnY = 96;
			int btnH = 34;
			AddActionButton("播放视频", 18, btnY, 88, btnH, true, PlayVideo);
			AddActionButton("打开目录", 114, btnY, 88, btnH, false, OpenFolder);
			AddActionButton("另存为...", 210, btnY, 88, btnH, false, SaveAsCopy);
			AddActionButton("复制文件", 306, btnY, 88, btnH, false, CopyFileAgain);

			RefreshMetaText();
			UpdateRoundedRegion();
		}

		protected override void OnHandleCreated(EventArgs e)
		{
			base.OnHandleCreated(e);
			NativeMethods.TryApplyRoundedCorners(base.Handle);
		}

		private void UpdateRoundedRegion()
		{
			using (GraphicsPath path = AppIconFactory.CreateRoundedRect(new RectangleF(0f, 0f, base.Width - 0.5f, base.Height - 0.5f), 10f))
			{
				Region old = base.Region;
				base.Region = new Region(path);
				if (old != null)
				{
					old.Dispose();
				}
			}
		}

		private void RefreshMetaText()
		{
			string sizeText = "";
			try
			{
				if (File.Exists(_filePath))
				{
					long bytes = new FileInfo(_filePath).Length;
					if (bytes >= 1048576L)
					{
						sizeText = string.Format("{0:0.0} MB", bytes / 1048576.0);
					}
					else
					{
						sizeText = string.Format("{0:0} KB", Math.Max(1.0, bytes / 1024.0));
					}
				}
			}
			catch
			{
			}
			string durStr = string.Format("{0:00}:{1:00}", (int)_duration.TotalMinutes, _duration.Seconds);
			_metaLabel.Text = Path.GetFileName(_filePath) + "  ·  " + durStr + (string.IsNullOrEmpty(sizeText) ? "" : ("  ·  " + sizeText));
		}

		private void AddActionButton(string text, int x, int y, int w, int h, bool primary, Action onClick)
		{
			Button btn = new Button();
			btn.Text = text;
			btn.Bounds = new Rectangle(x, y, w, h);
			btn.FlatStyle = FlatStyle.Flat;
			btn.Font = new Font("Microsoft YaHei UI", 12f, primary ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel);
			btn.Cursor = Cursors.Hand;
			btn.TabStop = false;
			if (primary)
			{
				btn.BackColor = WeChatGreen;
				btn.ForeColor = Color.White;
				btn.FlatAppearance.BorderSize = 0;
				btn.FlatAppearance.MouseOverBackColor = Color.FromArgb(6, 173, 86);
			}
			else
			{
				btn.BackColor = Color.FromArgb(244, 246, 249);
				btn.ForeColor = Color.FromArgb(40, 48, 58);
				btn.FlatAppearance.BorderColor = Color.FromArgb(222, 228, 236);
				btn.FlatAppearance.BorderSize = 1;
				btn.FlatAppearance.MouseOverBackColor = Color.FromArgb(234, 239, 245);
			}
			btn.Click += delegate { onClick(); };
			base.Controls.Add(btn);
		}

		private void PlayVideo()
		{
			try
			{
				if (File.Exists(_filePath))
				{
					Process.Start(new ProcessStartInfo(_filePath) { UseShellExecute = true });
				}
			}
			catch (Exception ex)
			{
				MessageBox.Show(this, "无法打开播放器：" + ex.Message, "WeSnap", MessageBoxButtons.OK, MessageBoxIcon.Warning);
			}
		}

		private void OpenFolder()
		{
			try
			{
				if (File.Exists(_filePath))
				{
					Process.Start("explorer.exe", "/select,\"" + _filePath + "\"");
				}
			}
			catch
			{
			}
		}

		private void SaveAsCopy()
		{
			using (SaveFileDialog dlg = new SaveFileDialog())
			{
				dlg.Title = "另存为录屏视频";
				dlg.InitialDirectory = Path.GetDirectoryName(_filePath);
				dlg.FileName = Path.GetFileName(_filePath);
				dlg.Filter = "MP4 视频 (*.mp4)|*.mp4";
				dlg.DefaultExt = "mp4";
				base.TopMost = false;
				try
				{
					if (dlg.ShowDialog(this) == DialogResult.OK)
					{
						if (!string.Equals(_filePath, dlg.FileName, StringComparison.OrdinalIgnoreCase))
						{
							File.Copy(_filePath, dlg.FileName, true);
							_filePath = dlg.FileName;
							RefreshMetaText();
						}
						ClipboardService.CopyFilePath(_filePath);
						_statusLabel.Text = "已另存为 " + Path.GetFileName(_filePath) + " 并复制到剪贴板";
					}
				}
				catch (Exception ex)
				{
					MessageBox.Show(this, "另存为失败：" + ex.Message, "WeSnap", MessageBoxButtons.OK, MessageBoxIcon.Error);
				}
				finally
				{
					base.TopMost = true;
				}
			}
		}

		private void CopyFileAgain()
		{
			if (ClipboardService.CopyFilePath(_filePath))
			{
				_statusLabel.Text = "已重新复制视频文件，可直接 Ctrl+V 粘贴！";
			}
			else
			{
				_statusLabel.Text = "复制失败，剪贴板正被占用，请重试。";
			}
		}

		private void BindDrag(Control c)
		{
			c.MouseDown += delegate(object s, MouseEventArgs e)
			{
				if (e.Button == MouseButtons.Left)
				{
					_dragging = true;
					_dragCursor = Cursor.Position;
					_dragOrigin = base.Location;
				}
			};
			c.MouseMove += delegate
			{
				if (_dragging)
				{
					Point p = Cursor.Position;
					base.Location = new Point(_dragOrigin.X + p.X - _dragCursor.X, _dragOrigin.Y + p.Y - _dragCursor.Y);
				}
			};
			c.MouseUp += delegate(object s, MouseEventArgs e)
			{
				if (e.Button == MouseButtons.Left)
				{
					_dragging = false;
				}
			};
		}

		protected override void OnMouseDown(MouseEventArgs e)
		{
			base.OnMouseDown(e);
			if (e.Button == MouseButtons.Left)
			{
				_dragging = true;
				_dragCursor = Cursor.Position;
				_dragOrigin = base.Location;
			}
		}

		protected override void OnMouseMove(MouseEventArgs e)
		{
			base.OnMouseMove(e);
			if (_dragging)
			{
				Point p = Cursor.Position;
				base.Location = new Point(_dragOrigin.X + p.X - _dragCursor.X, _dragOrigin.Y + p.Y - _dragCursor.Y);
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

		protected override void OnKeyDown(KeyEventArgs e)
		{
			base.OnKeyDown(e);
			if (e.KeyCode == Keys.Escape)
			{
				Close();
			}
		}

		protected override void OnPaint(PaintEventArgs e)
		{
			Graphics g = e.Graphics;
			g.SmoothingMode = SmoothingMode.HighQuality;
			g.PixelOffsetMode = PixelOffsetMode.HighQuality;

			RectangleF borderRect = new RectangleF(0.5f, 0.5f, base.Width - 1.5f, base.Height - 1.5f);
			using (GraphicsPath path = AppIconFactory.CreateRoundedRect(borderRect, 10f))
			using (Pen borderPen = new Pen(Color.FromArgb(212, 219, 228), 1f))
			{
				g.DrawPath(borderPen, path);
			}

			// Green check circle icon on top-left
			RectangleF circle = new RectangleF(16f, 16f, 22f, 22f);
			using (SolidBrush br = new SolidBrush(WeChatGreen))
			{
				g.FillEllipse(br, circle);
			}
			using (Pen ck = new Pen(Color.White, 2.2f))
			{
				ck.StartCap = LineCap.Round;
				ck.EndCap = LineCap.Round;
				ck.LineJoin = LineJoin.Round;
				g.DrawLines(ck, new PointF[]
				{
					new PointF(22f, 27.2f),
					new PointF(25.5f, 30.8f),
					new PointF(32.5f, 23.2f)
				});
			}
		}
	}
}
