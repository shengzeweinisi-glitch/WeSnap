using System;
using System.Drawing;

namespace WeSnap
{
	internal static class GeometryHelper
	{
		public static Rectangle NormalizeRect(Point a, Point b)
		{
			return new Rectangle(Math.Min(a.X, b.X), Math.Min(a.Y, b.Y), Math.Abs(b.X - a.X), Math.Abs(b.Y - a.Y));
		}

		public static Rectangle ClampRect(Rectangle r, Rectangle bounds)
		{
			int left = MathUtil.Clamp(r.Left, bounds.Left, bounds.Right);
			int top = MathUtil.Clamp(r.Top, bounds.Top, bounds.Bottom);
			int right = MathUtil.Clamp(r.Right, bounds.Left, bounds.Right);
			int bottom = MathUtil.Clamp(r.Bottom, bounds.Top, bounds.Bottom);
			return Rectangle.FromLTRB(left, top, right, bottom);
		}

		public static Rectangle[] GetHandleRects(Rectangle sel, int size)
		{
			int num = size / 2;
			int num2 = sel.Left + sel.Width / 2;
			int num3 = sel.Top + sel.Height / 2;
			return new Rectangle[8]
			{
				new Rectangle(sel.Left - num, sel.Top - num, size, size),
				new Rectangle(num2 - num, sel.Top - num, size, size),
				new Rectangle(sel.Right - num, sel.Top - num, size, size),
				new Rectangle(sel.Right - num, num3 - num, size, size),
				new Rectangle(sel.Right - num, sel.Bottom - num, size, size),
				new Rectangle(num2 - num, sel.Bottom - num, size, size),
				new Rectangle(sel.Left - num, sel.Bottom - num, size, size),
				new Rectangle(sel.Left - num, num3 - num, size, size)
			};
		}

		public static ResizeHandle HitTestHandle(Rectangle sel, Point pt, int tol)
		{
			if (sel.Width <= 0 || sel.Height <= 0)
			{
				return ResizeHandle.None;
			}
			bool flag = Math.Abs(pt.X - sel.Left) <= tol;
			bool flag2 = Math.Abs(pt.X - sel.Right) <= tol;
			bool flag3 = Math.Abs(pt.Y - sel.Top) <= tol;
			bool flag4 = Math.Abs(pt.Y - sel.Bottom) <= tol;
			bool flag5 = pt.X >= sel.Left - tol && pt.X <= sel.Right + tol;
			bool flag6 = pt.Y >= sel.Top - tol && pt.Y <= sel.Bottom + tol;
			if (flag && flag3)
			{
				return ResizeHandle.TopLeft;
			}
			if (flag2 && flag3)
			{
				return ResizeHandle.TopRight;
			}
			if (flag2 && flag4)
			{
				return ResizeHandle.BottomRight;
			}
			if (flag && flag4)
			{
				return ResizeHandle.BottomLeft;
			}
			if (flag3 && flag5)
			{
				return ResizeHandle.Top;
			}
			if (flag4 && flag5)
			{
				return ResizeHandle.Bottom;
			}
			if (flag && flag6)
			{
				return ResizeHandle.Left;
			}
			if (flag2 && flag6)
			{
				return ResizeHandle.Right;
			}
			if (sel.Contains(pt))
			{
				return ResizeHandle.Move;
			}
			return ResizeHandle.None;
		}

