using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;
using System.Windows.Forms;

namespace WeSnap
{
	internal sealed class CaptureOverlayForm : Form
	{
		private enum State
		{
			Hovering,
			Selecting,
			Selected
		}

		private static readonly Color WeChatGreen = Color.FromArgb(7, 193, 96);

		private static readonly Color TranslateBlue = Color.FromArgb(22, 119, 255);

		private static readonly Color RecordRed = Color.FromArgb(239, 68, 68);

		private readonly bool _directTranslateMode;

		private bool _recordMode;

		private Rectangle _modeBarRect = Rectangle.Empty;

		private Rectangle _modeSnapBtnRect = Rectangle.Empty;

		private Rectangle _modeRecBtnRect = Rectangle.Empty;

		private int _modeBarHovered; // 0=none, 1=snap, 2=record

		private static readonly float[] StrokeWidths = new float[3] { 2f, 4f, 7f };

		private static readonly float[] FontSizes = new float[3] { 15f, 20f, 28f };

		private static readonly float[] MosaicRadii = new float[3] { 10f, 16f, 24f };

		private static readonly int[] MosaicBlocks = new int[3] { 8, 12, 18 };

		private readonly ScreenSnapshot _snap;

		private readonly Bitmap _dimmed;

		private readonly MosaicCache _mosaic;

		private readonly List<WindowTarget> _windows;

		private readonly Rectangle _localBounds;

		private readonly AppSettings _settings;

		private readonly List<AnnotationItem> _history = new List<AnnotationItem>();

		private readonly Stack<AnnotationItem> _redo = new Stack<AnnotationItem>();

		private readonly CaptureToolbarControl _toolbar = new CaptureToolbarControl();

		private readonly AnnotationSubBarControl _subBar = new AnnotationSubBarControl();

		private State _state;

		private Rectangle _hoveredWin = Rectangle.Empty;

		private WindowTarget _hoveredTarget;

		private IntPtr _selectedWindowHandle = IntPtr.Zero;

		private string _selectedWindowTitle = string.Empty;

		private Rectangle _sel = Rectangle.Empty;

		private Point _cursor;

		private bool _useHex;

		private bool _mouseDown;

		private Point _dragStart;

		private Rectangle _initSelOnDrag;

		private ResizeHandle _activeHandle;

		private AnnotationTool _tool;

		private Color _color;

		private int _sizePreset;

		private bool _drawingAnn;

		private AnnotationItem _draft;

		private readonly List<PointF> _draftPts = new List<PointF>();

		private TextBox _textBox;

		private Point _textOrigin;

		private string _banner;

		private DateTime _bannerUntil;

		public CaptureOutcome Outcome { get; private set; }

		public Bitmap ResultBitmap { get; private set; }

		public Rectangle ResultScreenBounds { get; private set; }

		public IntPtr ResultWindowHandle { get; private set; }

		public string ResultWindowTitle { get; private set; }

		public string SavedFilePath { get; private set; }

		public CaptureOverlayForm(ScreenSnapshot snap, List<WindowTarget> windows, AppSettings settings)
			: this(snap, windows, settings, false, false)
		{
		}

		public CaptureOverlayForm(ScreenSnapshot snap, List<WindowTarget> windows, AppSettings settings, bool directTranslateMode)
			: this(snap, windows, settings, directTranslateMode, false)
		{
		}

		public CaptureOverlayForm(ScreenSnapshot snap, List<WindowTarget> windows, AppSettings settings, bool directTranslateMode, bool directRecordMode)
		{
			_directTranslateMode = directTranslateMode;
			_recordMode = !directTranslateMode && directRecordMode;
			_snap = snap;
			_windows = windows ?? new List<WindowTarget>();
			_settings = settings;
			_useHex = settings.MagnifierUseHex;
			_color = settings.DefaultColor;
			_sizePreset = MathUtil.Clamp(settings.DefaultSizePreset, 0, 2);
			_localBounds = new Rectangle(0, 0, snap.VirtualBounds.Width, snap.VirtualBounds.Height);
			_dimmed = CreateDimmed(snap.FullBitmap);
			_mosaic = new MosaicCache(snap.FullBitmap);
			base.FormBorderStyle = FormBorderStyle.None;
			base.StartPosition = FormStartPosition.Manual;
			base.Bounds = snap.VirtualBounds;
			base.ShowInTaskbar = false;
			base.TopMost = true;
			base.KeyPreview = true;
			Cursor = Cursors.Cross;
			SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
			_toolbar.Visible = false;
			_toolbar.ActionClicked += OnToolbarAction;
			_subBar.Visible = false;
			_subBar.SelectedColor = _color;
			_subBar.SelectedSizePreset = _sizePreset;
			AnnotationSubBarControl subBar = _subBar;
			Action<Color> value = delegate(Color c)
			{
				_color = c;
				if (_textBox != null)
				{
					_textBox.ForeColor = c;
				}
			};
			subBar.ColorChanged += value;
			_subBar.SizePresetChanged += delegate(int idx)
			{
				_sizePreset = idx;
				if (_textBox != null)
				{
					_textBox.Font = new Font("Microsoft YaHei UI", FontSizes[_sizePreset], FontStyle.Regular, GraphicsUnit.Pixel);
					ResizeTextBox();
				}
			};
			base.Controls.Add(_toolbar);
			base.Controls.Add(_subBar);
			NativeMethods.POINT lpPoint;
			if (NativeMethods.GetCursorPos(out lpPoint))
			{
				_cursor = new Point(lpPoint.X - snap.VirtualBounds.Left, lpPoint.Y - snap.VirtualBounds.Top);
				UpdateHoveredWindow();
			}
		}

		protected override void OnLoad(EventArgs e)
		{
			base.OnLoad(e);
			base.Bounds = _snap.VirtualBounds;
		}

		protected override void OnShown(EventArgs e)
		{
			base.OnShown(e);
			base.Bounds = _snap.VirtualBounds;
			Activate();
			Focus();
			NativeMethods.SetForegroundWindow(base.Handle);
		}

