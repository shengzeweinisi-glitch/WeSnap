using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;

namespace WeSnap
{
	internal sealed class RecordingControlBarForm : Form
	{
		private enum BarButtonId
		{
			None,
			PauseResume,
			FollowWindow,
			ToggleCursor,
			Stop,
			Cancel
		}

		private sealed class BarSlot
		{
			public BarButtonId Id;

			public Rectangle Bounds;

			public string Tip;
		}

		private static readonly Color BgColor = Color.FromArgb(30, 34, 42);

		private static readonly Color BorderColor = Color.FromArgb(64, 72, 86);

		private static readonly Color RedAccent = Color.FromArgb(239, 68, 68);

		private static readonly Color RedAccentHover = Color.FromArgb(220, 38, 38);

		private static readonly Color GreenAccent = Color.FromArgb(7, 193, 96);

		private static readonly Color BlueAccent = Color.FromArgb(59, 130, 246);

		private static readonly Color AmberAccent = Color.FromArgb(245, 158, 11);

		private readonly ScreenRecorderSession _session;

		private readonly RecordingBorderForm _borderForm;

		private readonly Timer _uiTimer = new Timer();

		private readonly ToolTip _tip = new ToolTip();

		private readonly List<BarSlot> _slots = new List<BarSlot>();

		private readonly List<int> _seps = new List<int>();

		private BarButtonId _hovered = BarButtonId.None;

		private bool _dragging;

		private Point _dragCursorStart;

		private Point _dragFormStart;

		private int _tickCount;

		private bool _closingFlow;

		public event Action<string, TimeSpan> RecordingCompleted;

		public event Action RecordingCancelled;

		public event Action<string> RecordingFailed;

		public RecordingControlBarForm(ScreenRecorderSession session)
		{
			_session = session;
			base.FormBorderStyle = FormBorderStyle.None;
			base.StartPosition = FormStartPosition.Manual;
			base.ShowInTaskbar = false;
			base.TopMost = true;
			SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);

			_tip.InitialDelay = 220;
			BuildLayout();
			PositionNearRect(session.CurrentBounds);

			_borderForm = new RecordingBorderForm(session.CurrentBounds);
			_session.BoundsChanged += OnSessionBoundsChanged;
			_session.ErrorOccurred += OnSessionError;

			_uiTimer.Interval = 300;
			_uiTimer.Tick += OnUiTick;
		}

		protected override void OnHandleCreated(EventArgs e)
		{
			base.OnHandleCreated(e);
			NativeMethods.TryExcludeFromCapture(base.Handle);
		}

		public void StartRecordingSession()
		{
			_borderForm.Show();
			Show();
			_session.Start();
			_uiTimer.Start();
		}

		private void BuildLayout()
		{
			_slots.Clear();
			_seps.Clear();

			// Left status block: red dot + timer + resolution (~146px)
			int x = 152;
			AddSep(ref x);

			AddSlot(ref x, BarButtonId.PauseResume, 32, "暂停 / 继续录屏");
			if (_session.HasTargetWindow)
			{
				AddSlot(ref x, BarButtonId.FollowWindow, 32, "跟随目标窗口移动（点击切换固定区域）");
			}
			AddSlot(ref x, BarButtonId.ToggleCursor, 32, "录制鼠标光标（开启/关闭）");
			AddSep(ref x);
			AddSlot(ref x, BarButtonId.Stop, 74, "停止并保存 MP4 视频");
			x += 2;
			AddSlot(ref x, BarButtonId.Cancel, 30, "取消并放弃本次录屏");

			base.Size = new Size(x + 8, 44);
			UpdateRoundedRegion();
		}

		private void AddSlot(ref int x, BarButtonId id, int width, string tip)
		{
			_slots.Add(new BarSlot
			{
				Id = id,
				Bounds = new Rectangle(x, 6, width, 32),
				Tip = tip
			});
			x += width + 4;
		}

