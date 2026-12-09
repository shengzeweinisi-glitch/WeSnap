using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;

namespace WeSnap
{
	internal sealed class ScreenRecorderSession : IDisposable
	{
		private readonly string _outputPath;

		private readonly IntPtr _targetWindowHandle;

		private readonly int _fps;

		private readonly int _videoWidth;

		private readonly int _videoHeight;

		private readonly object _stateLock = new object();

		private Rectangle _currentBounds;

		private volatile bool _followWindow;

		private volatile bool _captureCursor;

		private volatile bool _isPaused;

		private volatile bool _stopRequested;

		private volatile bool _targetWindowMinimized;

		private Thread _workerThread;

		private long _recordedFrames;

		private long _recordedDurationMs;

		private Exception _fatalError;

		private bool _disposed;

		public string OutputPath
		{
			get { return _outputPath; }
		}

		public int VideoWidth
		{
			get { return _videoWidth; }
		}

		public int VideoHeight
		{
			get { return _videoHeight; }
		}

		public int Fps
		{
			get { return _fps; }
		}

		public IntPtr TargetWindowHandle
		{
			get { return _targetWindowHandle; }
		}

		public bool HasTargetWindow
		{
			get { return _targetWindowHandle != IntPtr.Zero; }
		}

		public bool FollowWindow
		{
			get { return _followWindow; }
			set { _followWindow = value && _targetWindowHandle != IntPtr.Zero; }
		}

		public bool CaptureCursor
		{
			get { return _captureCursor; }
			set { _captureCursor = value; }
		}

		public bool IsPaused
		{
			get { return _isPaused; }
		}

		public bool TargetWindowMinimized
		{
			get { return _targetWindowMinimized; }
		}

		public Rectangle CurrentBounds
		{
			get
			{
				lock (_stateLock)
				{
					return _currentBounds;
				}
			}
		}

		public long RecordedFrames
		{
			get { return Interlocked.Read(ref _recordedFrames); }
		}

		public TimeSpan Elapsed
		{
			get { return TimeSpan.FromMilliseconds(Interlocked.Read(ref _recordedDurationMs)); }
		}

		public Exception FatalError
		{
			get { return _fatalError; }
		}

		public event Action<Rectangle> BoundsChanged;

		public event Action<Exception> ErrorOccurred;

		public ScreenRecorderSession(Rectangle initialScreenBounds, IntPtr targetWindowHandle, bool followWindow, bool captureCursor, int fps, string outputPath)
		{
			if (initialScreenBounds.Width < 16 || initialScreenBounds.Height < 16)
			{
				throw new ArgumentException("录制区域过小，至少需要 16×16 像素。");
			}
			_currentBounds = initialScreenBounds;
			_targetWindowHandle = targetWindowHandle;
			_followWindow = followWindow && targetWindowHandle != IntPtr.Zero;
			_captureCursor = captureCursor;
			_fps = MathUtil.Clamp(fps, 10, 60);
			_outputPath = outputPath;
			MediaFoundationMp4Writer.ComputeVideoSize(initialScreenBounds.Width, initialScreenBounds.Height, out _videoWidth, out _videoHeight);
		}

		public void Start()
		{
			if (_workerThread != null)
			{
				return;
			}
			string dir = Path.GetDirectoryName(_outputPath);
			if (!string.IsNullOrEmpty(dir))
			{
				Directory.CreateDirectory(dir);
			}
			_stopRequested = false;
			_workerThread = new Thread(RecordLoop);
			_workerThread.IsBackground = true;
			_workerThread.Name = "WeSnap-ScreenRecorder";
			_workerThread.Priority = ThreadPriority.AboveNormal;
			_workerThread.Start();
		}

		public void SetPaused(bool paused)
		{
			_isPaused = paused;
		}

		public bool Stop(bool discardFile)
		{
			_stopRequested = true;
			Thread t = _workerThread;
			if (t != null && t.IsAlive)
			{
				if (!t.Join(6000))
				{
					try { t.Abort(); } catch { }
				}
			}
			_workerThread = null;

			if (discardFile)
			{
				TryDeleteFile(_outputPath);
				return false;
			}
			return _fatalError == null && File.Exists(_outputPath) && new FileInfo(_outputPath).Length > 0;
		}