		private static Bitmap CreateDimmed(Bitmap src)
		{
			Bitmap bitmap = new Bitmap(src.Width, src.Height, PixelFormat.Format32bppArgb);
			using (Graphics graphics = Graphics.FromImage(bitmap))
			{
				graphics.DrawImageUnscaled(src, 0, 0);
				using (SolidBrush brush = new SolidBrush(Color.FromArgb(115, 0, 0, 0)))
				{
					graphics.FillRectangle(brush, 0, 0, bitmap.Width, bitmap.Height);
					return bitmap;
				}
			}
		}

		private Rectangle GetScreenAt(Point pt)
		{
			foreach (Rectangle monitorBound in _snap.MonitorBounds)
			{
				if (monitorBound.Contains(pt))
				{
					return monitorBound;
				}
			}
			return _localBounds;
		}

		private void UpdateHoveredWindow()
		{
			if (!_settings.EnableWindowAutoDetect)
			{
				_hoveredWin = Rectangle.Empty;
				_hoveredTarget = null;
				return;
			}
			foreach (WindowTarget target in _windows)
			{
				Rectangle hoveredWin = Rectangle.Intersect(target.LocalBounds, _localBounds);
				if (hoveredWin.Width >= 20 && hoveredWin.Height >= 20 && hoveredWin.Contains(_cursor))
				{
					_hoveredWin = hoveredWin;
					_hoveredTarget = target;
					return;
				}
			}
			_hoveredWin = GetScreenAt(_cursor);
			_hoveredTarget = null;
		}

		private void SyncToolbars()
		{
			_toolbar.SelectedTool = _tool;
			_toolbar.CanUndo = _history.Count > 0;
			_toolbar.CanRedo = _redo.Count > 0;
			if (_state != State.Selected || _sel.Width <= 0 || _sel.Height <= 0)
			{
				_toolbar.Visible = false;
				_subBar.Visible = false;
			}
			else
			{
				bool flag = _tool != AnnotationTool.None;
				_subBar.ShowColors = _tool != AnnotationTool.Mosaic;
				Rectangle screenAt = GetScreenAt(new Point(_sel.X + _sel.Width / 2, _sel.Y + _sel.Height / 2));
				Point location = GeometryHelper.ComputeToolbarPosition(_sel, _toolbar.Size, screenAt, 8, flag ? (_subBar.Height + 6) : 0);
				_toolbar.Location = location;
				_toolbar.Visible = true;
				_toolbar.BringToFront();
				if (flag)
				{
					int num = MathUtil.Clamp(location.X, screenAt.Left + 8, Math.Max(screenAt.Left + 8, screenAt.Right - _subBar.Width - 8));
					int num2 = location.Y + _toolbar.Height + 6;
					int num3 = ((num2 + _subBar.Height <= screenAt.Bottom - 6) ? num2 : Math.Max(screenAt.Top + 6, location.Y - _subBar.Height - 6));
					_subBar.Location = new Point(num, num3);
					_subBar.Visible = true;
					_subBar.BringToFront();
				}
				else
				{
					_subBar.Visible = false;
				}
			}
			Invalidate();
		}

		private void SelectTool(AnnotationTool t)
		{
			CommitTextBox();
			_tool = ((_tool != t) ? t : AnnotationTool.None);
			SyncToolbars();
		}

		private void OnToolbarAction(ToolbarActionId a)
		{
			switch (a)
			{
			case ToolbarActionId.Rectangle:
				SelectTool(AnnotationTool.Rectangle);
				break;
			case ToolbarActionId.Ellipse:
				SelectTool(AnnotationTool.Ellipse);
				break;
			case ToolbarActionId.Arrow:
				SelectTool(AnnotationTool.Arrow);
				break;
			case ToolbarActionId.Brush:
				SelectTool(AnnotationTool.Brush);
				break;
			case ToolbarActionId.Mosaic:
				SelectTool(AnnotationTool.Mosaic);
				break;
			case ToolbarActionId.Text:
				SelectTool(AnnotationTool.Text);
				break;
			case ToolbarActionId.Undo:
				Undo();
				break;
			case ToolbarActionId.Redo:
				Redo();
				break;
			case ToolbarActionId.Pin:
				Finish(CaptureOutcome.PinnedToScreen);
				break;
			case ToolbarActionId.Translate:
				Finish(CaptureOutcome.TranslateRegion);
				break;
			case ToolbarActionId.Record:
				FinishRecord();
				break;
			case ToolbarActionId.Save:
				FinishAsSave();
				break;
			case ToolbarActionId.Cancel:
				CancelClose();
				break;
			case ToolbarActionId.Confirm:
				Finish(CaptureOutcome.CopiedToClipboard);
				break;
			}
		}

		private void Undo()
		{
			CommitTextBox();
			if (_history.Count != 0)
			{
				AnnotationItem item = _history[_history.Count - 1];
				_history.RemoveAt(_history.Count - 1);
				_redo.Push(item);
				SyncToolbars();
			}
		}

		private void Redo()
		{
			CommitTextBox();
			if (_redo.Count != 0)
			{
				_history.Add(_redo.Pop());
				SyncToolbars();
			}
		}

		private void Finish(CaptureOutcome outcome)
		{
			if (_sel.Width > 0 && _sel.Height > 0)
			{
				CommitTextBox();
				ResultBitmap = AnnotationRenderer.RenderFinal(_snap.FullBitmap, _sel, _history, _mosaic);
				ResultScreenBounds = new Rectangle(_sel.X + _snap.VirtualBounds.Left, _sel.Y + _snap.VirtualBounds.Top, _sel.Width, _sel.Height);
				ResultWindowHandle = _selectedWindowHandle;
				ResultWindowTitle = _selectedWindowTitle;
				Outcome = outcome;
				base.DialogResult = DialogResult.OK;
				Close();
			}
		}

		private void FinishRecord()
		{
			if (_sel.Width < 16 || _sel.Height < 16)
			{
				_banner = "录屏区域过小，请框选至少 16 × 16 的区域";
				_bannerUntil = DateTime.UtcNow.AddSeconds(1.8);
				Invalidate();
				return;
			}
			CommitTextBox();
			ResultBitmap = null;
			ResultScreenBounds = new Rectangle(_sel.X + _snap.VirtualBounds.Left, _sel.Y + _snap.VirtualBounds.Top, _sel.Width, _sel.Height);
			ResultWindowHandle = _selectedWindowHandle;
			ResultWindowTitle = _selectedWindowTitle;
			Outcome = CaptureOutcome.RecordRegion;
			base.DialogResult = DialogResult.OK;
			Close();
		}

