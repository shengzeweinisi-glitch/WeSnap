using System;
using System.Drawing;
using System.Windows.Forms;

namespace WeSnap
{
	internal sealed class RecordingBorderForm : Form
	{
		private const int BorderThickness = 3;

		private static readonly Color RecordingColor = Color.FromArgb(239, 68, 68);

		private static readonly Color PausedColor = Color.FromArgb(245, 158, 11);

		private Rectangle _targetRect;

		private bool _paused;

		private bool _pulseBright = true;

		protected override bool ShowWithoutActivation
		{
			get { return true; }
		}

		protected override CreateParams CreateParams
		{
			get
			{
				CreateParams cp = base.CreateParams;
				cp.ExStyle |= (int)NativeMethods.WS_EX_TOOLWINDOW | NativeMethods.WS_EX_TRANSPARENT | NativeMethods.WS_EX_NOACTIVATE;
				return cp;
			}
		}

		public RecordingBorderForm(Rectangle targetScreenRect)
		{
			base.FormBorderStyle = FormBorderStyle.None;
			base.StartPosition = FormStartPosition.Manual;
			base.ShowInTaskbar = false;
			base.TopMost = true;
			SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
			ApplyTargetBounds(targetScreenRect);
		}

		protected override void OnHandleCreated(EventArgs e)
		{
			base.OnHandleCreated(e);
			NativeMethods.TryExcludeFromCapture(base.Handle);
		}

		public void ApplyTargetBounds(Rectangle targetScreenRect)
		{
			if (targetScreenRect.Width <= 0 || targetScreenRect.Height <= 0)
			{
				return;
			}
			_targetRect = targetScreenRect;
			int outerX = targetScreenRect.Left - BorderThickness;
			int outerY = targetScreenRect.Top - BorderThickness;
			int outerW = targetScreenRect.Width + BorderThickness * 2;
			int outerH = targetScreenRect.Height + BorderThickness * 2;
			base.Bounds = new Rectangle(outerX, outerY, outerW, outerH);

			Region reg = new Region(new Rectangle(0, 0, outerW, outerH));
			reg.Exclude(new Rectangle(BorderThickness, BorderThickness, targetScreenRect.Width, targetScreenRect.Height));
			Region old = base.Region;
			base.Region = reg;
			if (old != null)
			{
				old.Dispose();
			}
			Invalidate();
		}

		public void SetState(bool paused, bool pulseBright)
		{
			if (_paused != paused || _pulseBright != pulseBright)
			{
				_paused = paused;
				_pulseBright = pulseBright;
				Invalidate();
			}
		}

		protected override void OnPaint(PaintEventArgs e)
		{
			Color baseColor = _paused ? PausedColor : RecordingColor;
			Color drawColor = _pulseBright
				? baseColor
				: Color.FromArgb(Math.Max(0, baseColor.R - 45), Math.Max(0, baseColor.G - 20), Math.Max(0, baseColor.B - 20));
			using (SolidBrush br = new SolidBrush(drawColor))
			{
				e.Graphics.FillRectangle(br, base.ClientRectangle);
			}
		}
	}
}