		private void RecordLoop()
		{
			MediaFoundationMp4Writer writer = null;
			Bitmap frameBmp = null;
			Graphics frameG = null;
			Bitmap scratchBmp = null;
			Graphics scratchG = null;

			try
			{
				writer = new MediaFoundationMp4Writer(_outputPath, _videoWidth, _videoHeight, _fps);
				frameBmp = new Bitmap(_videoWidth, _videoHeight, PixelFormat.Format32bppRgb);
				frameG = Graphics.FromImage(frameBmp);
				frameG.InterpolationMode = InterpolationMode.Bilinear;
				frameG.CompositingQuality = CompositingQuality.HighSpeed;

				long frameDuration100Ns = 10000000L / _fps;
				double frameIntervalMs = 1000.0 / _fps;
				Stopwatch sw = Stopwatch.StartNew();
				long pausedTotalTicks = 0L;
				long pauseStartTicks = 0L;
				bool wasPaused = false;
				long lastSampleTs = -1L;
				long nextFrameIdx = 0L;

				while (!_stopRequested)
				{
					if (_isPaused)
					{
						if (!wasPaused)
						{
							wasPaused = true;
							pauseStartTicks = sw.ElapsedTicks;
						}
						Thread.Sleep(25);
						continue;
					}
					else if (wasPaused)
					{
						pausedTotalTicks += (sw.ElapsedTicks - pauseStartTicks);
						wasPaused = false;
					}

					long activeTicks = sw.ElapsedTicks - pausedTotalTicks;
					double activeMs = activeTicks * 1000.0 / Stopwatch.Frequency;
					double targetMs = nextFrameIdx * frameIntervalMs;
					if (activeMs < targetMs - 1.5)
					{
						int sleepMs = (int)Math.Floor(targetMs - activeMs);
						if (sleepMs > 0)
						{
							Thread.Sleep(Math.Min(sleepMs, 30));
						}
						continue;
					}

					Rectangle captureRect = ResolveCaptureBounds();
					if (captureRect.Width >= 4 && captureRect.Height >= 4)
					{
						CaptureRegionToFrame(captureRect, frameBmp, frameG, ref scratchBmp, ref scratchG);
					}

					long sampleTs = (long)(activeTicks * 10000000.0 / Stopwatch.Frequency);
					if (sampleTs <= lastSampleTs)
					{
						sampleTs = lastSampleTs + 10000L;
					}
					lastSampleTs = sampleTs;

					writer.WriteFrame(frameBmp, sampleTs, frameDuration100Ns);
					Interlocked.Increment(ref _recordedFrames);
					Interlocked.Exchange(ref _recordedDurationMs, (long)activeMs);

					nextFrameIdx++;
					// Avoid spiral catch-up if system briefly stalled
					long expectedIdx = (long)(activeMs / frameIntervalMs);
					if (expectedIdx > nextFrameIdx + 2)
					{
						nextFrameIdx = expectedIdx;
					}
				}

				// Ensure at least 1 frame was written so Finalize produces a valid MP4
				if (Interlocked.Read(ref _recordedFrames) == 0 && frameBmp != null)
				{
					Rectangle captureRect = ResolveCaptureBounds();
					if (captureRect.Width >= 4 && captureRect.Height >= 4)
					{
						CaptureRegionToFrame(captureRect, frameBmp, frameG, ref scratchBmp, ref scratchG);
					}
					writer.WriteFrame(frameBmp, 0L, frameDuration100Ns);
					Interlocked.Increment(ref _recordedFrames);
				}

				writer.Finish();
			}
			catch (Exception ex)
			{
				_fatalError = ex;
				Action<Exception> handler = ErrorOccurred;
				if (handler != null)
				{
					try { handler(ex); } catch { }
				}
			}
			finally
			{
				if (scratchG != null) scratchG.Dispose();
				if (scratchBmp != null) scratchBmp.Dispose();
				if (frameG != null) frameG.Dispose();
				if (frameBmp != null) frameBmp.Dispose();
				if (writer != null) writer.Dispose();
			}
		}

		private Rectangle ResolveCaptureBounds()
		{
			Rectangle cur;
			lock (_stateLock)
			{
				cur = _currentBounds;
			}

			if (_followWindow && _targetWindowHandle != IntPtr.Zero)
			{
				Rectangle winRect;
				if (NativeMethods.TryGetWindowScreenBounds(_targetWindowHandle, out winRect))
				{
					_targetWindowMinimized = false;
					if (winRect != cur)
					{
						lock (_stateLock)
						{
							_currentBounds = winRect;
						}
						cur = winRect;
						Action<Rectangle> onBounds = BoundsChanged;
						if (onBounds != null)
						{
							try { onBounds(winRect); } catch { }
						}
					}
				}
				else
				{
					_targetWindowMinimized = true;
				}
			}
			else
			{
				_targetWindowMinimized = false;
			}

			return cur;
		}

		private static bool TryBitBltScreen(Graphics destGraphics, Rectangle srcRect)
		{
			IntPtr screenDc = NativeMethods.GetDC(IntPtr.Zero);
			if (screenDc == IntPtr.Zero)
			{
				return false;
			}
			try
			{
				IntPtr destDc = destGraphics.GetHdc();
				try
				{
					return NativeMethods.BitBlt(destDc, 0, 0, srcRect.Width, srcRect.Height, screenDc, srcRect.Left, srcRect.Top, NativeMethods.SRCCOPY);
				}
				finally
				{
					destGraphics.ReleaseHdc(destDc);
				}
			}
			catch
			{
				return false;
			}
			finally
			{
				NativeMethods.ReleaseDC(IntPtr.Zero, screenDc);
			}
		}