		private void ToggleRecordMode(bool enableRecord)
		{
			if (_directTranslateMode)
			{
				return;
			}
			_recordMode = enableRecord;
			Invalidate();
		}

		private void UpdateModeBarGeometry()
		{
			if (_directTranslateMode || _state != State.Hovering)
			{
				_modeBarRect = Rectangle.Empty;
				_modeSnapBtnRect = Rectangle.Empty;
				_modeRecBtnRect = Rectangle.Empty;
				return;
			}
			Rectangle screenAt = GetScreenAt(_cursor);
			int barW = 196;
			int barH = 36;
			int bx = screenAt.Left + (screenAt.Width - barW) / 2;
			int by = screenAt.Top + 18;
			_modeBarRect = new Rectangle(bx, by, barW, barH);
			_modeSnapBtnRect = new Rectangle(bx + 4, by + 4, 88, barH - 8);
			_modeRecBtnRect = new Rectangle(bx + 96, by + 4, 96, barH - 8);
		}

		private void FinishAsSave()
		{
			if (_sel.Width <= 0 || _sel.Height <= 0)
			{
				return;
			}
			CommitTextBox();
			Bitmap bitmap = AnnotationRenderer.RenderFinal(_snap.FullBitmap, _sel, _history, _mosaic);
			string initialDirectory = ((!string.IsNullOrEmpty(_settings.AutoSaveDirectory) && Directory.Exists(_settings.AutoSaveDirectory)) ? _settings.AutoSaveDirectory : Environment.GetFolderPath(Environment.SpecialFolder.MyPictures));
			using (SaveFileDialog saveFileDialog = new SaveFileDialog())
			{
				saveFileDialog.Title = "保存截图";
				saveFileDialog.InitialDirectory = initialDirectory;
				saveFileDialog.FileName = "WeSnap_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".png";
				saveFileDialog.Filter = "PNG 图片 (*.png)|*.png|JPEG 图片 (*.jpg)|*.jpg|BMP 位图 (*.bmp)|*.bmp";
				saveFileDialog.DefaultExt = "png";
				base.TopMost = false;
				if (saveFileDialog.ShowDialog(this) != DialogResult.OK)
				{
					bitmap.Dispose();
					base.TopMost = true;
					Activate();
					return;
				}
				try
				{
					ImageFormat imageFormat;
					switch (Path.GetExtension(saveFileDialog.FileName).ToLowerInvariant())
					{
					default:
						imageFormat = ImageFormat.Png;
						break;
					case ".bmp":
						imageFormat = ImageFormat.Bmp;
						break;
					case ".jpg":
					case ".jpeg":
						imageFormat = ImageFormat.Jpeg;
						break;
					}
					ImageFormat format = imageFormat;
					bitmap.Save(saveFileDialog.FileName, format);
					SavedFilePath = saveFileDialog.FileName;
					ResultBitmap = bitmap;
					ResultScreenBounds = new Rectangle(_sel.X + _snap.VirtualBounds.Left, _sel.Y + _snap.VirtualBounds.Top, _sel.Width, _sel.Height);
					Outcome = CaptureOutcome.SavedToFile;
					base.DialogResult = DialogResult.OK;
					Close();
				}
				catch (Exception ex)
				{
					bitmap.Dispose();
					base.TopMost = true;
					MessageBox.Show(this, "保存失败：" + ex.Message, "WeSnap", MessageBoxButtons.OK, MessageBoxIcon.Hand);
				}
			}
		}

		private void CancelClose()
		{
			Outcome = CaptureOutcome.Cancelled;
			base.DialogResult = DialogResult.Cancel;
			Close();
		}

		private void BeginText(Point loc)
		{
			CommitTextBox();
			int num = MathUtil.Clamp(loc.X, _sel.Left + 2, Math.Max(_sel.Left + 2, _sel.Right - 40));
			int num2 = MathUtil.Clamp(loc.Y, _sel.Top + 2, Math.Max(_sel.Top + 2, _sel.Bottom - 26));
			_textOrigin = new Point(num, num2);
			TextBox textBox = new TextBox();
			textBox.Multiline = true;
			textBox.BorderStyle = BorderStyle.FixedSingle;
			textBox.Location = _textOrigin;
			textBox.Font = new Font("Microsoft YaHei UI", FontSizes[_sizePreset], FontStyle.Regular, GraphicsUnit.Pixel);
			textBox.ForeColor = _color;
			textBox.BackColor = Color.FromArgb(248, 248, 248);
			textBox.AcceptsReturn = true;
			textBox.WordWrap = false;
			textBox.Size = new Size(120, (int)(FontSizes[_sizePreset] * 1.65f));
			textBox.TextChanged += delegate
			{
				ResizeTextBox();
			};
			textBox.KeyDown += delegate(object sender, KeyEventArgs e)
			{
				if (e.KeyCode == Keys.Escape)
				{
					e.SuppressKeyPress = true;
					CancelTextBox();
				}
				else if (e.KeyCode == Keys.Return && e.Control)
				{
					e.SuppressKeyPress = true;
					CommitTextBox();
				}
			};
			_textBox = textBox;
			base.Controls.Add(textBox);
			textBox.BringToFront();
			textBox.Focus();
		}

		private void ResizeTextBox()
		{
			if (_textBox != null)
			{
				string text = (string.IsNullOrEmpty(_textBox.Text) ? "输入文字" : (_textBox.Text + " "));
				Size size = TextRenderer.MeasureText(text, _textBox.Font);
				_textBox.Size = new Size(MathUtil.Clamp(size.Width + 18, 100, Math.Max(100, _sel.Right - _textBox.Left - 2)), MathUtil.Clamp(size.Height + 12, (int)((float)_textBox.Font.Height * 1.5f), Math.Max(32, _sel.Bottom - _textBox.Top - 2)));
			}
		}