		private void AddSep(ref int x)
		{
			_seps.Add(x + 3);
			x += 10;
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

		private void PositionNearRect(Rectangle targetRect)
		{
			Screen screen = Screen.FromPoint(new Point(targetRect.Left + targetRect.Width / 2, targetRect.Top + targetRect.Height / 2));
			Rectangle wa = screen.WorkingArea;
			int x = MathUtil.Clamp(targetRect.Left + (targetRect.Width - base.Width) / 2, wa.Left + 8, Math.Max(wa.Left + 8, wa.Right - base.Width - 8));
			int y = targetRect.Bottom + 10;
			if (y + base.Height > wa.Bottom - 8)
			{
				int above = targetRect.Top - base.Height - 10;
				if (above >= wa.Top + 8)
				{
					y = above;
				}
				else
				{
					y = wa.Bottom - base.Height - 16;
					x = wa.Right - base.Width - 16;
				}
			}
			base.Location = new Point(x, y);
		}

		private void OnSessionBoundsChanged(Rectangle newRect)
		{
			if (base.IsDisposed || !base.IsHandleCreated)
			{
				return;
			}
			try
			{
				BeginInvoke((MethodInvoker)delegate
				{
					if (!_borderForm.IsDisposed)
					{
						_borderForm.ApplyTargetBounds(newRect);
					}
				});
			}
			catch
			{
			}
		}

		private void OnSessionError(Exception ex)
		{
			if (base.IsDisposed || !base.IsHandleCreated)
			{
				return;
			}
			try
			{
				BeginInvoke((MethodInvoker)delegate
				{
					if (_closingFlow)
					{
						return;
					}
					_closingFlow = true;
					CleanupUi();
					_session.Stop(true);
					Action<string> failed = RecordingFailed;
					if (failed != null)
					{
						failed(ex != null ? ex.Message : "未知录屏错误");
					}
					Close();
				});
			}
			catch
			{
			}
		}

		private void OnUiTick(object sender, EventArgs e)
		{
			_tickCount++;
			bool pulse = (_tickCount % 2) == 0;
			if (!_borderForm.IsDisposed)
			{
				_borderForm.SetState(_session.IsPaused, pulse);
			}
			Invalidate();
		}

		public void StopAndFinish()
		{
			if (_closingFlow)
			{
				return;
			}
			_closingFlow = true;
			CleanupUi();
			TimeSpan duration = _session.Elapsed;
			bool ok = _session.Stop(false);
			string outPath = _session.OutputPath;
			Exception err = _session.FatalError;
			Close();

			if (ok)
			{
				Action<string, TimeSpan> completed = RecordingCompleted;
				if (completed != null)
				{
					completed(outPath, duration);
				}
			}
			else
			{
				Action<string> failed = RecordingFailed;
				if (failed != null)
				{
					failed(err != null ? err.Message : "未能生成有效的视频文件。");
				}
			}
		}

		public void CancelRecording()
		{
			if (_closingFlow)
			{
				return;
			}
			_closingFlow = true;
			CleanupUi();
			_session.Stop(true);
			Close();
			Action cancelled = RecordingCancelled;
			if (cancelled != null)
			{
				cancelled();
			}
		}

		private void CleanupUi()
		{
			_uiTimer.Stop();
			_session.BoundsChanged -= OnSessionBoundsChanged;
			_session.ErrorOccurred -= OnSessionError;
			if (_borderForm != null && !_borderForm.IsDisposed)
			{
				_borderForm.Hide();
				_borderForm.Close();
			}
			Hide();
		}

		private BarSlot HitTest(Point pt)
		{
			foreach (BarSlot s in _slots)
			{
				if (s.Bounds.Contains(pt))
				{
					return s;
				}
			}
			return null;
		}

		protected override void OnMouseDown(MouseEventArgs e)
		{
			base.OnMouseDown(e);
			if (e.Button != MouseButtons.Left)
			{
				return;
			}
			BarSlot slot = HitTest(e.Location);
			if (slot != null)
			{
				HandleButtonClick(slot.Id);
				return;
			}
			_dragging = true;
			_dragCursorStart = Cursor.Position;
			_dragFormStart = base.Location;
		}

		protected override void OnMouseMove(MouseEventArgs e)
		{
			base.OnMouseMove(e);
			if (_dragging)
			{
				Point cur = Cursor.Position;
				base.Location = new Point(_dragFormStart.X + cur.X - _dragCursorStart.X, _dragFormStart.Y + cur.Y - _dragCursorStart.Y);
				return;
			}
			BarSlot slot = HitTest(e.Location);
			BarButtonId next = (slot != null) ? slot.Id : BarButtonId.None;
			Cursor = (slot != null) ? Cursors.Hand : Cursors.SizeAll;
			if (next != _hovered)
			{
				_hovered = next;
				string tipText = string.Empty;
				if (slot != null)
				{
					if (slot.Id == BarButtonId.PauseResume)
					{
						tipText = _session.IsPaused ? "继续录屏" : "暂停录屏";
					}
					else if (slot.Id == BarButtonId.FollowWindow)
					{
						tipText = _session.FollowWindow ? "当前：跟随窗口移动（点击改为固定区域）" : "当前：固定屏幕区域（点击开启窗口跟随）";
					}
					else if (slot.Id == BarButtonId.ToggleCursor)
					{
						tipText = _session.CaptureCursor ? "当前：录制鼠标光标（点击隐藏）" : "当前：隐藏鼠标光标（点击录制）";
					}
					else
					{
						tipText = slot.Tip;
					}
				}
				_tip.SetToolTip(this, tipText);
				Invalidate();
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

		protected override void OnMouseLeave(EventArgs e)
		{
			base.OnMouseLeave(e);
			if (_hovered != BarButtonId.None)
			{
				_hovered = BarButtonId.None;
				Invalidate();
			}
		}

		private void HandleButtonClick(BarButtonId id)
		{
			switch (id)
			{
			case BarButtonId.PauseResume:
				_session.SetPaused(!_session.IsPaused);
				Invalidate();
				break;
			case BarButtonId.FollowWindow:
				_session.FollowWindow = !_session.FollowWindow;
				Invalidate();
				break;
			case BarButtonId.ToggleCursor:
				_session.CaptureCursor = !_session.CaptureCursor;
				Invalidate();
				break;
			case BarButtonId.Stop:
				StopAndFinish();
				break;
			case BarButtonId.Cancel:
				CancelRecording();
				break;
			}
		}

		protected override void OnPaint(PaintEventArgs e)
		{
			Graphics g = e.Graphics;
			g.SmoothingMode = SmoothingMode.HighQuality;
			g.PixelOffsetMode = PixelOffsetMode.HighQuality;
			g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

			RectangleF bg = new RectangleF(0.5f, 0.5f, base.Width - 1.5f, base.Height - 1.5f);
			using (GraphicsPath bp = AppIconFactory.CreateRoundedRect(bg, 10f))
			using (SolidBrush fill = new SolidBrush(BgColor))
			using (Pen border = new Pen(BorderColor, 1f))
			{
				g.FillPath(fill, bp);
				g.DrawPath(border, bp);
			}

			// Drag grip dots on far left
			using (SolidBrush gripBrush = new SolidBrush(Color.FromArgb(110, 122, 140)))
			{
				for (int row = 0; row < 3; row++)
				{
					g.FillEllipse(gripBrush, 10f, 15f + row * 5.5f, 2.6f, 2.6f);
					g.FillEllipse(gripBrush, 15f, 15f + row * 5.5f, 2.6f, 2.6f);
				}
			}

			// Pulsing status dot
			bool paused = _session.IsPaused;
			bool bright = (_tickCount % 2) == 0;
			Color dotColor = paused ? AmberAccent : (bright ? RedAccent : Color.FromArgb(140, 239, 68, 68));
			using (SolidBrush dotBrush = new SolidBrush(dotColor))
			{
				g.FillEllipse(dotBrush, 26f, 17f, 10f, 10f);
			}

			// Timer & size subtext
			TimeSpan ts = _session.Elapsed;
			string timeStr = (ts.TotalHours >= 1.0)
				? string.Format("{0:00}:{1:00}:{2:00}", (int)ts.TotalHours, ts.Minutes, ts.Seconds)
				: string.Format("{0:00}:{1:00}", (int)ts.TotalMinutes, ts.Seconds);

			using (Font timeFont = new Font("Consolas", 14.5f, FontStyle.Bold, GraphicsUnit.Pixel))
			using (Font subFont = new Font("Microsoft YaHei UI", 10f, FontStyle.Regular, GraphicsUnit.Pixel))
			{
				g.DrawString(timeStr, timeFont, Brushes.White, 42f, 7f);
				string subText;
				Color subColor;
				if (paused)
				{
					subText = "已暂停";
					subColor = AmberAccent;
				}
				else if (_session.TargetWindowMinimized)
				{
					subText = "窗口已最小化";
					subColor = AmberAccent;
				}
				else
				{
					subText = _session.VideoWidth + "×" + _session.VideoHeight + " · MP4";
					subColor = Color.FromArgb(160, 172, 188);
				}
				using (SolidBrush subBrush = new SolidBrush(subColor))
				{
					g.DrawString(subText, subFont, subBrush, 42f, 25f);
				}
			}

			// Separators
			using (Pen sepPen = new Pen(Color.FromArgb(60, 68, 82), 1f))
			{
				foreach (int sepX in _seps)
				{
					g.DrawLine(sepPen, sepX, 11, sepX, base.Height - 11);
				}
			}

			// Buttons
			foreach (BarSlot slot in _slots)
			{
				bool hovered = (_hovered == slot.Id);
				DrawSlot(g, slot, hovered);
			}
		}

		private void DrawSlot(Graphics g, BarSlot slot, bool hovered)
		{
			Rectangle r = slot.Bounds;
			float cx = r.X + r.Width * 0.5f;
			float cy = r.Y + r.Height * 0.5f;

			if (slot.Id == BarButtonId.Stop)
			{
				Rectangle pill = new Rectangle(r.X, r.Y + 1, r.Width, r.Height - 2);
				using (GraphicsPath pp = AppIconFactory.CreateRoundedRect(pill, 6f))
				using (SolidBrush sb = new SolidBrush(hovered ? RedAccentHover : RedAccent))
				{
					g.FillPath(sb, pp);
				}
				// Stop square icon + "停止"
				using (GraphicsPath sq = AppIconFactory.CreateRoundedRect(new RectangleF(pill.X + 11f, cy - 4.5f, 9f, 9f), 1.8f))
				{
					g.FillPath(Brushes.White, sq);
				}
				using (Font f = new Font("Microsoft YaHei UI", 12f, FontStyle.Bold, GraphicsUnit.Pixel))
				using (StringFormat sf = new StringFormat())
				{
					sf.Alignment = StringAlignment.Center;
					sf.LineAlignment = StringAlignment.Center;
					g.DrawString("停止", f, Brushes.White, new RectangleF(pill.X + 22f, pill.Y + 0.5f, pill.Width - 26f, pill.Height), sf);
				}
				return;
			}

			bool activeToggle = false;
			Color activeBg = Color.FromArgb(52, 60, 74);
			Color iconColor = Color.FromArgb(224, 230, 238);

			if (slot.Id == BarButtonId.FollowWindow && _session.FollowWindow)
			{
				activeToggle = true;
				activeBg = Color.FromArgb(46, 59, 130, 246);
				iconColor = Color.FromArgb(96, 165, 250);
			}
			else if (slot.Id == BarButtonId.ToggleCursor)
			{
				if (_session.CaptureCursor)
				{
					activeToggle = true;
					activeBg = Color.FromArgb(36, 7, 193, 96);
					iconColor = GreenAccent;
				}
				else
				{
					iconColor = Color.FromArgb(130, 140, 155);
				}
			}
			else if (slot.Id == BarButtonId.PauseResume && _session.IsPaused)
			{
				activeToggle = true;
				activeBg = Color.FromArgb(48, 7, 193, 96);
				iconColor = GreenAccent;
			}
			else if (slot.Id == BarButtonId.Cancel && hovered)
			{
				iconColor = RedAccent;
			}

			if (hovered || activeToggle)
			{
				Color bg = hovered
					? (slot.Id == BarButtonId.Cancel ? Color.FromArgb(65, 239, 68, 68) : Color.FromArgb(56, 65, 80))
					: activeBg;
				using (GraphicsPath hp = AppIconFactory.CreateRoundedRect(r, 6f))
				using (SolidBrush hb = new SolidBrush(bg))
				{
					g.FillPath(hb, hp);
				}
			}

			using (Pen pen = new Pen(iconColor, 1.7f))
			using (SolidBrush br = new SolidBrush(iconColor))
			{
				pen.StartCap = LineCap.Round;
				pen.EndCap = LineCap.Round;
				pen.LineJoin = LineJoin.Round;

				switch (slot.Id)
				{
				case BarButtonId.PauseResume:
					if (_session.IsPaused)
					{
						// Play triangle
						PointF[] tri = new PointF[]
						{
							new PointF(cx - 4f, cy - 5.5f),
							new PointF(cx + 5.5f, cy),
							new PointF(cx - 4f, cy + 5.5f)
						};
						g.FillPolygon(br, tri);
					}
					else
					{
						// Pause bars
						using (GraphicsPath b1 = AppIconFactory.CreateRoundedRect(new RectangleF(cx - 4.5f, cy - 5.5f, 3f, 11f), 1f))
						using (GraphicsPath b2 = AppIconFactory.CreateRoundedRect(new RectangleF(cx + 1.5f, cy - 5.5f, 3f, 11f), 1f))
						{
							g.FillPath(br, b1);
							g.FillPath(br, b2);
						}
					}
					break;

				case BarButtonId.FollowWindow:
					// Mini window frame icon
					using (GraphicsPath wp = AppIconFactory.CreateRoundedRect(new RectangleF(cx - 7.5f, cy - 6f, 15f, 12f), 2f))
					{
						g.DrawPath(pen, wp);
					}
					g.DrawLine(pen, cx - 7f, cy - 2f, cx + 7f, cy - 2f);
					break;

				case BarButtonId.ToggleCursor:
					// Crisp mouse pointer arrow
					PointF[] ptr = new PointF[]
					{
						new PointF(cx - 4.5f, cy - 6.5f),
						new PointF(cx - 4.5f, cy + 5.5f),
						new PointF(cx - 1f, cy + 2.5f),
						new PointF(cx + 2f, cy + 6.5f),
						new PointF(cx + 4f, cy + 5.2f),
						new PointF(cx + 1.2f, cy + 1.5f),
						new PointF(cx + 5.2f, cy + 1.2f)
					};
					g.FillPolygon(br, ptr);
					if (!_session.CaptureCursor)
					{
						using (Pen slash = new Pen(RedAccent, 1.8f))
						{
							g.DrawLine(slash, cx - 6.5f, cy + 6.5f, cx + 6.5f, cy - 6.5f);
						}
					}
					break;

				case BarButtonId.Cancel:
					g.DrawLine(pen, cx - 4.8f, cy - 4.8f, cx + 4.8f, cy + 4.8f);
					g.DrawLine(pen, cx + 4.8f, cy - 4.8f, cx - 4.8f, cy + 4.8f);
					break;
				}
			}
		}

		protected override void Dispose(bool disposing)
		{
			if (disposing)
			{
				_uiTimer.Stop();
				_uiTimer.Dispose();
				_tip.Dispose();
				if (_borderForm != null && !_borderForm.IsDisposed)
				{
					_borderForm.Dispose();
				}
			}
			base.Dispose(disposing);
		}
	}
}