		private void CaptureRegionToFrame(Rectangle captureRect, Bitmap frameBmp, Graphics frameG, ref Bitmap scratchBmp, ref Graphics scratchG)
		{
			if (captureRect.Width == _videoWidth && captureRect.Height == _videoHeight)
			{
				if (TryBitBltScreen(frameG, captureRect) && _captureCursor)
				{
					DrawCursorOnGraphics(frameG, captureRect, 1.0, 1.0, 0, 0);
				}
				return;
			}

			if (scratchBmp == null || scratchBmp.Width != captureRect.Width || scratchBmp.Height != captureRect.Height)
			{
				if (scratchG != null) scratchG.Dispose();
				if (scratchBmp != null) scratchBmp.Dispose();
				scratchBmp = new Bitmap(captureRect.Width, captureRect.Height, PixelFormat.Format32bppRgb);
				scratchG = Graphics.FromImage(scratchBmp);
			}

			if (!TryBitBltScreen(scratchG, captureRect))
			{
				return;
			}
			if (_captureCursor)
			{
				DrawCursorOnGraphics(scratchG, captureRect, 1.0, 1.0, 0, 0);
			}

			// Aspect-fit into fixed video canvas so H.264 stream never distorts when window resizes
			double scale = Math.Min((double)_videoWidth / captureRect.Width, (double)_videoHeight / captureRect.Height);
			int drawW = Math.Max(1, (int)Math.Round(captureRect.Width * scale));
			int drawH = Math.Max(1, (int)Math.Round(captureRect.Height * scale));
			int offsetX = (_videoWidth - drawW) / 2;
			int offsetY = (_videoHeight - drawH) / 2;

			if (drawW < _videoWidth || drawH < _videoHeight)
			{
				frameG.Clear(Color.Black);
			}
			frameG.DrawImage(scratchBmp, new Rectangle(offsetX, offsetY, drawW, drawH), new Rectangle(0, 0, captureRect.Width, captureRect.Height), GraphicsUnit.Pixel);
		}

		private static void DrawCursorOnGraphics(Graphics g, Rectangle captureRect, double scaleX, double scaleY, int offsetX, int offsetY)
		{
			NativeMethods.CURSORINFO ci = new NativeMethods.CURSORINFO();
			ci.cbSize = Marshal.SizeOf(typeof(NativeMethods.CURSORINFO));
			if (!NativeMethods.GetCursorInfo(ref ci) || (ci.flags & NativeMethods.CURSOR_SHOWING) == 0 || ci.hCursor == IntPtr.Zero)
			{
				return;
			}

			int relX = ci.ptScreenPos.X - captureRect.Left;
			int relY = ci.ptScreenPos.Y - captureRect.Top;
			if (relX < -48 || relY < -48 || relX > captureRect.Width + 48 || relY > captureRect.Height + 48)
			{
				return;
			}

			IntPtr hIcon = NativeMethods.CopyIcon(ci.hCursor);
			if (hIcon == IntPtr.Zero)
			{
				return;
			}
			try
			{
				int hotX = 0;
				int hotY = 0;
				NativeMethods.ICONINFO ii;
				if (NativeMethods.GetIconInfo(hIcon, out ii))
				{
					hotX = ii.xHotspot;
					hotY = ii.yHotspot;
					if (ii.hbmMask != IntPtr.Zero) NativeMethods.DeleteObject(ii.hbmMask);
					if (ii.hbmColor != IntPtr.Zero) NativeMethods.DeleteObject(ii.hbmColor);
				}

				int drawX = offsetX + (int)Math.Round((relX - hotX) * scaleX);
				int drawY = offsetY + (int)Math.Round((relY - hotY) * scaleY);
				IntPtr hdc = g.GetHdc();
				try
				{
					NativeMethods.DrawIconEx(hdc, drawX, drawY, hIcon, 0, 0, 0, IntPtr.Zero, NativeMethods.DI_NORMAL);
				}
				finally
				{
					g.ReleaseHdc(hdc);
				}
			}
			finally
			{
				NativeMethods.DestroyIcon(hIcon);
			}
		}

		private static void TryDeleteFile(string path)
		{
			try
			{
				if (!string.IsNullOrEmpty(path) && File.Exists(path))
				{
					File.Delete(path);
				}
			}
			catch
			{
			}
		}

		public void Dispose()
		{
			if (_disposed)
			{
				return;
			}
			_disposed = true;
			Stop(false);
		}
	}
}