		private void CommitTextBox()
		{
			if (_textBox != null)
			{
				string text = _textBox.Text;
				TextBox textBox = _textBox;
				_textBox = null;
				base.Controls.Remove(textBox);
				textBox.Dispose();
				if (!string.IsNullOrEmpty(text.Trim()))
				{
					_history.Add(new AnnotationItem
					{
						Tool = AnnotationTool.Text,
						TextLocation = new Point(_textOrigin.X + 2, _textOrigin.Y + 2),
						Text = text,
						FontSize = FontSizes[_sizePreset],
						Color = _color
					});
					_redo.Clear();
					SyncToolbars();
				}
				else
				{
					Invalidate();
				}
			}
		}

		private void CancelTextBox()
		{
			if (_textBox != null)
			{
				TextBox textBox = _textBox;
				_textBox = null;
				base.Controls.Remove(textBox);
				textBox.Dispose();
				Focus();
				Invalidate();
			}
		}

		protected override void OnMouseDown(MouseEventArgs e)
		{
			base.OnMouseDown(e);
			_cursor = e.Location;
			if (e.Button == MouseButtons.Right)
			{
				if (_textBox != null)
				{
					CommitTextBox();
				}
				else if (_state == State.Selected)
				{
					if (_tool != AnnotationTool.None)
					{
						_tool = AnnotationTool.None;
						SyncToolbars();
						return;
					}
					_state = State.Hovering;
					_sel = Rectangle.Empty;
					_selectedWindowHandle = IntPtr.Zero;
					_selectedWindowTitle = string.Empty;
					_history.Clear();
					_redo.Clear();
					_draft = null;
					_toolbar.Visible = false;
					_subBar.Visible = false;
					Cursor = Cursors.Cross;
					UpdateHoveredWindow();
					Invalidate();
				}
				else
				{
					CancelClose();
				}
			}
			else
			{
				if (e.Button != MouseButtons.Left)
				{
					return;
				}
				if (_state == State.Hovering)
				{
					UpdateModeBarGeometry();
					if (!_modeBarRect.IsEmpty && _modeBarRect.Contains(e.Location))
					{
						if (_modeSnapBtnRect.Contains(e.Location))
						{
							ToggleRecordMode(false);
						}
						else if (_modeRecBtnRect.Contains(e.Location))
						{
							ToggleRecordMode(true);
						}
						return;
					}
					_mouseDown = true;
					_dragStart = e.Location;
				}
				else
				{
					if (_state != State.Selected)
					{
						return;
					}
					if (_textBox != null)
					{
						CommitTextBox();
					}
					if (_tool != AnnotationTool.None && _sel.Contains(e.Location))
					{
						if (_tool == AnnotationTool.Text)
						{
							BeginText(e.Location);
							return;
						}
						_drawingAnn = true;
						_dragStart = e.Location;
						_draftPts.Clear();
						_draftPts.Add(new PointF(e.X, e.Y));
						UpdateDraft(e.Location);
						Invalidate();
						return;
					}
					ResizeHandle resizeHandle = GeometryHelper.HitTestHandle(_sel, e.Location, 7);
					if (resizeHandle != ResizeHandle.None)
					{
						_mouseDown = true;
						_activeHandle = resizeHandle;
						_dragStart = e.Location;
						_initSelOnDrag = _sel;
						_toolbar.Visible = false;
						_subBar.Visible = false;
					}
				}
			}
		}

		protected override void OnMouseMove(MouseEventArgs e)
		{
			base.OnMouseMove(e);
			_cursor = e.Location;
			if (_state == State.Hovering)
			{
				if (_mouseDown)
				{
					if (Math.Abs(e.X - _dragStart.X) > 3 || Math.Abs(e.Y - _dragStart.Y) > 3)
					{
						_state = State.Selecting;
						_selectedWindowHandle = IntPtr.Zero;
						_selectedWindowTitle = string.Empty;
						_sel = GeometryHelper.NormalizeRect(_dragStart, e.Location);
						Cursor = Cursors.Cross;
					}
				}
				else
				{
					UpdateModeBarGeometry();
					int prevHover = _modeBarHovered;
					if (!_modeBarRect.IsEmpty && _modeBarRect.Contains(e.Location))
					{
						_modeBarHovered = _modeSnapBtnRect.Contains(e.Location) ? 1 : (_modeRecBtnRect.Contains(e.Location) ? 2 : 0);
						Cursor = Cursors.Hand;
					}
					else
					{
						_modeBarHovered = 0;
						Cursor = Cursors.Cross;
						UpdateHoveredWindow();
					}
					if (prevHover != _modeBarHovered)
					{
						Invalidate();
						return;
					}
				}
				Invalidate();
			}
			else if (_state == State.Selecting && _mouseDown)
			{
				_sel = GeometryHelper.ClampRect(GeometryHelper.NormalizeRect(_dragStart, e.Location), _localBounds);
				Invalidate();
			}
			else
			{
				if (_state != State.Selected)
				{
					return;
				}
				if (_drawingAnn)
				{
					Point cur = new Point(MathUtil.Clamp(e.X, _sel.Left, _sel.Right), MathUtil.Clamp(e.Y, _sel.Top, _sel.Bottom));
					UpdateDraft(cur);
					Invalidate();
					return;
				}
				if (_mouseDown && _activeHandle != ResizeHandle.None)
				{
					_sel = GeometryHelper.ApplyResize(_initSelOnDrag, _activeHandle, e.X - _dragStart.X, e.Y - _dragStart.Y, _localBounds);
					_selectedWindowHandle = IntPtr.Zero;
					_selectedWindowTitle = string.Empty;
					Invalidate();
					return;
				}
				if (_tool != AnnotationTool.None && _sel.Contains(e.Location))
				{
					Cursor = ((_tool == AnnotationTool.Text) ? Cursors.IBeam : Cursors.Cross);
					return;
				}
				switch (GeometryHelper.HitTestHandle(_sel, e.Location, 7))
				{
				case ResizeHandle.TopLeft:
				case ResizeHandle.BottomRight:
					Cursor = Cursors.SizeNWSE;
					break;
				case ResizeHandle.TopRight:
				case ResizeHandle.BottomLeft:
					Cursor = Cursors.SizeNESW;
					break;
				case ResizeHandle.Top:
				case ResizeHandle.Bottom:
					Cursor = Cursors.SizeNS;
					break;
				case ResizeHandle.Right:
				case ResizeHandle.Left:
					Cursor = Cursors.SizeWE;
					break;
				case ResizeHandle.Move:
					Cursor = Cursors.SizeAll;
					break;
				default:
					Cursor = Cursors.Default;
					break;
				}
			}
		}

