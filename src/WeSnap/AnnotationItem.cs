using System.Drawing;

namespace WeSnap
{
	internal sealed class AnnotationItem
	{
		public AnnotationTool Tool { get; set; }

		public Color Color { get; set; }

		public float StrokeWidth { get; set; }

		public Rectangle Bounds { get; set; }

		public PointF Start { get; set; }

		public PointF End { get; set; }

		public PointF[] Points { get; set; }

		public float BrushRadius { get; set; }

		public int BlockSize { get; set; }

		public Point TextLocation { get; set; }

		public string Text { get; set; }

		public float FontSize { get; set; }
	}
}
