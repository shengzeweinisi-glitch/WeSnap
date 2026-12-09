namespace WeSnap
{
	internal static class MathUtil
	{
		public static int Clamp(int value, int min, int max)
		{
			if (max < min)
			{
				return min;
			}
			if (value < min)
			{
				return min;
			}
			if (value > max)
			{
				return max;
			}
			return value;
		}

		public static float Clamp(float value, float min, float max)
		{
			if (max < min)
			{
				return min;
			}
			if (value < min)
			{
				return min;
			}
			if (value > max)
			{
				return max;
			}
			return value;
		}

		public static double Clamp(double value, double min, double max)
		{
			if (max < min)
			{
				return min;
			}
			if (value < min)
			{
				return min;
			}
			if (value > max)
			{
				return max;
			}
			return value;
		}
	}
}
