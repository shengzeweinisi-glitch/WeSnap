using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;

namespace WeSnap
{
	internal sealed class CaptureToolbarControl : Control
	{
		private sealed class Slot
		{
			public ToolbarActionId Action;

			public Rectangle Bounds;

			public string Tip;

			public bool IsTool;

			public AnnotationTool Tool;
		}

		private readonly List<Slot> _slots = new List<Slot>();

		private readonly List<int> _seps = new List<int>();

		private readonly ToolTip _tip = new ToolTip();

		private ToolbarActionId? _hovered;

		private AnnotationTool _selectedTool;

		private bool _canUndo;

		private bool _canRedo;

		public AnnotationTool SelectedTool
		{
			get
			{
				return _selectedTool;
			}
			set
			{
				if (_selectedTool != value)
				{
					_selectedTool = value;
					Invalidate();
				}
			}
		}

		public bool CanUndo
		{
			get
			{
				return _canUndo;
			}
			set
			{
				if (_canUndo != value)
				{
					_canUndo = value;
					Invalidate();
				}
			}
		}

		public bool CanRedo
		{
			get
			{
				return _canRedo;
			}
			set
			{
				if (_canRedo != value)
				{
					_canRedo = value;
					Invalidate();
				}
			}
		}

		public event Action<ToolbarActionId> ActionClicked;