		protected override void OnMouseUp(MouseEventArgs e)
		{
			base.OnMouseUp(e);
			if (e.Button != MouseButtons.Left)
			{
				return;
			}
			if (_state == State.Hovering && _mouseDown)
			{
				_mouseDown = false;
				if (_hoveredWin.Width >= 8 && _hoveredWin.Height >= 8)
				{
					_sel = _hoveredWin;
					_selectedWindowHandle = (_hoveredTarget != null) ? _hoveredTarget.Handle : IntPtr.Zero;
					_selectedWindowTitle = (_hoveredTarget != null) ? (_hoveredTarget.Title ?? string.Empty) : string.Empty;
					if (_directTranslateMode)
					{
						Finish(CaptureOutcome.TranslateRegion);
						return;
					}
					if (_recordMode)
					{
						FinishRecord();
						return;
					}
					_state = State.Selected;
					SyncToolbars();
				}
			}
			else if (_state == State.Selecting && _mouseDown)
			{
				_mouseDown = false;
				if (_sel.Width >= 6 && _sel.Height >= 6)
				{
					_selectedWindowHandle = IntPtr.Zero;
					_selectedWindowTitle = string.Empty;
					if (_directTranslateMode)
					{
						Finish(CaptureOutcome.TranslateRegion);
						return;
					}
					if (_recordMode)
					{
						FinishRecord();
						return;
					}
					_state = State.Selected;
					SyncToolbars();
					return;
				}
				_state = State.Hovering;
				_sel = Rectangle.Empty;
				_selectedWindowHandle = IntPtr.Zero;
				_selectedWindowTitle = string.Empty;
				UpdateHoveredWindow();
				Invalidate();
			}
			else
			{
				if (_state != State.Selected)
				{
					return;
				}
				if (_drawingAnn)
				{
					_drawingAnn = false;
					if (_draft != null)
					{
						_history.Add(_draft);
						_redo.Clear();
						_draft = null;
						_draftPts.Clear();
						SyncToolbars();
					}
				}
				else if (_mouseDown)
				{
					_mouseDown = false;
					_activeHandle = ResizeHandle.None;
					SyncToolbars();
				}
			}
		}

		protected override void OnMouseDoubleClick(MouseEventArgs e)
		{
			base.OnMouseDoubleClick(e);
			if (e.Button == MouseButtons.Left && _state == State.Selected && _tool == AnnotationTool.None && _sel.Contains(e.Location))
			{
				Finish(CaptureOutcome.CopiedToClipboard);
			}
		}

		private void UpdateDraft(Point cur)
		{
			float strokeWidth = StrokeWidths[_sizePreset];
			if (_tool == AnnotationTool.Rectangle || _tool == AnnotationTool.Ellipse)
			{
				_draft = new AnnotationItem
				{
					Tool = _tool,
					Bounds = GeometryHelper.NormalizeRect(_dragStart, cur),
					Color = _color,
					StrokeWidth = strokeWidth
				};
			}
			else if (_tool == AnnotationTool.Arrow)
			{
				_draft = new AnnotationItem
				{
					Tool = _tool,
					Start = new PointF(_dragStart.X, _dragStart.Y),
					End = new PointF(cur.X, cur.Y),
					Color = _color,
					StrokeWidth = strokeWidth
				};
			}
			else if (_tool == AnnotationTool.Brush || _tool == AnnotationTool.Mosaic)
			{
				if (_draftPts.Count == 0 || Math.Abs(_draftPts[_draftPts.Count - 1].X - (float)cur.X) >= 1.8f || Math.Abs(_draftPts[_draftPts.Count - 1].Y - (float)cur.Y) >= 1.8f)
				{
					_draftPts.Add(new PointF(cur.X, cur.Y));
				}
				_draft = new AnnotationItem
				{
					Tool = _tool,
					Points = _draftPts.ToArray(),
					Color = _color,
					StrokeWidth = strokeWidth,
					BrushRadius = MosaicRadii[_sizePreset],
					BlockSize = MosaicBlocks[_sizePreset]
				};
			}
		}

