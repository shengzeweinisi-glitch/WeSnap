using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Windows.Forms;

namespace WeSnap
{
	internal sealed class PinWindowForm : Form
	{
		private const int BorderPx = 2;

		private readonly Bitmap _img;

		private readonly ContextMenuStrip _menu;

		private readonly Timer _hudTimer;

		private float _zoom = 1f;

		private bool _dragging;

		private Point _dragCursor;

		private Point _dragWin;

		private bool _hovered;

		private string _hud;

		public event Action CloseAllRequested;

		public PinWindowForm(Bitmap img, Rectangle rect)
		{
			_img = img;
			base.FormBorderStyle = FormBorderStyle.None;
			base.StartPosition = FormStartPosition.Manual;
			base.ShowInTaskbar = false;
			base.TopMost = true;
			base.KeyPreview = true;
			Cursor = Cursors.SizeAll;
			SetStyle(ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
			base.Location = new Point(rect.Left - 2, rect.Top - 2);
			base.Size = new Size(Math.Max(24, _img.Width + 4), Math.Max(24, _img.Height + 4));
			_hudTimer = new Timer();
			_hudTimer.Interval = 950;
			Timer hudTimer = _hudTimer;
			EventHandler value = delegate
			{
				_hudTimer.Stop();
				_hud = null;
				Invalidate();
			};
			hudTimer.Tick += value;
			ToolStripMenuItem topItem = new ToolStripMenuItem("始终置顶");
			topItem.Checked = true;
			topItem.CheckOnClick = true;
			topItem.CheckedChanged += delegate
			{
				base.TopMost = topItem.Checked;
			};
			_menu = new ContextMenuStrip();
			_menu.Items.Add("复制图片 (Ctrl+C)", null, delegate
			{
				if (ClipboardService.CopyImage(_img))
				{
					ShowHud("已复制");
				}
			});
			_menu.Items.Add("另存为... (Ctrl+S)", null, delegate
			{
				SaveFile();
			});
			_menu.Items.Add(new ToolStripSeparator());
			_menu.Items.Add("还原 100% 大小 (0)", null, delegate
			{
				_zoom = 1f;
				base.Opacity = 1.0;
				ApplyZoom();
				ShowHud("100%");
			});
			_menu.Items.Add(topItem);
			_menu.Items.Add(new ToolStripSeparator());
			_menu.Items.Add("关闭此贴图 (Esc / 双击)", null, delegate
			{
				Close();
			});
			_menu.Items.Add("关闭所有贴图", null, delegate
			{
				Action closeAllRequested = this.CloseAllRequested;
				if (closeAllRequested != null)
				{
					closeAllRequested();
				}
			});
			ContextMenuStrip = _menu;
		}

		private void ShowHud(string s)
		{
			_hud = s;
			_hudTimer.Stop();
			_hudTimer.Start();
			Invalidate();
		}

		private void SaveFile()
		{
			using (SaveFileDialog saveFileDialog = new SaveFileDialog())
			{
				saveFileDialog.Title = "保存贴图";
				saveFileDialog.InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyPictures);
				saveFileDialog.FileName = "WeSnap_Pin_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".png";
				saveFileDialog.Filter = "PNG 图片 (*.png)|*.png|JPEG 图片 (*.jpg)|*.jpg|BMP 位图 (*.bmp)|*.bmp";
				bool topMost = base.TopMost;
				base.TopMost = false;
				try
				{
					if (saveFileDialog.ShowDialog(this) == DialogResult.OK)
					{
						ImageFormat imageFormat;
						switch (Path.GetExtension(saveFileDialog.FileName).ToLowerInvariant())
						{
						default:
							imageFormat = ImageFormat.Png;
							break;
						case ".bmp":
							imageFormat = ImageFormat.Bmp;
							break;
						case ".jpg":
						case ".jpeg":
							imageFormat = ImageFormat.Jpeg;
							break;
						}
						ImageFormat format = imageFormat;
						_img.Save(saveFileDialog.FileName, format);
						ShowHud("已保存");
					}
				}
				finally
				{
					base.TopMost = topMost;
				}
			}
		}

		private void ApplyZoom()
		{
			int num = base.Left + base.Width / 2;
			int num2 = base.Top + base.Height / 2;
			int num3 = Math.Max(28, (int)Math.Round((float)_img.Width * _zoom) + 4);
			int num4 = Math.Max(28, (int)Math.Round((float)_img.Height * _zoom) + 4);
			base.Bounds = new Rectangle(num - num3 / 2, num2 - num4 / 2, num3, num4);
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
				Point position = Cursor.Position;
				base.Location = new Point(_dragWin.X + position.X - _dragCursor.X, _dragWin.Y + position.Y - _dragCursor.Y);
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

		protected override void OnMouseDoubleClick(MouseEventArgs e)
		{
			base.OnMouseDoubleClick(e);
			if (e.Button == MouseButtons.Left)
			{
				Close();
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
				_zoom = MathUtil.Clamp(_zoom * ((e.Delta > 0) ? 1.1f : 0.9090909f), 0.2f, 4f);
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
			else if (e.Control && e.KeyCode == Keys.C)
			{
				if (ClipboardService.CopyImage(_img))
				{
					ShowHud("已复制");
				}
			}
			else if (e.Control && e.KeyCode == Keys.S)
			{
				SaveFile();
			}
			else if (e.KeyCode == Keys.D0 || e.KeyCode == Keys.NumPad0)
			{
				_zoom = 1f;
				base.Opacity = 1.0;
				ApplyZoom();
				ShowHud("100%");
			}
		}

		protected override void OnPaint(PaintEventArgs e)
		{
			Graphics graphics = e.Graphics;
			graphics.InterpolationMode = ((Math.Abs(_zoom - 1f) < 0.01f) ? InterpolationMode.NearestNeighbor : InterpolationMode.HighQualityBicubic);
			graphics.DrawImage(_img, new Rectangle(2, 2, base.Width - 4, base.Height - 4));
			using (Pen pen = new Pen(_hovered ? Color.FromArgb(7, 193, 96) : Color.FromArgb(110, 118, 128), 2f))
			{
				graphics.DrawRectangle(pen, 1f, 1f, base.Width - 2, base.Height - 2);
			}
			if (string.IsNullOrEmpty(_hud))
			{
				return;
			}
			graphics.SmoothingMode = SmoothingMode.AntiAlias;
			using (Font font = new Font("Microsoft YaHei UI", 12f, FontStyle.Bold, GraphicsUnit.Pixel))
			{
				SizeF sizeF = graphics.MeasureString(_hud, font);
				RectangleF rectangleF = new RectangleF(((float)base.Width - sizeF.Width - 18f) / 2f, Math.Max(8f, (float)(base.Height - 26) / 2f), sizeF.Width + 18f, 26f);
				using (GraphicsPath path = AppIconFactory.CreateRoundedRect(rectangleF, 5f))
				{
					using (SolidBrush brush = new SolidBrush(Color.FromArgb(200, 20, 22, 26)))
					{
						graphics.FillPath(brush, path);
					}
				}
				using (StringFormat stringFormat = new StringFormat())
				{
					stringFormat.Alignment = StringAlignment.Center;
					stringFormat.LineAlignment = StringAlignment.Center;
					graphics.DrawString(_hud, font, Brushes.White, rectangleF, stringFormat);
				}
			}
		}

		protected override void Dispose(bool disposing)
		{
			if (disposing)
			{
				_hudTimer.Dispose();
				_menu.Dispose();
				_img.Dispose();
			}
			base.Dispose(disposing);
		}
	}
}