		public CaptureToolbarControl()
		{
			SetStyle(ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
			Cursor = Cursors.Hand;
			_tip.InitialDelay = 250;
			BuildLayout();
		}

		private void Add(ref int x, ToolbarActionId id, string tip, bool isTool, AnnotationTool tool, int w)
		{
			_slots.Add(new Slot
			{
				Action = id,
				Bounds = new Rectangle(x, 5, w, 32),
				Tip = tip,
				IsTool = isTool,
				Tool = tool
			});
			x += w + 2;
		}

		private void AddSep(ref int x)
		{
			_seps.Add(x + 4);
			x += 11;
		}

		private void BuildLayout()
		{
			_slots.Clear();
			_seps.Clear();
			int x = 8;
			Add(ref x, ToolbarActionId.Rectangle, "矩形 (1)", true, AnnotationTool.Rectangle, 32);
			Add(ref x, ToolbarActionId.Ellipse, "椭圆 (2)", true, AnnotationTool.Ellipse, 32);
			Add(ref x, ToolbarActionId.Arrow, "箭头 (3)", true, AnnotationTool.Arrow, 32);
			Add(ref x, ToolbarActionId.Brush, "画笔 (4)", true, AnnotationTool.Brush, 32);
			Add(ref x, ToolbarActionId.Mosaic, "马赛克 (5)", true, AnnotationTool.Mosaic, 32);
			Add(ref x, ToolbarActionId.Text, "文字 (6)", true, AnnotationTool.Text, 32);
			AddSep(ref x);
			Add(ref x, ToolbarActionId.Undo, "撤销 (Ctrl+Z)", false, AnnotationTool.None, 32);
			Add(ref x, ToolbarActionId.Redo, "重做 (Ctrl+Y)", false, AnnotationTool.None, 32);
			AddSep(ref x);
			Add(ref x, ToolbarActionId.Pin, "贴图置顶 (Ctrl+P)", false, AnnotationTool.None, 32);
			Add(ref x, ToolbarActionId.Translate, "截图翻译 (Ctrl+T)", false, AnnotationTool.None, 32);
			Add(ref x, ToolbarActionId.Record, "录制该区域/窗口 (Ctrl+R)", false, AnnotationTool.None, 32);
			Add(ref x, ToolbarActionId.Save, "保存图片 (Ctrl+S)", false, AnnotationTool.None, 32);
			AddSep(ref x);
			Add(ref x, ToolbarActionId.Cancel, "取消 (Esc)", false, AnnotationTool.None, 32);
			x += 2;
			Add(ref x, ToolbarActionId.Confirm, "复制并完成 (Enter / 双击)", false, AnnotationTool.None, 66);
			base.Size = new Size(x + 6, 42);
			UpdateRoundedRegion();
		}

		private void UpdateRoundedRegion()
		{
			using (GraphicsPath path = AppIconFactory.CreateRoundedRect(new RectangleF(0f, 0f, base.Width - 0.5f, base.Height - 0.5f), 8f))
			{
				base.Region = new Region(path);
			}
		}

		protected override void OnSizeChanged(EventArgs e)
		{
			base.OnSizeChanged(e);
			UpdateRoundedRegion();
		}

		private bool IsEnabled(ToolbarActionId a)
		{
			switch (a)
			{
			case ToolbarActionId.Undo:
				return _canUndo;
			case ToolbarActionId.Redo:
				return _canRedo;
			default:
				return true;
			}
		}

		protected override void OnPaint(PaintEventArgs e)
		{
			Graphics g = e.Graphics;
			g.SmoothingMode = SmoothingMode.HighQuality;
			g.PixelOffsetMode = PixelOffsetMode.HighQuality;
			g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

			RectangleF bgRect = new RectangleF(0.5f, 0.5f, base.Width - 1.5f, base.Height - 1.5f);
			using (GraphicsPath outer = AppIconFactory.CreateRoundedRect(bgRect, 8f))
			using (SolidBrush bgBrush = new SolidBrush(Color.FromArgb(255, 255, 255)))
			using (Pen borderPen = new Pen(Color.FromArgb(214, 220, 228), 1f))
			{
				g.FillPath(bgBrush, outer);
				g.DrawPath(borderPen, outer);
			}

			using (Pen sepPen = new Pen(Color.FromArgb(230, 234, 240), 1f))
			{
				foreach (int sep in _seps)
				{
					g.DrawLine(sepPen, sep, 11, sep, base.Height - 11);
				}
			}

			foreach (Slot slot in _slots)
			{
				bool enabled = IsEnabled(slot.Action);
				bool selected = slot.IsTool && _selectedTool == slot.Tool;
				bool hovered = enabled && _hovered.HasValue && _hovered.Value == slot.Action;

				if (slot.Action == ToolbarActionId.Confirm)
				{
					Rectangle pill = new Rectangle(slot.Bounds.X, slot.Bounds.Y + 1, slot.Bounds.Width, slot.Bounds.Height - 2);
					Color fill = hovered ? Color.FromArgb(6, 173, 86) : Color.FromArgb(7, 193, 96);
					using (GraphicsPath path = AppIconFactory.CreateRoundedRect(pill, 6f))
					using (SolidBrush okBrush = new SolidBrush(fill))
					{
						g.FillPath(okBrush, path);
					}
					ToolbarIconRenderer.DrawIcon(g, ToolbarActionId.Confirm, new Rectangle(pill.X + 5, pill.Y + 1, 20, pill.Height - 2), Color.White);
					g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
					using (Font font = new Font("Microsoft YaHei UI", 12f, FontStyle.Bold, GraphicsUnit.Pixel))
					using (StringFormat sf = new StringFormat())
					{
						sf.Alignment = StringAlignment.Center;
						sf.LineAlignment = StringAlignment.Center;
						g.DrawString("完成", font, Brushes.White, new RectangleF(pill.X + 24, pill.Y + 0.5f, pill.Width - 28, pill.Height), sf);
					}
					continue;
				}

				if (selected)
				{
					using (GraphicsPath path = AppIconFactory.CreateRoundedRect(slot.Bounds, 6f))
					using (SolidBrush selBrush = new SolidBrush(Color.FromArgb(230, 248, 238)))
					{
						g.FillPath(selBrush, path);
					}
				}
				else if (hovered)
				{
					Color hoverBg = Color.FromArgb(240, 243, 247);
					if (slot.Action == ToolbarActionId.Cancel)
					{
						hoverBg = Color.FromArgb(255, 238, 238);
					}
					else if (slot.Action == ToolbarActionId.Translate)
					{
						hoverBg = Color.FromArgb(234, 243, 255);
					}
					else if (slot.Action == ToolbarActionId.Record)
					{
						hoverBg = Color.FromArgb(255, 236, 236);
					}
					using (GraphicsPath path = AppIconFactory.CreateRoundedRect(slot.Bounds, 6f))
					using (SolidBrush hovBrush = new SolidBrush(hoverBg))
					{
						g.FillPath(hovBrush, path);
					}
				}

				Color iconColor;
				if (!enabled)
				{
					iconColor = Color.FromArgb(196, 202, 210);
				}
				else if (selected)
				{
					iconColor = Color.FromArgb(7, 193, 96);
				}
				else if (slot.Action == ToolbarActionId.Cancel && hovered)
				{
					iconColor = Color.FromArgb(229, 57, 53);
				}
				else if (slot.Action == ToolbarActionId.Translate)
				{
					iconColor = hovered ? Color.FromArgb(22, 119, 255) : Color.FromArgb(46, 110, 215);
				}
				else if (slot.Action == ToolbarActionId.Record)
				{
					iconColor = hovered ? Color.FromArgb(220, 38, 38) : Color.FromArgb(235, 64, 64);
				}
				else
				{
					iconColor = hovered ? Color.FromArgb(28, 34, 42) : Color.FromArgb(62, 70, 82);
				}

				ToolbarIconRenderer.DrawIcon(g, slot.Action, slot.Bounds, iconColor);
			}
		}

		private Slot HitTest(Point pt)
		{
			foreach (Slot slot in _slots)
			{
				if (slot.Bounds.Contains(pt))
				{
					return slot;
				}
			}
			return null;
		}

		protected override void OnMouseMove(MouseEventArgs e)
		{
			base.OnMouseMove(e);
			Slot slot = HitTest(e.Location);
			ToolbarActionId? next = ((slot != null) ? new ToolbarActionId?(slot.Action) : ((ToolbarActionId?)null));
			if (next != _hovered)
			{
				_hovered = next;
				_tip.SetToolTip(this, (slot != null) ? slot.Tip : string.Empty);
				Invalidate();
			}
		}

		protected override void OnMouseLeave(EventArgs e)
		{
			base.OnMouseLeave(e);
			if (_hovered.HasValue)
			{
				_hovered = null;
				Invalidate();
			}
		}

		protected override void OnMouseDown(MouseEventArgs e)
		{
			base.OnMouseDown(e);
			if (e.Button != MouseButtons.Left)
			{
				return;
			}
			Slot slot = HitTest(e.Location);
			if (slot != null && IsEnabled(slot.Action))
			{
				Action<ToolbarActionId> actionClicked = this.ActionClicked;
				if (actionClicked != null)
				{
					actionClicked(slot.Action);
				}
			}
		}

		protected override void Dispose(bool disposing)
		{
			if (disposing)
			{
				_tip.Dispose();
			}
			base.Dispose(disposing);
		}
	}
}