		protected override void OnKeyDown(KeyEventArgs e)
		{
			base.OnKeyDown(e);
			if (_textBox != null && _textBox.Focused)
			{
				return;
			}
			if (e.KeyCode == Keys.Escape)
			{
				e.Handled = true;
				CancelClose();
				return;
			}
			if (e.Control && e.KeyCode == Keys.A)
			{
				e.Handled = true;
				_sel = GetScreenAt(_cursor);
				_selectedWindowHandle = IntPtr.Zero;
				_selectedWindowTitle = string.Empty;
				if (_directTranslateMode)
				{
					Finish(CaptureOutcome.TranslateRegion);
					return;
				}
				if (_recordMode)
				{
					FinishRecord();
					return;
				}
				_state = State.Selected;
				SyncToolbars();
				return;
			}
			if (_state == State.Hovering && !e.Control && !e.Alt && e.KeyCode == Keys.R && !_directTranslateMode)
			{
				e.Handled = true;
				ToggleRecordMode(!_recordMode);
				return;
			}
			if (_state == State.Hovering || _state == State.Selecting)
			{
				if (e.KeyCode == Keys.ShiftKey)
				{
					_useHex = !_useHex;
					Invalidate();
					return;
				}
				if (e.KeyCode == Keys.C && !e.Control)
				{
					e.Handled = true;
					Color color = SamplePixel(_cursor.X, _cursor.Y);
					string text = (_useHex ? string.Format("#{0:X2}{1:X2}{2:X2}", color.R, color.G, color.B) : string.Format("RGB({0}, {1}, {2})", color.R, color.G, color.B));
					ClipboardService.CopyText(text);
					_banner = "已复制颜色 " + text;
					_bannerUntil = DateTime.UtcNow.AddSeconds(1.4);
					Invalidate();
					return;
				}
				if (e.KeyCode == Keys.Up || e.KeyCode == Keys.Down || e.KeyCode == Keys.Left || e.KeyCode == Keys.Right)
				{
					e.Handled = true;
					NativeMethods.POINT lpPoint;
					if (NativeMethods.GetCursorPos(out lpPoint))
					{
						int num = ((e.KeyCode == Keys.Left) ? (-1) : ((e.KeyCode == Keys.Right) ? 1 : 0));
						int num2 = ((e.KeyCode == Keys.Up) ? (-1) : ((e.KeyCode == Keys.Down) ? 1 : 0));
						NativeMethods.SetCursorPos(lpPoint.X + num, lpPoint.Y + num2);
					}
					return;
				}
			}
			if (_state != State.Selected)
			{
				return;
			}
			if (e.KeyCode == Keys.Return || (e.Control && e.KeyCode == Keys.C))
			{
				e.Handled = true;
				Finish(CaptureOutcome.CopiedToClipboard);
			}
			else if (e.Control && e.KeyCode == Keys.S)
			{
				e.Handled = true;
				FinishAsSave();
			}
			else if (e.Control && e.KeyCode == Keys.P)
			{
				e.Handled = true;
				Finish(CaptureOutcome.PinnedToScreen);
			}
			else if (e.Control && e.KeyCode == Keys.T)
			{
				e.Handled = true;
				Finish(CaptureOutcome.TranslateRegion);
			}
			else if (e.Control && e.KeyCode == Keys.R)
			{
				e.Handled = true;
				FinishRecord();
			}
			else if (e.Control && e.KeyCode == Keys.Z)
			{
				e.Handled = true;
				if (e.Shift)
				{
					Redo();
				}
				else
				{
					Undo();
				}
			}
			else if (e.Control && e.KeyCode == Keys.Y)
			{
				e.Handled = true;
				Redo();
			}
			else if (!e.Control && !e.Alt)
			{
				switch (e.KeyCode)
				{
				case Keys.D1:
					SelectTool(AnnotationTool.Rectangle);
					break;
				case Keys.D2:
					SelectTool(AnnotationTool.Ellipse);
					break;
				case Keys.D3:
					SelectTool(AnnotationTool.Arrow);
					break;
				case Keys.D4:
					SelectTool(AnnotationTool.Brush);
					break;
				case Keys.D5:
					SelectTool(AnnotationTool.Mosaic);
					break;
				case Keys.D6:
					SelectTool(AnnotationTool.Text);
					break;
				}
			}
		}

		private Color SamplePixel(int x, int y)
		{
			return _snap.FullBitmap.GetPixel(MathUtil.Clamp(x, 0, _snap.FullBitmap.Width - 1), MathUtil.Clamp(y, 0, _snap.FullBitmap.Height - 1));
		}

		protected override void OnPaint(PaintEventArgs e)
		{
			Graphics graphics = e.Graphics;
			graphics.DrawImageUnscaled(_dimmed, 0, 0);
			Rectangle rectangle = ((_state == State.Hovering) ? _hoveredWin : _sel);
			if (rectangle.Width > 0 && rectangle.Height > 0)
			{
				graphics.DrawImage(_snap.FullBitmap, rectangle, rectangle, GraphicsUnit.Pixel);
				if (_state == State.Selected)
				{
					AnnotationRenderer.RenderAll(graphics, _history, _mosaic, rectangle, 0, 0);
					if (_draft != null)
					{
						AnnotationRenderer.RenderAll(graphics, new AnnotationItem[1] { _draft }, _mosaic, rectangle, 0, 0);
					}
				}
				Color accent = _directTranslateMode ? TranslateBlue : (_recordMode ? RecordRed : WeChatGreen);
				using (Pen pen = new Pen(accent, (_state == State.Hovering) ? 2.5f : 2f))
				{
					graphics.DrawRectangle(pen, rectangle.X, rectangle.Y, rectangle.Width - 1, rectangle.Height - 1);
				}
				if (_state == State.Selected)
				{
					using (Pen pen2 = new Pen(accent, 1.5f))
					{
						Rectangle[] handleRects = GeometryHelper.GetHandleRects(rectangle, 7);
						foreach (Rectangle rect in handleRects)
						{
							graphics.FillRectangle(Brushes.White, rect);
							graphics.DrawRectangle(pen2, rect);
						}
					}
				}
				DrawSizeBadge(graphics, rectangle);
			}
			UpdateModeBarGeometry();
			bool cursorOnModeBar = !_modeBarRect.IsEmpty && _modeBarRect.Contains(_cursor);
			if ((_state == State.Hovering && !cursorOnModeBar) || _state == State.Selecting || (_state == State.Selected && _mouseDown && _activeHandle != ResizeHandle.None && _activeHandle != ResizeHandle.Move))
			{
				DrawMagnifier(graphics);
			}
			if (!_directTranslateMode && _state == State.Hovering && !_modeBarRect.IsEmpty)
			{
				DrawModeSwitchBar(graphics);
			}
			if (_directTranslateMode && _banner == null)
			{
				Rectangle screenAtT = GetScreenAt(_cursor);
				string tipText = "截图翻译 · 框选或单击窗口即可原位覆盖翻译 (Esc 取消)";
				using (Font tFont = new Font("Microsoft YaHei UI", 13f, FontStyle.Bold, GraphicsUnit.Pixel))
				{
					SizeF tSize = graphics.MeasureString(tipText, tFont);
					RectangleF tRect = new RectangleF((float)screenAtT.Left + ((float)screenAtT.Width - tSize.Width - 28f) / 2f, screenAtT.Top + 22, tSize.Width + 28f, 34f);
					graphics.SmoothingMode = SmoothingMode.AntiAlias;
					using (GraphicsPath tPath = AppIconFactory.CreateRoundedRect(tRect, 6f))
					using (SolidBrush tBrush = new SolidBrush(Color.FromArgb(225, 22, 119, 255)))
					{
						graphics.FillPath(tBrush, tPath);
					}
					using (StringFormat tsf = new StringFormat())
					{
						tsf.Alignment = StringAlignment.Center;
						tsf.LineAlignment = StringAlignment.Center;
						graphics.DrawString(tipText, tFont, Brushes.White, tRect, tsf);
					}
				}
			}
			if (_banner == null || !(DateTime.UtcNow < _bannerUntil))
			{
				return;
			}
			Rectangle screenAt = GetScreenAt(_cursor);
			using (Font font = new Font("Microsoft YaHei UI", 13f, FontStyle.Bold, GraphicsUnit.Pixel))
			{
				SizeF sizeF = graphics.MeasureString(_banner, font);
				RectangleF rectangleF = new RectangleF((float)screenAt.Left + ((float)screenAt.Width - sizeF.Width - 28f) / 2f, screenAt.Top + 28, sizeF.Width + 28f, 34f);
				graphics.SmoothingMode = SmoothingMode.AntiAlias;
				using (GraphicsPath path = AppIconFactory.CreateRoundedRect(rectangleF, 6f))
				{
					using (SolidBrush brush = new SolidBrush(Color.FromArgb(225, 7, 193, 96)))
					{
						graphics.FillPath(brush, path);
					}
				}
				using (StringFormat stringFormat = new StringFormat())
				{
					stringFormat.Alignment = StringAlignment.Center;
					stringFormat.LineAlignment = StringAlignment.Center;
					graphics.DrawString(_banner, font, Brushes.White, rectangleF, stringFormat);
				}
			}
		}

