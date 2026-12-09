using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace WeSnap
{
	internal sealed class AnnotationSubBarControl : Control
	{
		private readonly List<Rectangle> _sizeRects = new List<Rectangle>();

		private readonly int[] _dots = new int[3] { 6, 10, 14 };

		private readonly List<Rectangle> _colorRects = new List<Rectangle>();

		private int _sizePreset = 1;

		private Color _selectedColor = AppIconFactory.Palette[0];

		private bool _showColors = true;

		public int SelectedSizePreset
		{
			get
			{
				return _sizePreset;
			}
			set
			{
				_sizePreset = MathUtil.Clamp(value, 0, 2);
				Invalidate();
			}
		}

		public Color SelectedColor
		{
			get
			{
				return _selectedColor;
			}
			set
			{
				_selectedColor = value;
				Invalidate();
			}
		}

		public bool ShowColors
		{
			get
			{
				return _showColors;
			}
			set
			{
				if (_showColors != value)
				{
					_showColors = value;
					BuildLayout();
					Invalidate();
				}
			}
		}

		public event Action<int> SizePresetChanged;

		public event Action<Color> ColorChanged;

		public AnnotationSubBarControl()
		{
			SetStyle(ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
			Cursor = Cursors.Hand;
			BuildLayout();
		}

		private void BuildLayout()
		{
			_sizeRects.Clear();
			_colorRects.Clear();
			int x = 8;
			for (int i = 0; i < 3; i++)
			{
				_sizeRects.Add(new Rectangle(x, 5, 26, 26));
				x += 28;
			}
			if (_showColors)
			{
				x += 12;
				for (int j = 0; j < AppIconFactory.Palette.Length; j++)
				{
					_colorRects.Add(new Rectangle(x, 7, 22, 22));
					x += 26;
				}
			}
			base.Size = new Size(x + 8, 36);
			UpdateRoundedRegion();
		}

		private void UpdateRoundedRegion()
		{
			using (GraphicsPath path = AppIconFactory.CreateRoundedRect(new RectangleF(0f, 0f, base.Width, base.Height), 8f))
			{
				base.Region = new Region(path);
			}
		}

		protected override void OnSizeChanged(EventArgs e)
		{
			base.OnSizeChanged(e);
			UpdateRoundedRegion();
		}

		protected override void OnPaint(PaintEventArgs e)
		{
			Graphics g = e.Graphics;
			g.SmoothingMode = SmoothingMode.HighQuality;
			g.PixelOffsetMode = PixelOffsetMode.HighQuality;

			using (GraphicsPath outer = AppIconFactory.CreateRoundedRect(new RectangleF(0.5f, 0.5f, base.Width - 1.5f, base.Height - 1.5f), 8f))
			using (SolidBrush bg = new SolidBrush(Color.White))
			using (Pen border = new Pen(Color.FromArgb(214, 220, 228), 1f))
			{
				g.FillPath(bg, outer);
				g.DrawPath(border, outer);
			}

			for (int i = 0; i < 3; i++)
			{
				Rectangle r = _sizeRects[i];
				bool active = i == _sizePreset;
				if (active)
				{
					using (GraphicsPath p = AppIconFactory.CreateRoundedRect(r, 6f))
					using (SolidBrush br = new SolidBrush(Color.FromArgb(230, 248, 238)))
					{
						g.FillPath(br, p);
					}
				}
				int d = _dots[i];
				using (SolidBrush dotBr = new SolidBrush(active ? Color.FromArgb(7, 193, 96) : Color.FromArgb(95, 105, 118)))
				{
					g.FillEllipse(dotBr, r.X + (r.Width - d) * 0.5f, r.Y + (r.Height - d) * 0.5f, d, d);
				}
			}

			if (!_showColors)
			{
				return;
			}

			int sepX = _sizeRects[2].Right + 6;
			using (Pen sepPen = new Pen(Color.FromArgb(230, 234, 240), 1f))
			{
				g.DrawLine(sepPen, sepX, 9, sepX, base.Height - 9);
			}

			for (int j = 0; j < _colorRects.Count; j++)
			{
				Rectangle r = _colorRects[j];
				Color c = AppIconFactory.Palette[j];
				bool active = c.ToArgb() == _selectedColor.ToArgb();
				if (active)
				{
					using (Pen ring = new Pen(Color.FromArgb(7, 193, 96), 1.8f))
					{
						g.DrawEllipse(ring, r.X + 1f, r.Y + 1f, r.Width - 2f, r.Height - 2f);
					}
				}
				RectangleF swatch = new RectangleF(r.X + 3.5f, r.Y + 3.5f, r.Width - 7f, r.Height - 7f);
				using (SolidBrush sb = new SolidBrush(c))
				{
					g.FillEllipse(sb, swatch);
				}
				if (c.R > 240 && c.G > 240 && c.B > 240)
				{
					using (Pen wp = new Pen(Color.FromArgb(195, 200, 206), 1f))
					{
						g.DrawEllipse(wp, swatch);
					}
				}
			}
		}

		protected override void OnMouseDown(MouseEventArgs e)
		{
			base.OnMouseDown(e);
			if (e.Button != MouseButtons.Left)
			{
				return;
			}
			for (int i = 0; i < _sizeRects.Count; i++)
			{
				if (_sizeRects[i].Contains(e.Location))
				{
					SelectedSizePreset = i;
					Action<int> h = this.SizePresetChanged;
					if (h != null) h(i);
					return;
				}
			}
			if (!_showColors)
			{
				return;
			}
			for (int j = 0; j < _colorRects.Count; j++)
			{
				if (_colorRects[j].Contains(e.Location))
				{
					SelectedColor = AppIconFactory.Palette[j];
					Action<Color> h2 = this.ColorChanged;
					if (h2 != null) h2(SelectedColor);
					break;
				}
			}
		}
	}
}
