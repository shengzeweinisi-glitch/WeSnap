using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace WeSnap
{
	internal static class AppIconFactory
	{
		public static readonly Color[] Palette = new Color[6]
		{
			Color.FromArgb(250, 81, 81),
			Color.FromArgb(255, 195, 0),
			Color.FromArgb(7, 193, 96),
			Color.FromArgb(16, 174, 255),
			Color.FromArgb(255, 255, 255),
			Color.FromArgb(31, 31, 31)
		};

		public static GraphicsPath CreateRoundedRect(RectangleF rect, float radius)
		{
			float num = Math.Min(radius * 2f, Math.Min(rect.Width, rect.Height));
			GraphicsPath graphicsPath = new GraphicsPath();
			if (num <= 0.5f)
			{
				graphicsPath.AddRectangle(rect);
				return graphicsPath;
			}
			graphicsPath.AddArc(rect.Left, rect.Top, num, num, 180f, 90f);
			graphicsPath.AddArc(rect.Right - num, rect.Top, num, num, 270f, 90f);
			graphicsPath.AddArc(rect.Right - num, rect.Bottom - num, num, num, 0f, 90f);
			graphicsPath.AddArc(rect.Left, rect.Bottom - num, num, num, 90f, 90f);
			graphicsPath.CloseFigure();
			return graphicsPath;
		}

		public static Icon CreateAppIcon(int size)
		{
			try
			{
				string exePath = System.Windows.Forms.Application.ExecutablePath;
				if (!string.IsNullOrEmpty(exePath) && System.IO.File.Exists(exePath))
				{
					Icon associated = Icon.ExtractAssociatedIcon(exePath);
					if (associated != null)
					{
						return associated;
					}
				}
			}
			catch
			{
			}
			using (Bitmap bitmap = new Bitmap(size, size))
			{
				using (Graphics graphics = Graphics.FromImage(bitmap))
				{
					graphics.SmoothingMode = SmoothingMode.AntiAlias;
					graphics.Clear(Color.Transparent);
					float num = Math.Max(1f, (float)size * 0.06f);
					float radius = (float)size * 0.24f;
					RectangleF rect = new RectangleF(num, num, (float)size - num * 2f, (float)size - num * 2f);
					using (GraphicsPath path = CreateRoundedRect(rect, radius))
					{
						using (LinearGradientBrush brush = new LinearGradientBrush(rect, Color.FromArgb(16, 206, 108), Color.FromArgb(5, 168, 82), 45f))
						{
							graphics.FillPath(brush, path);
						}
					}
					float width = Math.Max(1.6f, (float)size * 0.09f);
					float num2 = (float)size * 0.24f;
					float num3 = (float)size * 0.19f;
					using (Pen pen = new Pen(Color.White, width))
					{
						pen.StartCap = LineCap.Round;
						pen.EndCap = LineCap.Round;
						pen.LineJoin = LineJoin.Round;
						float num4 = num2;
						float num5 = num2;
						float num6 = (float)size - num2;
						float num7 = (float)size - num2;
						graphics.DrawLines(pen, new PointF[3]
						{
							new PointF(num4, num5 + num3),
							new PointF(num4, num5),
							new PointF(num4 + num3, num5)
						});
						graphics.DrawLines(pen, new PointF[3]
						{
							new PointF(num6 - num3, num5),
							new PointF(num6, num5),
							new PointF(num6, num5 + num3)
						});
						graphics.DrawLines(pen, new PointF[3]
						{
							new PointF(num6, num7 - num3),
							new PointF(num6, num7),
							new PointF(num6 - num3, num7)
						});
						graphics.DrawLines(pen, new PointF[3]
						{
							new PointF(num4 + num3, num7),
							new PointF(num4, num7),
							new PointF(num4, num7 - num3)
						});
					}
					float num8 = Math.Max(1.5f, (float)size * 0.085f);
					graphics.FillEllipse(Brushes.White, (float)size / 2f - num8, (float)size / 2f - num8, num8 * 2f, num8 * 2f);
				}
				IntPtr hicon = bitmap.GetHicon();
				try
				{
					using (Icon icon = Icon.FromHandle(hicon))
					{
						return (Icon)icon.Clone();
					}
				}
				finally
				{
					NativeMethods.DestroyIcon(hicon);
				}
			}
		}
	}
}