		private void DrawModeSwitchBar(Graphics g)
		{
			GraphicsState state = g.Save();
			try
			{
				g.SmoothingMode = SmoothingMode.HighQuality;
				g.PixelOffsetMode = PixelOffsetMode.HighQuality;
				g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

				RectangleF outer = new RectangleF(_modeBarRect.X, _modeBarRect.Y, _modeBarRect.Width, _modeBarRect.Height);
				using (GraphicsPath barPath = AppIconFactory.CreateRoundedRect(outer, 18f))
				using (SolidBrush barBg = new SolidBrush(Color.FromArgb(228, 28, 32, 38)))
				using (Pen barBorder = new Pen(Color.FromArgb(90, 255, 255, 255), 1f))
				{
					g.FillPath(barBg, barPath);
					g.DrawPath(barBorder, barPath);
				}

				// Snap button
				bool snapActive = !_recordMode;
				if (snapActive || _modeBarHovered == 1)
				{
					Color bg = snapActive ? WeChatGreen : Color.FromArgb(65, 255, 255, 255);
					using (GraphicsPath sp = AppIconFactory.CreateRoundedRect(_modeSnapBtnRect, 14f))
					using (SolidBrush sb = new SolidBrush(bg))
					{
						g.FillPath(sb, sp);
					}
				}

				// Record button
				bool recActive = _recordMode;
				if (recActive || _modeBarHovered == 2)
				{
					Color bg = recActive ? RecordRed : Color.FromArgb(72, 239, 68, 68);
					using (GraphicsPath rp = AppIconFactory.CreateRoundedRect(_modeRecBtnRect, 14f))
					using (SolidBrush rb = new SolidBrush(bg))
					{
						g.FillPath(rb, rp);
					}
				}

				using (Font font = new Font("Microsoft YaHei UI", 12.5f, FontStyle.Bold, GraphicsUnit.Pixel))
				using (StringFormat sf = new StringFormat())
				{
					sf.Alignment = StringAlignment.Center;
					sf.LineAlignment = StringAlignment.Center;

					using (SolidBrush snapTextBrush = new SolidBrush(snapActive ? Color.White : Color.FromArgb(215, 222, 230)))
					{
						g.DrawString("截图", font, snapTextBrush, _modeSnapBtnRect, sf);
					}

					// Red dot + 录屏 text
					float dotD = 8f;
					float dotX = _modeRecBtnRect.X + 16f;
					float dotY = _modeRecBtnRect.Y + (_modeRecBtnRect.Height - dotD) * 0.5f;
					using (SolidBrush dotBrush = new SolidBrush(recActive ? Color.White : RecordRed))
					{
						g.FillEllipse(dotBrush, dotX, dotY, dotD, dotD);
					}
					RectangleF recTextRect = new RectangleF(_modeRecBtnRect.X + 24f, _modeRecBtnRect.Y, _modeRecBtnRect.Width - 28f, _modeRecBtnRect.Height);
					using (SolidBrush recTextBrush = new SolidBrush(recActive ? Color.White : Color.FromArgb(235, 238, 242)))
					{
						g.DrawString("录屏 (R)", font, recTextBrush, recTextRect, sf);
					}
				}

				// Subtle helper hint under mode bar when in record mode
				if (_recordMode)
				{
					string hint = "录屏模式 · 单击任意窗口/页面，或拖拽框选区域即可开始录屏 (Esc 取消)";
					using (Font hf = new Font("Microsoft YaHei UI", 11.5f, FontStyle.Regular, GraphicsUnit.Pixel))
					{
						SizeF hs = g.MeasureString(hint, hf);
						RectangleF hRect = new RectangleF(
							_modeBarRect.X + (_modeBarRect.Width - hs.Width - 20f) * 0.5f,
							_modeBarRect.Bottom + 8f,
							hs.Width + 20f,
							26f);
						using (GraphicsPath hp = AppIconFactory.CreateRoundedRect(hRect, 13f))
						using (SolidBrush hb = new SolidBrush(Color.FromArgb(205, 28, 32, 38)))
						{
							g.FillPath(hb, hp);
						}
						using (StringFormat sf2 = new StringFormat())
						{
							sf2.Alignment = StringAlignment.Center;
							sf2.LineAlignment = StringAlignment.Center;
							g.DrawString(hint, hf, Brushes.White, hRect, sf2);
						}
					}
				}
			}
			finally
			{
				g.Restore(state);
			}
		}