		public static Rectangle ApplyResize(Rectangle init, ResizeHandle handle, int dx, int dy, Rectangle bounds)
		{
			switch (handle)
			{
			case ResizeHandle.None:
				return init;
			case ResizeHandle.Move:
			{
				int x = MathUtil.Clamp(init.X + dx, bounds.Left, Math.Max(bounds.Left, bounds.Right - init.Width));
				int y = MathUtil.Clamp(init.Y + dy, bounds.Top, Math.Max(bounds.Top, bounds.Bottom - init.Height));
				return new Rectangle(x, y, init.Width, init.Height);
			}
			default:
			{
				int num = init.Left;
				int num2 = init.Top;
				int num3 = init.Right;
				int num4 = init.Bottom;
				switch (handle)
				{
				case ResizeHandle.TopLeft:
					num += dx;
					num2 += dy;
					break;
				case ResizeHandle.Top:
					num2 += dy;
					break;
				case ResizeHandle.TopRight:
					num3 += dx;
					num2 += dy;
					break;
				case ResizeHandle.Right:
					num3 += dx;
					break;
				case ResizeHandle.BottomRight:
					num3 += dx;
					num4 += dy;
					break;
				case ResizeHandle.Bottom:
					num4 += dy;
					break;
				case ResizeHandle.BottomLeft:
					num += dx;
					num4 += dy;
					break;
				case ResizeHandle.Left:
					num += dx;
					break;
				}
				if (num > num3)
				{
					int num5 = num;
					num = num3;
					num3 = num5;
				}
				if (num2 > num4)
				{
					int num6 = num2;
					num2 = num4;
					num4 = num6;
				}
				num = MathUtil.Clamp(num, bounds.Left, bounds.Right - 4);
				num2 = MathUtil.Clamp(num2, bounds.Top, bounds.Bottom - 4);
				num3 = MathUtil.Clamp(num3, num + 4, bounds.Right);
				num4 = MathUtil.Clamp(num4, num2 + 4, bounds.Bottom);
				return Rectangle.FromLTRB(num, num2, num3, num4);
			}
			}
		}

		public static PointF[] ComputeArrowPolygon(PointF start, PointF end, float strokeWidth)
		{
			float num = end.X - start.X;
			float num2 = end.Y - start.Y;
			float num3 = (float)Math.Sqrt(num * num + num2 * num2);
			if (num3 < 2f)
			{
				return new PointF[0];
			}
			float num4 = num / num3;
			float num5 = num2 / num3;
			float num6 = 0f - num5;
			float num7 = num4;
			float num8 = MathUtil.Clamp(strokeWidth * 4.5f, 12f, Math.Max(12f, num3 * 0.45f));
			float num9 = MathUtil.Clamp(strokeWidth * 2.4f, 6f, num8 * 0.65f);
			float num10 = Math.Max(1.8f, strokeWidth * 0.85f);
			float num11 = Math.Max(0.8f, strokeWidth * 0.25f);
			float num12 = end.X - num4 * num8;
			float num13 = end.Y - num5 * num8;
			return new PointF[7]
			{
				new PointF(start.X + num6 * num11, start.Y + num7 * num11),
				new PointF(num12 + num6 * num10, num13 + num7 * num10),
				new PointF(num12 + num6 * num9, num13 + num7 * num9),
				end,
				new PointF(num12 - num6 * num9, num13 - num7 * num9),
				new PointF(num12 - num6 * num10, num13 - num7 * num10),
				new PointF(start.X - num6 * num11, start.Y - num7 * num11)
			};
		}

		public static Point ComputeToolbarPosition(Rectangle sel, Size tbSize, Rectangle screen, int margin, int extraSubH)
		{
			int num = tbSize.Height + extraSubH;
			int x = MathUtil.Clamp(sel.Right - tbSize.Width, screen.Left + margin, Math.Max(screen.Left + margin, screen.Right - tbSize.Width - margin));
			int num2 = sel.Bottom + margin;
			if (num2 + num <= screen.Bottom - margin)
			{
				return new Point(x, num2);
			}
			int num3 = sel.Top - margin - tbSize.Height;
			if (num3 >= screen.Top + margin && (extraSubH == 0 || num3 - extraSubH >= screen.Top + margin))
			{
				return new Point(x, num3);
			}
			int y = MathUtil.Clamp(sel.Bottom - margin - num, screen.Top + margin, Math.Max(screen.Top + margin, screen.Bottom - num - margin));
			return new Point(x, y);
		}

		public static Point ComputeMagnifierPosition(Point cursor, Size magSize, Rectangle screen, int offset)
		{
			int num = cursor.X + offset;
			int num2 = cursor.Y + offset;
			if (num + magSize.Width > screen.Right - 4)
			{
				num = cursor.X - offset - magSize.Width;
			}
			if (num2 + magSize.Height > screen.Bottom - 4)
			{
				num2 = cursor.Y - offset - magSize.Height;
			}
			num = MathUtil.Clamp(num, screen.Left + 4, Math.Max(screen.Left + 4, screen.Right - magSize.Width - 4));
			num2 = MathUtil.Clamp(num2, screen.Top + 4, Math.Max(screen.Top + 4, screen.Bottom - magSize.Height - 4));
			return new Point(num, num2);
		}
	}
}
