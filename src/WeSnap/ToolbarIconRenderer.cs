using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;

namespace WeSnap
{
	internal static class ToolbarIconRenderer
	{
		public static void DrawIcon(Graphics g, ToolbarActionId action, Rectangle bounds, Color color)
		{
			GraphicsState gstate = g.Save();
			try
			{
				g.SmoothingMode = SmoothingMode.HighQuality;
				g.PixelOffsetMode = PixelOffsetMode.HighQuality;
				g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;

				float cx = bounds.X + bounds.Width * 0.5f;
				float cy = bounds.Y + bounds.Height * 0.5f;
				float r = Math.Min(bounds.Width, bounds.Height) * 0.28f; // ~8.5px optical radius for 32px button

				using (Pen pen = new Pen(color, 1.65f))
				using (SolidBrush brush = new SolidBrush(color))
				{
					pen.StartCap = LineCap.Round;
					pen.EndCap = LineCap.Round;
					pen.LineJoin = LineJoin.Round;

					switch (action)
					{
					case ToolbarActionId.Rectangle:
					{
						RectangleF rr = new RectangleF(cx - r, cy - r * 0.78f, r * 2f, r * 1.56f);
						using (GraphicsPath path = AppIconFactory.CreateRoundedRect(rr, 2.2f))
						{
							g.DrawPath(pen, path);
						}
						break;
					}
					case ToolbarActionId.Ellipse:
					{
						g.DrawEllipse(pen, cx - r, cy - r * 0.78f, r * 2f, r * 1.56f);
						break;
					}
					case ToolbarActionId.Arrow:
					{
						// Sleek filled diagonal arrow (pointing top-right, WeChat / Snipaste style)
						PointF tail = new PointF(cx - r * 0.85f, cy + r * 0.82f);
						PointF tip = new PointF(cx + r * 0.88f, cy - r * 0.88f);
						PointF neck = new PointF(cx + r * 0.36f, cy - r * 0.36f);
						using (Pen shaftPen = new Pen(color, 1.9f))
						{
							shaftPen.StartCap = LineCap.Round;
							shaftPen.EndCap = LineCap.Flat;
							g.DrawLine(shaftPen, tail, neck);
						}
						PointF[] head = new PointF[]
						{
							tip,
							new PointF(cx + r * 0.04f, cy - r * 0.80f),
							new PointF(cx + r * 0.34f, cy - r * 0.34f),
							new PointF(cx + r * 0.80f, cy - r * 0.04f)
						};
						g.FillPolygon(brush, head);
						break;
					}
					case ToolbarActionId.Brush:
					{
						// Sleek angled pencil/pen body + nib
						GraphicsState s2 = g.Save();
						try
						{
							g.TranslateTransform(cx, cy);
							g.RotateTransform(-45f);
							RectangleF body = new RectangleF(-r * 0.65f, -r * 0.26f, r * 1.35f, r * 0.52f);
							using (GraphicsPath bp = AppIconFactory.CreateRoundedRect(body, 1.4f))
							{
								g.DrawPath(pen, bp);
							}
							// Nib triangle on left
							PointF[] nib = new PointF[]
							{
								new PointF(-r * 0.65f, -r * 0.25f),
								new PointF(-r * 1.05f, 0f),
								new PointF(-r * 0.65f, r * 0.25f)
							};
							g.FillPolygon(brush, nib);
							// Cap divider line on right
							g.DrawLine(pen, r * 0.38f, -r * 0.25f, r * 0.38f, r * 0.25f);
						}
						finally
						{
							g.Restore(s2);
						}
						break;
					}
					case ToolbarActionId.Mosaic:
					{
						// Clean 3x3 rounded mosaic grid
						float cell = r * 0.62f;
						float gap = 1.1f;
						float total = cell * 3f + gap * 2f;
						float ox = cx - total * 0.5f;
						float oy = cy - total * 0.5f;
						using (SolidBrush lightBrush = new SolidBrush(Color.FromArgb(85, color)))
						{
							for (int row = 0; row < 3; row++)
							{
								for (int col = 0; col < 3; col++)
								{
									RectangleF cr = new RectangleF(ox + col * (cell + gap), oy + row * (cell + gap), cell, cell);
									using (GraphicsPath cp = AppIconFactory.CreateRoundedRect(cr, 1.0f))
									{
										g.FillPath(((row + col) % 2 == 0) ? brush : lightBrush, cp);
									}
								}
							}
						}
						break;
					}
					case ToolbarActionId.Text:
					{
						// Clean modern serif-hinted 'T'
						float topY = cy - r * 0.82f;
						float botY = cy + r * 0.86f;
						g.DrawLine(pen, cx - r * 0.78f, topY, cx + r * 0.78f, topY);
						g.DrawLine(pen, cx - r * 0.78f, topY, cx - r * 0.78f, topY + r * 0.26f);
						g.DrawLine(pen, cx + r * 0.78f, topY, cx + r * 0.78f, topY + r * 0.26f);
						g.DrawLine(pen, cx, topY, cx, botY);
						g.DrawLine(pen, cx - r * 0.34f, botY, cx + r * 0.34f, botY);
						break;
					}
					case ToolbarActionId.Undo:
					{
						// Smooth curved undo arrow with filled triangular arrowhead
						using (GraphicsPath arc = new GraphicsPath())
						{
							arc.AddArc(cx - r * 0.82f, cy - r * 0.28f, r * 1.64f, r * 1.28f, 208f, 152f);
							g.DrawPath(pen, arc);
						}
						PointF[] head = new PointF[]
						{
							new PointF(cx - r * 0.96f, cy - r * 0.02f),
							new PointF(cx - r * 0.74f, cy - r * 0.70f),
							new PointF(cx - r * 0.26f, cy - r * 0.16f)
						};
						g.FillPolygon(brush, head);
						break;
					}
					case ToolbarActionId.Redo:
					{
						// Mirror curved redo arrow
						using (GraphicsPath arc = new GraphicsPath())
						{
							arc.AddArc(cx - r * 0.82f, cy - r * 0.28f, r * 1.64f, r * 1.28f, 180f, 152f);
							g.DrawPath(pen, arc);
						}
						PointF[] head = new PointF[]
						{
							new PointF(cx + r * 0.96f, cy - r * 0.02f),
							new PointF(cx + r * 0.74f, cy - r * 0.70f),
							new PointF(cx + r * 0.26f, cy - r * 0.16f)
						};
						g.FillPolygon(brush, head);
						break;
					}
					case ToolbarActionId.Pin:
					{
						// Modern 45-degree tilted thumbtack (Fluent / Snipaste style)
						GraphicsState s2 = g.Save();
						try
						{
							g.TranslateTransform(cx, cy);
							g.RotateTransform(45f);
							// Top cap
							RectangleF cap = new RectangleF(-r * 0.42f, -r * 0.95f, r * 0.84f, r * 0.24f);
							using (GraphicsPath cp = AppIconFactory.CreateRoundedRect(cap, 1.2f))
							{
								g.FillPath(brush, cp);
							}
							// Tapered pin body
							PointF[] body = new PointF[]
							{
								new PointF(-r * 0.28f, -r * 0.74f),
								new PointF(r * 0.28f, -r * 0.74f),
								new PointF(r * 0.42f, r * 0.06f),
								new PointF(-r * 0.42f, r * 0.06f)
							};
							g.DrawPolygon(pen, body);
							// Collar flange
							g.DrawLine(pen, -r * 0.68f, r * 0.08f, r * 0.68f, r * 0.08f);
							// Sharp needle
							g.DrawLine(pen, 0f, r * 0.10f, 0f, r * 0.96f);
						}
						finally
						{
							g.Restore(s2);
						}
						break;
					}
					case ToolbarActionId.Translate:
					{
						// Crisp modern bordered translation badge with optically dead-centered "译"
						RectangleF badge = new RectangleF(cx - r * 0.96f, cy - r * 0.94f, r * 1.92f, r * 1.88f);
						using (GraphicsPath bp = AppIconFactory.CreateRoundedRect(badge, 3.6f))
						using (Pen bPen = new Pen(color, 1.45f))
						{
							g.DrawPath(bPen, bp);
						}
						using (Font tf = new Font("Microsoft YaHei UI", Math.Max(10.5f, r * 1.22f), FontStyle.Bold, GraphicsUnit.Pixel))
						using (StringFormat tsf = new StringFormat())
						{
							tsf.Alignment = StringAlignment.Center;
							tsf.LineAlignment = StringAlignment.Center;
							g.DrawString("译", tf, brush, new RectangleF(badge.X + 0.5f, badge.Y + 0.8f, badge.Width, badge.Height), tsf);
						}
						break;
					}
					case ToolbarActionId.Record:
					{
						// Sleek modern video camera body + lens cone + red recording indicator dot
						RectangleF camBody = new RectangleF(cx - r * 1.02f, cy - r * 0.64f, r * 1.38f, r * 1.28f);
						using (GraphicsPath cp = AppIconFactory.CreateRoundedRect(camBody, 2.6f))
						{
							g.DrawPath(pen, cp);
						}
						PointF[] lens = new PointF[]
						{
							new PointF(camBody.Right + 0.8f, cy - r * 0.24f),
							new PointF(cx + r * 1.04f, cy - r * 0.52f),
							new PointF(cx + r * 1.04f, cy + r * 0.52f),
							new PointF(camBody.Right + 0.8f, cy + r * 0.24f)
						};
						g.DrawPolygon(pen, lens);
						float dotR = r * 0.27f;
						g.FillEllipse(brush, camBody.X + camBody.Width * 0.5f - dotR, cy - dotR, dotR * 2f, dotR * 2f);
						break;
					}
					case ToolbarActionId.Save:
					{
						// Clean modern download-to-tray icon
						g.DrawLine(pen, cx, cy - r * 0.85f, cx, cy + r * 0.28f);
						g.DrawLines(pen, new PointF[]
						{
							new PointF(cx - r * 0.46f, cy - r * 0.12f),
							new PointF(cx, cy + r * 0.36f),
							new PointF(cx + r * 0.46f, cy - r * 0.12f)
						});
						using (GraphicsPath tray = new GraphicsPath())
						{
							float tx = cx - r * 0.82f;
							float ty = cy + r * 0.38f;
							float tw = r * 1.64f;
							float th = r * 0.46f;
							tray.AddLine(tx, ty, tx, ty + th - 1.8f);
							tray.AddArc(tx, ty + th - 3.6f, 3.6f, 3.6f, 180f, -90f);
							tray.AddLine(tx + 1.8f, ty + th, tx + tw - 1.8f, ty + th);
							tray.AddArc(tx + tw - 3.6f, ty + th - 3.6f, 3.6f, 3.6f, 90f, -90f);
							tray.AddLine(tx + tw, ty + th - 1.8f, tx + tw, ty);
							g.DrawPath(pen, tray);
						}
						break;
					}
					case ToolbarActionId.Cancel:
					{
						// Balanced crisp close '×'
						using (Pen xPen = new Pen(color, 1.85f))
						{
							xPen.StartCap = LineCap.Round;
							xPen.EndCap = LineCap.Round;
							float d = r * 0.64f;
							g.DrawLine(xPen, cx - d, cy - d, cx + d, cy + d);
							g.DrawLine(xPen, cx + d, cy - d, cx - d, cy + d);
						}
						break;
					}
					case ToolbarActionId.Confirm:
					{
						// Sleek checkmark
						using (Pen okPen = new Pen(color, 2.0f))
						{
							okPen.StartCap = LineCap.Round;
							okPen.EndCap = LineCap.Round;
							okPen.LineJoin = LineJoin.Round;
							g.DrawLines(okPen, new PointF[]
							{
								new PointF(cx - r * 0.72f, cy + r * 0.04f),
								new PointF(cx - r * 0.16f, cy + r * 0.58f),
								new PointF(cx + r * 0.78f, cy - r * 0.54f)
							});
						}
						break;
					}
					}
				}
			}
			finally
			{
				g.Restore(gstate);
			}
		}
	}
}