		private void DrawSizeBadge(Graphics g, Rectangle r)
		{
			string s = r.Width + " × " + r.Height;
			using (Font font = new Font("Microsoft YaHei UI", 12f, FontStyle.Regular, GraphicsUnit.Pixel))
			{
				int num = (int)Math.Ceiling(g.MeasureString(s, font).Width) + 14;
				int num2 = 24;
				Rectangle screenAt = GetScreenAt(new Point(r.Left + 2, r.Top + 2));
				int value = r.Left;
				int num3 = r.Top - num2 - 6;
				if (num3 < screenAt.Top + 4)
				{
					num3 = r.Top + 6;
					value = r.Left + 6;
				}
				value = MathUtil.Clamp(value, screenAt.Left + 4, Math.Max(screenAt.Left + 4, screenAt.Right - num - 4));
				RectangleF rectangleF = new RectangleF(value, num3, num, num2);
				g.SmoothingMode = SmoothingMode.AntiAlias;
				using (GraphicsPath path = AppIconFactory.CreateRoundedRect(rectangleF, 4f))
				{
					using (SolidBrush brush = new SolidBrush(Color.FromArgb(200, 24, 26, 30)))
					{
						g.FillPath(brush, path);
					}
				}
				g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
				using (StringFormat stringFormat = new StringFormat())
				{
					stringFormat.Alignment = StringAlignment.Center;
					stringFormat.LineAlignment = StringAlignment.Center;
					g.DrawString(s, font, Brushes.White, rectangleF, stringFormat);
				}
			}
		}

		private void DrawMagnifier(Graphics g)
		{
			Rectangle screenAt = GetScreenAt(_cursor);
			Point point = GeometryHelper.ComputeMagnifierPosition(_cursor, new Size(152, 162), screenAt, 22);
			Rectangle rect = new Rectangle(point.X, point.Y, 152, 162);
			Rectangle clip = new Rectangle(point.X + 1, point.Y + 1, 150, 104);
			using (SolidBrush brush = new SolidBrush(Color.FromArgb(235, 24, 26, 30)))
			{
				using (Pen pen = new Pen(Color.FromArgb(200, 220, 225, 230), 1f))
				{
					g.FillRectangle(brush, rect);
					g.DrawRectangle(pen, rect);
				}
			}
			int num = _cursor.X - 9;
			int num2 = _cursor.Y - 6;
			GraphicsState gstate = g.Save();
			try
			{
				g.SetClip(clip);
				g.Clear(Color.Black);
				g.InterpolationMode = InterpolationMode.NearestNeighbor;
				g.PixelOffsetMode = PixelOffsetMode.Half;
				int num3 = Math.Max(0, num);
				int num4 = Math.Max(0, num2);
				int num5 = Math.Min(_snap.FullBitmap.Width, num + 19);
				int num6 = Math.Min(_snap.FullBitmap.Height, num2 + 13);
				if (num5 > num3 && num6 > num4)
				{
					float num7 = (float)clip.Width / 19f;
					float num8 = (float)clip.Height / 13f;
					g.DrawImage(destRect: new RectangleF((float)clip.X + (float)(num3 - num) * num7, (float)clip.Y + (float)(num4 - num2) * num8, (float)(num5 - num3) * num7, (float)(num6 - num4) * num8), image: _snap.FullBitmap, srcRect: new RectangleF(num3, num4, num5 - num3, num6 - num4), srcUnit: GraphicsUnit.Pixel);
				}
				float num9 = (float)clip.X + (float)clip.Width / 2f;
				float num10 = (float)clip.Y + (float)clip.Height / 2f;
				float num11 = (float)clip.Width / 19f;
				float num12 = (float)clip.Height / 13f;
				using (Pen pen2 = new Pen(Color.FromArgb(215, 7, 193, 96), 1.5f))
				{
					g.DrawLine(pen2, clip.Left, num10, num9 - num11 / 2f, num10);
					g.DrawLine(pen2, num9 + num11 / 2f, num10, clip.Right, num10);
					g.DrawLine(pen2, num9, clip.Top, num9, num10 - num12 / 2f);
					g.DrawLine(pen2, num9, num10 + num12 / 2f, num9, clip.Bottom);
				}
				g.DrawRectangle(Pens.White, num9 - num11 / 2f, num10 - num12 / 2f, num11, num12);
			}
			finally
			{
				g.Restore(gstate);
			}
			Color color = SamplePixel(_cursor.X, _cursor.Y);
			int num13 = clip.Bottom + 4;
			g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
			using (Font font = new Font("Consolas", 11f, FontStyle.Regular, GraphicsUnit.Pixel))
			{
				using (Font font2 = new Font("Microsoft YaHei UI", 10f, FontStyle.Regular, GraphicsUnit.Pixel))
				{
					string s = ((_state == State.Selecting && _sel.Width > 0) ? string.Format("大小: {0} × {1}", _sel.Width, _sel.Height) : string.Format("坐标: ({0}, {1})", _cursor.X, _cursor.Y));
					g.DrawString(s, font2, Brushes.White, point.X + 8, num13);
					int num14 = num13 + 18;
					using (SolidBrush brush2 = new SolidBrush(color))
					{
						g.FillRectangle(brush2, point.X + 8, num14 + 1, 11, 11);
					}
					g.DrawRectangle(Pens.White, point.X + 8, num14 + 1, 11, 11);
					string s2 = (_useHex ? string.Format("#{0:X2}{1:X2}{2:X2}", color.R, color.G, color.B) : string.Format("RGB({0}, {1}, {2})", color.R, color.G, color.B));
					g.DrawString(s2, font, Brushes.White, point.X + 24, num14);
					using (SolidBrush brush3 = new SolidBrush(Color.FromArgb(175, 200, 206, 214)))
					{
						g.DrawString("C复制色值 · Shift切换", font2, brush3, point.X + 8, num13 + 36);
					}
				}
			}
		}

		protected override void Dispose(bool disposing)
		{
			if (disposing)
			{
				_dimmed.Dispose();
				_mosaic.Dispose();
				_toolbar.Dispose();
				_subBar.Dispose();
				if (_textBox != null)
				{
					_textBox.Dispose();
				}
			}
			base.Dispose(disposing);
		}
	}
}
