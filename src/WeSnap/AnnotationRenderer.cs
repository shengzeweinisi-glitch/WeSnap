using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;

namespace WeSnap
{
	internal static class AnnotationRenderer
	{
		public static void RenderAll(Graphics g, IList<AnnotationItem> items, MosaicCache mosaic, Rectangle clip, int ox, int oy)
		{
			if (items == null || items.Count == 0)
			{
				return;
			}
			GraphicsState gstate = g.Save();
			try
			{
				g.SetClip(clip);
				g.SmoothingMode = SmoothingMode.AntiAlias;
				g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
				foreach (AnnotationItem item in items)
				{
					RenderItem(g, item, mosaic, ox, oy);
				}
			}
			finally
			{
				g.Restore(gstate);
			}
		}

		public static void RenderItem(Graphics g, AnnotationItem item, MosaicCache mosaic, int ox, int oy)
		{
			switch (item.Tool)
			{
			case AnnotationTool.Rectangle:
				if (item.Bounds.Width > 0 && item.Bounds.Height > 0)
				{
					using (Pen pen3 = new Pen(item.Color, item.StrokeWidth))
					{
						pen3.LineJoin = LineJoin.Round;
						g.DrawRectangle(pen3, item.Bounds.X + ox, item.Bounds.Y + oy, item.Bounds.Width, item.Bounds.Height);
						break;
					}
				}
				break;
			case AnnotationTool.Ellipse:
				if (item.Bounds.Width > 0 && item.Bounds.Height > 0)
				{
					using (Pen pen = new Pen(item.Color, item.StrokeWidth))
					{
						g.DrawEllipse(pen, item.Bounds.X + ox, item.Bounds.Y + oy, item.Bounds.Width, item.Bounds.Height);
						break;
					}
				}
				break;
			case AnnotationTool.Arrow:
			{
				PointF[] array = GeometryHelper.ComputeArrowPolygon(new PointF(item.Start.X + (float)ox, item.Start.Y + (float)oy), new PointF(item.End.X + (float)ox, item.End.Y + (float)oy), item.StrokeWidth);
				if (array.Length >= 3)
				{
					using (SolidBrush brush2 = new SolidBrush(item.Color))
					{
						g.FillPolygon(brush2, array);
						break;
					}
				}
				break;
			}
			case AnnotationTool.Brush:
			{
				if (item.Points == null || item.Points.Length == 0)
				{
					break;
				}
				if (item.Points.Length == 1)
				{
					float num2 = item.StrokeWidth / 2f;
					using (SolidBrush brush3 = new SolidBrush(item.Color))
					{
						g.FillEllipse(brush3, item.Points[0].X + (float)ox - num2, item.Points[0].Y + (float)oy - num2, item.StrokeWidth, item.StrokeWidth);
						break;
					}
				}
				PointF[] points2 = OffsetPoints(item.Points, ox, oy);
				using (Pen pen4 = new Pen(item.Color, item.StrokeWidth))
				{
					pen4.StartCap = LineCap.Round;
					pen4.EndCap = LineCap.Round;
					pen4.LineJoin = LineJoin.Round;
					g.DrawLines(pen4, points2);
					break;
				}
			}
			case AnnotationTool.Mosaic:
			{
				if (item.Points == null || item.Points.Length == 0)
				{
					break;
				}
				Bitmap mosaicBitmap = mosaic.GetMosaicBitmap(item.BlockSize);
				using (TextureBrush textureBrush = new TextureBrush(mosaicBitmap, WrapMode.Clamp))
				{
					if (ox != 0 || oy != 0)
					{
						textureBrush.TranslateTransform(ox, oy);
					}
					float num = item.BrushRadius * 2f;
					if (item.Points.Length == 1)
					{
						g.FillEllipse(textureBrush, item.Points[0].X + (float)ox - item.BrushRadius, item.Points[0].Y + (float)oy - item.BrushRadius, num, num);
						break;
					}
					PointF[] points = OffsetPoints(item.Points, ox, oy);
					using (Pen pen2 = new Pen(textureBrush, num))
					{
						pen2.StartCap = LineCap.Round;
						pen2.EndCap = LineCap.Round;
						pen2.LineJoin = LineJoin.Round;
						g.DrawLines(pen2, points);
						break;
					}
				}
			}
			case AnnotationTool.Text:
			{
				if (string.IsNullOrEmpty(item.Text))
				{
					break;
				}
				using (Font font = new Font("Microsoft YaHei UI", item.FontSize, FontStyle.Regular, GraphicsUnit.Pixel))
				{
					using (SolidBrush brush = new SolidBrush(item.Color))
					{
						using (StringFormat stringFormat = new StringFormat(StringFormat.GenericTypographic))
						{
							stringFormat.FormatFlags = StringFormatFlags.MeasureTrailingSpaces;
							g.DrawString(item.Text, font, brush, item.TextLocation.X + ox, item.TextLocation.Y + oy, stringFormat);
							break;
						}
					}
				}
			}
			}
		}

		private static PointF[] OffsetPoints(PointF[] src, int ox, int oy)
		{
			PointF[] array = new PointF[src.Length];
			for (int i = 0; i < src.Length; i++)
			{
				array[i] = new PointF(src[i].X + (float)ox, src[i].Y + (float)oy);
			}
			return array;
		}

		public static Bitmap RenderFinal(Bitmap fullScreen, Rectangle sel, IList<AnnotationItem> items, MosaicCache mosaic)
		{
			int width = Math.Max(1, sel.Width);
			int height = Math.Max(1, sel.Height);
			Bitmap bitmap = new Bitmap(width, height, PixelFormat.Format32bppArgb);
			using (Graphics graphics = Graphics.FromImage(bitmap))
			{
				graphics.InterpolationMode = InterpolationMode.NearestNeighbor;
				graphics.PixelOffsetMode = PixelOffsetMode.Half;
				graphics.DrawImage(fullScreen, new Rectangle(0, 0, width, height), new Rectangle(sel.X, sel.Y, width, height), GraphicsUnit.Pixel);
				RenderAll(graphics, items, mosaic, new Rectangle(0, 0, width, height), -sel.X, -sel.Y);
				return bitmap;
			}
		}
	}
}
