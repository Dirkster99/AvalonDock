using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using AvalonDock.Layout;

namespace AvalonDock.Controls
{
	/// <summary>
	/// Represents the layout auto hide window control.
	/// </summary>
	[System.Diagnostics.CodeAnalysis.SuppressMessage("Maintainability", "CA1506:Avoid excessive class coupling", Justification = "The control hosts the flyout and its platform-specific hooks; splitting it is tracked separately.")]
	public class LayoutAutoHideWindowControl : HwndHost, ILayoutControl
	{
		/// <summary>
		/// The internal host.
		/// </summary>
		internal LayoutAnchorableControl _internalHost = null;

		private LayoutAnchorControl _anchor;
		private LayoutAnchorable _model;
		private HwndSource _internalHwndSource = null;
		private IntPtr parentWindowHandle;
		private readonly ContentPresenter _internalHostPresenter = new ContentPresenter();
		private Grid _internalGrid = null;
		private AnchorSide _side;
		private LayoutGridResizerControl _resizer = null;
		private DockingManager _manager;
		private Border _resizerGhost = null;
		private Window _resizerWindowHost = null;
		private Vector _initialStartPoint;
		private List<FrameworkElement> _sizeChangedListeningControls;
		private SizeChangedEventHandler _sizeChangedHandler;

		static LayoutAutoHideWindowControl()
		{
			DefaultStyleKeyProperty.OverrideMetadata(typeof(LayoutAutoHideWindowControl), new FrameworkPropertyMetadata(typeof(LayoutAutoHideWindowControl)));
			FocusableProperty.OverrideMetadata(typeof(LayoutAutoHideWindowControl), new FrameworkPropertyMetadata(true));
			Control.IsTabStopProperty.OverrideMetadata(typeof(LayoutAutoHideWindowControl), new FrameworkPropertyMetadata(true));
			VisibilityProperty.OverrideMetadata(typeof(LayoutAutoHideWindowControl), new FrameworkPropertyMetadata(Visibility.Hidden));
		}

		/// <summary>
		/// Initializes a new instance of the <see cref="LayoutAutoHideWindowControl"/> class.
		/// </summary>
		internal LayoutAutoHideWindowControl()
		{
			_sizeChangedHandler = ViewboxZoomChanged;

			// A portable visual-only HwndHost does not call BuildWindowCore.  It must
			// therefore own its presenter before HwndHost attaches it to the portable
			// presentation source.
			if (HostsContentAsVisualChild)
			{
				AutomationProperties.SetName(_internalHostPresenter, "InternalWindowHost");
				AddVisualChild(_internalHostPresenter);
				AddLogicalChild(_internalHostPresenter);
				_presenterIsVisualChild = true;
			}
		}

		/// <summary>
		/// <see cref="AnchorableStyle"/> dependency property.
		/// </summary>
		public static readonly DependencyProperty AnchorableStyleProperty = DependencyProperty.Register(nameof(AnchorableStyle), typeof(Style), typeof(LayoutAutoHideWindowControl),
				new FrameworkPropertyMetadata(null));

		/// <summary>
		/// Gets or sets the anchorable style.
		/// </summary>
		[Bindable(true)]
		[Description("Gets/sets the style to apply to the LayoutAnchorableControl hosted in this auto hide window.")]
		[Category("Style")]
		public Style AnchorableStyle
		{
			get => (Style)GetValue(AnchorableStyleProperty);
			set => SetValue(AnchorableStyleProperty, value);
		}

		/// <summary>
		/// <see cref="AnchorableGridStyle"/> dependency property.
		/// </summary>
		public static readonly DependencyProperty AnchorableGridStyleProperty = DependencyProperty.Register(nameof(AnchorableGridStyle), typeof(Style), typeof(LayoutAutoHideWindowControl),
				new FrameworkPropertyMetadata(null));

		/// <summary>
		/// Gets or sets the anchorable grid style.
		/// </summary>
		[Bindable(true)]
		[Description("Gets/sets the style to apply to the parent Grid of the LayoutAnchorableControl hosted in this auto hide window.")]
		[Category("Style")]
		public Style AnchorableGridStyle
		{
			get => (Style)GetValue(AnchorableGridStyleProperty);
			set => SetValue(AnchorableGridStyleProperty, value);
		}

		/// <summary>
		/// <see cref="Background"/> dependency property.
		/// </summary>
		public static readonly DependencyProperty BackgroundProperty = DependencyProperty.Register(nameof(Background), typeof(Brush), typeof(LayoutAutoHideWindowControl),
				new FrameworkPropertyMetadata(null));

		/// <summary>
		/// Gets or sets the background.
		/// </summary>
		[Bindable(true)]
		[Description("Gets/sets the background brush of the autohide childwindow.")]
		[Category("Other")]
		public Brush Background
		{
			get => (Brush)GetValue(BackgroundProperty);
			set => SetValue(BackgroundProperty, value);
		}

		/// <summary>
		/// Gets the model.
		/// </summary>
		public ILayoutElement Model => _model;

		/// <summary>
		/// Gets a value indicating whether this instance is resizing.
		/// </summary>
		internal bool IsResizing { get; private set; }

		/// <summary>
		/// Gets a value indicating whether on portable backends (LibreWPF) a Win32 child window does not compose into the rendering
		/// surface, so the flyout hosted in <see cref="_internalHwndSource"/> renders nothing at all.
		/// There the content is added as an ordinary WPF visual child of this element instead, which
		/// draws in place inside the docking manager's PART_AutoHideArea.
		/// <para>
		/// Deliberately NOT applied on Windows: hosting the flyout in a native child window is an
		/// airspace workaround. Native content elsewhere in the manager (WindowsFormsHost, HwndHost,
		/// browser hosts) always renders above WPF content, so a pure-WPF flyout would be drawn behind
		/// it. That trade-off does not exist on portable backends, where such native content cannot
		/// render at all.
		/// </para>
		/// </summary>
		private static bool HostsContentAsVisualChild { get; } = !RuntimeInformation.IsOSPlatform(OSPlatform.Windows);

		private bool _presenterIsVisualChild;

#if LIBREWPF
		/// <summary>
		/// Uses the derived control's ordinary visual tree for a portable presentation source.
		/// Native Windows presentation sources continue to use the child HWND path below.
		/// </summary>
		/// <remarks>
		/// <c>HwndHost.UsesPortableVisualHosting</c> exists only in LibreWPF. A Windows host compiles
		/// against real WPF, where there is nothing to override (CS0115), and defines no LIBREWPF.
		/// </remarks>
		protected override bool UsesPortableVisualHosting => HostsContentAsVisualChild;
#endif

		/// <summary>
		/// Shows the control.
		/// </summary>
		/// <param name="anchor">The anchor.</param>
		internal void Show(LayoutAnchorControl anchor)
		{
			if (_model != null) throw new InvalidOperationException();

			// The anchorable can be selected while the layout is being restructured and its
			// parent chain is not (or no longer) attached to an anchor side; showing the
			// flyout is not possible then.
			var anchorSide = anchor.Model?.Parent?.Parent as LayoutAnchorSide;
			var manager = anchor.Model?.Root?.Manager;
			if (anchorSide == null || manager == null)
				return;

			_anchor = anchor;
			_model = anchor.Model as LayoutAnchorable;
			_side = anchorSide.Side;
			_manager = manager;
			CreateInternalGrid();
			_model.PropertyChanged += _model_PropertyChanged;
			SetLayoutTransform();
			StartListeningToViewboxZoomChange();
			Visibility = Visibility.Visible;
			InvalidateMeasure();
			UpdateWindowPos();
			if (_internalHwndSource != null)
				Win32Helper.BringWindowToTop(_internalHwndSource.Handle);
		}

		/// <summary>
		/// Hides the control.
		/// </summary>
		internal void Hide()
		{
			StopListeningToViewboxZoomChange();

			if (_model == null) return;
			_model.PropertyChanged -= _model_PropertyChanged;
			RemoveInternalGrid();
			_anchor = null;
			_model = null;
			_manager = null;
			Visibility = Visibility.Hidden;
		}

		/// <summary>
		/// Gets a value indicating whether this instance is win32 mouse over.
		/// </summary>
		internal bool IsWin32MouseOver
		{
			get
			{
				Point mouse;
				if (HostsContentAsVisualChild)
				{
					// Win32Helper.GetCursorPos resolves through the platform shim off Windows, which
					// does not track the real pointer. Use the platform cursor service, which reads
					// the pointer from the windowing system itself.
					mouse = AvalonDock.Platform.PlatformHelper.GetCursorPosition();
				}
				else
				{
					var ptMouse = new Win32Helper.Win32Point();
					if (!Win32Helper.GetCursorPos(ref ptMouse)) return false;
					mouse = new Point(ptMouse.X, ptMouse.Y);
				}

				// Both cursor sources above report DEVICE pixels (GetCursorPos on Windows, the X server
				// on portable), while GetScreenArea is in DIP - PointToScreenDPI divides by the DPI
				// scale. Convert before comparing, or the test is wrong on any display that is not at
				// 100%. This was harmless while the portable backend always reported a scale of 1.0.
				// PointToScreen (used by GetScreenArea) throws when the control isn't attached to a
				// window, so check that it still is.
				if (PresentationSource.FromVisual(this) != null)
				{
					var rectWindow = this.GetScreenArea();
					if (rectWindow.Contains(this.TransformToDeviceDPI(mouse))) return true;
				}

				var manager = Model?.Root.Manager;
				var anchor = manager?.FindVisualChildren<LayoutAnchorControl>().Where(c => c.Model == Model).FirstOrDefault();

				return anchor != null && anchor.IsMouseOver;
				// location = anchor.PointToScreenDPI(new Point());
			}
		}

		/// <inheritdoc/>
		protected override HandleRef BuildWindowCore(HandleRef hwndParent)
		{
			parentWindowHandle = hwndParent.Handle;
			_internalHwndSource = new HwndSource(new HwndSourceParameters
			{
				ParentWindow = hwndParent.Handle,
				WindowStyle = Win32Helper.WS_CHILD | Win32Helper.WS_VISIBLE | Win32Helper.WS_CLIPSIBLINGS | Win32Helper.WS_CLIPCHILDREN,
				Width = 0,
				Height = 0,
			});
			AutomationProperties.SetName(_internalHostPresenter, "InternalWindowHost");

			_internalHwndSource.RootVisual = _internalHostPresenter;

			AddLogicalChild(_internalHostPresenter);
			Win32Helper.BringWindowToTop(_internalHwndSource.Handle);
			return new HandleRef(this, _internalHwndSource.Handle);
		}

		/// <inheritdoc/>
		protected override void DestroyWindowCore(HandleRef hwnd)
		{
			if (_internalHwndSource == null) return;
			_internalHwndSource.Dispose();
			_internalHwndSource = null;
		}

		/// <inheritdoc/>
		protected override int VisualChildrenCount => _presenterIsVisualChild ? 1 : base.VisualChildrenCount;

		/// <inheritdoc/>
		protected override Visual GetVisualChild(int index)
			=> _presenterIsVisualChild && index == 0 ? _internalHostPresenter : base.GetVisualChild(index);

		/// <inheritdoc/>
		protected override bool HasFocusWithinCore() => false;

		/// <inheritdoc/>
		protected override System.Collections.IEnumerator LogicalChildren => _internalHostPresenter == null ? new UIElement[] { }.GetEnumerator() : new UIElement[] { _internalHostPresenter }.GetEnumerator();

		/// <inheritdoc/>
		protected override Size MeasureOverride(Size constraint)
		{
			if (_internalHostPresenter == null) return base.MeasureOverride(constraint);
			_internalHostPresenter.Measure(constraint);
			// return base.MeasureOverride(constraint);
			return _internalHostPresenter.DesiredSize;
		}

		/// <inheritdoc/>
		protected override Size ArrangeOverride(Size finalSize)
		{
			if (_internalHostPresenter == null) return base.ArrangeOverride(finalSize);
			_internalHostPresenter.Arrange(new Rect(finalSize));
			return base.ArrangeOverride(finalSize); // new Size(_internalHostPresenter.ActualWidth, _internalHostPresenter.ActualHeight);
		}

		private void _model_PropertyChanged(object sender, System.ComponentModel.PropertyChangedEventArgs e)
		{
			if (e.PropertyName != nameof(LayoutAnchorable.IsAutoHidden)) return;
			if (!_model.IsAutoHidden) _manager.HideAutoHideWindow(_anchor);
		}

		private Transform ChildLayoutTransform
		{
			get
			{
				var viewboxes = _manager.GetParents().OfType<Viewbox>().ToList();

				if (viewboxes.Any())
				{
					if (_manager.TransformToAncestor(viewboxes[viewboxes.Count - 1]) is Transform transform)
					{
						if (!transform.Value.IsIdentity)
						{
							var origin = transform.Transform(new Point());

							var newTransformGroup = new TransformGroup();
							newTransformGroup.Children.Add(transform);
							newTransformGroup.Children.Add(new TranslateTransform(-origin.X, -origin.Y));
							return newTransformGroup;
						}
					}
				}

				return Transform.Identity;
			}
		}

		private void SetLayoutTransform()
		{
			// We refresh this each time either:
			// 1) The window is created.
			// 2) An ancestor Viewbox changes its zoom (the Viewbox or its child changes size)
			// We would also want to refresh when the visual tree changes such that an ancestor Viewbox is added, removed, or changed. However, this is completely unnecessary
			// because the LayoutAutoHideWindowControl closes if a visual ancestor is changed: DockingManager.Unloaded handler calls _autoHideWindowManager?.HideAutoWindow()
			if (ChildLayoutTransform is Transform transform && _internalHostPresenter.LayoutTransform.Value != transform.Value)
			{
				LayoutTransform = (Transform)transform.Inverse;
				_internalHostPresenter.LayoutTransform = transform;
			}
		}

		private void StartListeningToViewboxZoomChange()
		{
			StopListeningToViewboxZoomChange();
			_sizeChangedListeningControls = _manager.GetParents().OfType<Viewbox>().SelectMany(x => new[] { x, x.Child }).OfType<FrameworkElement>().Distinct().ToList();
			_sizeChangedListeningControls.ForEach(x => x.SizeChanged += _sizeChangedHandler);
		}

		private void StopListeningToViewboxZoomChange()
		{
			_sizeChangedListeningControls?.ForEach(x => x.SizeChanged -= _sizeChangedHandler);
			_sizeChangedListeningControls?.Clear();
		}

		private void ViewboxZoomChanged(object sender, SizeChangedEventArgs e)
		{
			SetLayoutTransform();
		}

		private void CreateInternalGrid()
		{
			_internalGrid = new Grid { FlowDirection = FlowDirection.LeftToRight, Style = AnchorableGridStyle };
			_internalGrid.SetBinding(Panel.BackgroundProperty, new Binding(nameof(Grid.Background)) { Source = this });
			_internalGrid.SizeChanged += OnInternalGridSizeChanged;

			_internalHost = new LayoutAnchorableControl { Model = _model, Style = AnchorableStyle };
			_internalHost.SetBinding(FlowDirectionProperty, new Binding("Model.Root.Manager.FlowDirection") { Source = this });

			KeyboardNavigation.SetTabNavigation(_internalGrid, KeyboardNavigationMode.Cycle);
			_resizer = new LayoutGridResizerControl();

			_resizer.DragStarted += OnResizerDragStarted;
			_resizer.DragDelta += OnResizerDragDelta;
			_resizer.DragCompleted += OnResizerDragCompleted;

			switch (_side)
			{
				case AnchorSide.Right:
					_internalGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(_manager.GridSplitterWidth) });
					_internalGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = _model.AutoHideWidth == 0.0 ? new GridLength(_model.AutoHideMinWidth) : new GridLength(_model.AutoHideWidth, GridUnitType.Pixel) });
					Grid.SetColumn(_resizer, 0);
					Grid.SetColumn(_internalHost, 1);
					_resizer.Cursor = Cursors.SizeWE;
					HorizontalAlignment = HorizontalAlignment.Right;
					VerticalAlignment = VerticalAlignment.Stretch;
					break;

				case AnchorSide.Left:
					_internalGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = _model.AutoHideWidth == 0.0 ? new GridLength(_model.AutoHideMinWidth) : new GridLength(_model.AutoHideWidth, GridUnitType.Pixel) });
					_internalGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(_manager.GridSplitterWidth) });
					Grid.SetColumn(_internalHost, 0);
					Grid.SetColumn(_resizer, 1);
					_resizer.Cursor = Cursors.SizeWE;
					HorizontalAlignment = HorizontalAlignment.Left;
					VerticalAlignment = VerticalAlignment.Stretch;
					break;

				case AnchorSide.Top:
					_internalGrid.RowDefinitions.Add(new RowDefinition { Height = _model.AutoHideHeight == 0.0 ? new GridLength(_model.AutoHideMinHeight) : new GridLength(_model.AutoHideHeight, GridUnitType.Pixel), });
					_internalGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(_manager.GridSplitterHeight) });
					Grid.SetRow(_internalHost, 0);
					Grid.SetRow(_resizer, 1);
					_resizer.Cursor = Cursors.SizeNS;
					VerticalAlignment = VerticalAlignment.Top;
					HorizontalAlignment = HorizontalAlignment.Stretch;
					break;

				case AnchorSide.Bottom:
					_internalGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(_manager.GridSplitterHeight) });
					_internalGrid.RowDefinitions.Add(new RowDefinition { Height = _model.AutoHideHeight == 0.0 ? new GridLength(_model.AutoHideMinHeight) : new GridLength(_model.AutoHideHeight, GridUnitType.Pixel), });
					Grid.SetRow(_resizer, 0);
					Grid.SetRow(_internalHost, 1);
					_resizer.Cursor = Cursors.SizeNS;
					VerticalAlignment = VerticalAlignment.Bottom;
					HorizontalAlignment = HorizontalAlignment.Stretch;
					break;
			}

			_internalGrid.Children.Add(_resizer);
			_internalGrid.Children.Add(_internalHost);
			_internalHostPresenter.Content = _internalGrid;
		}

		private void RemoveInternalGrid()
		{
			_resizer.DragStarted -= OnResizerDragStarted;
			_resizer.DragDelta -= OnResizerDragDelta;
			_resizer.DragCompleted -= OnResizerDragCompleted;
			_internalHostPresenter.Content = null;
			_internalGrid.SizeChanged -= OnInternalGridSizeChanged;
		}

		private void ShowResizerOverlayWindow(LayoutGridResizerControl splitter)
		{
			_resizerGhost = new Border { Background = splitter.BackgroundWhileDragging, Opacity = splitter.OpacityWhileDragging };
			var areaElement = _manager.GetAutoHideAreaElement();
			// var modelControlActualSize = this._internalHost.TransformActualSizeToAncestor();
			var ptTopLeftScreen = areaElement.PointToScreenDPIWithoutFlowDirection(new Point());
			var managerSize = areaElement.TransformActualSizeToAncestor();
			Size windowSize;

			if (_side == AnchorSide.Right || _side == AnchorSide.Left)
			{
				windowSize = new Size(managerSize.Width - 25.0 + splitter.ActualWidth, managerSize.Height);
				_resizerGhost.Width = splitter.ActualWidth;
				_resizerGhost.Height = windowSize.Height;
				ptTopLeftScreen.Offset(25, 0.0);
			}
			else
			{
				windowSize = new Size(managerSize.Width, managerSize.Height - _model.AutoHideMinHeight - 25.0 + splitter.ActualHeight);
				_resizerGhost.Height = splitter.ActualHeight;
				_resizerGhost.Width = windowSize.Width;
				ptTopLeftScreen.Offset(0.0, 25.0);
			}

			_initialStartPoint = splitter.PointToScreenDPIWithoutFlowDirection(new Point()) - ptTopLeftScreen;

			if (_side == AnchorSide.Right || _side == AnchorSide.Left)
				Canvas.SetLeft(_resizerGhost, _initialStartPoint.X);
			else
				Canvas.SetTop(_resizerGhost, _initialStartPoint.Y);

			var panelHostResizer = new Canvas { HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch };
			panelHostResizer.Children.Add(_resizerGhost);
			_resizerWindowHost = new Window
			{
				Style = new Style(typeof(Window), null),
				ResizeMode = ResizeMode.NoResize,
				WindowStyle = WindowStyle.None,
				ShowInTaskbar = false,
				AllowsTransparency = true,
				Background = null,
				Width = windowSize.Width,
				Height = windowSize.Height,
				Left = ptTopLeftScreen.X,
				Top = ptTopLeftScreen.Y,
				ShowActivated = false,
				Owner = Window.GetWindow(this),
				Content = panelHostResizer
			};

			_resizerWindowHost.Show();
		}

		private void HideResizerOverlayWindow()
		{
			if (_resizerWindowHost == null) return;
			_resizerWindowHost.Close();
			_resizerWindowHost = null;
		}

		private void OnResizerDragCompleted(object sender, System.Windows.Controls.Primitives.DragCompletedEventArgs e)
		{
			// var splitter = sender as LayoutGridResizerControl;
			var rootVisual = this.FindVisualTreeRoot() as Visual;

			var trToWnd = TransformToAncestor(rootVisual);
			// var transformedDelta = trToWnd.Transform(new Point(e.HorizontalChange, e.VerticalChange)) - trToWnd.Transform(new Point());
			var deltaPoint = ChildLayoutTransform.Inverse.Transform(new Point(Canvas.GetLeft(_resizerGhost) - _initialStartPoint.X, Canvas.GetTop(_resizerGhost) - _initialStartPoint.Y));

			double delta;
			if (_side == AnchorSide.Right || _side == AnchorSide.Left)
				delta = deltaPoint.X;
			else
				delta = deltaPoint.Y;

			switch (_side)
			{
				case AnchorSide.Right:
					{
						if (_model.AutoHideWidth == 0.0) _model.AutoHideWidth = _internalHost.ActualWidth - delta;
						else _model.AutoHideWidth -= delta;
						_internalGrid.ColumnDefinitions[1].Width = new GridLength(_model.AutoHideWidth, GridUnitType.Pixel);
						break;
					}

				case AnchorSide.Left:
					{
						if (_model.AutoHideWidth == 0.0) _model.AutoHideWidth = _internalHost.ActualWidth + delta;
						else _model.AutoHideWidth += delta;
						_internalGrid.ColumnDefinitions[0].Width = new GridLength(_model.AutoHideWidth, GridUnitType.Pixel);
						break;
					}

				case AnchorSide.Top:
					{
						if (_model.AutoHideHeight == 0.0) _model.AutoHideHeight = _internalHost.ActualHeight + delta;
						else _model.AutoHideHeight += delta;
						_internalGrid.RowDefinitions[0].Height = new GridLength(_model.AutoHideHeight, GridUnitType.Pixel);
						break;
					}

				case AnchorSide.Bottom:
					{
						if (_model.AutoHideHeight == 0.0) _model.AutoHideHeight = _internalHost.ActualHeight - delta;
						else _model.AutoHideHeight -= delta;
						_internalGrid.RowDefinitions[1].Height = new GridLength(_model.AutoHideHeight, GridUnitType.Pixel);
						break;
					}
			}

			HideResizerOverlayWindow();
			IsResizing = false;
			InvalidateMeasure();
		}

		private void OnResizerDragDelta(object sender, System.Windows.Controls.Primitives.DragDeltaEventArgs e)
		{
			// var splitter = sender as LayoutGridResizerControl;
			var rootVisual = this.FindVisualTreeRoot() as Visual;

			var trToWnd = TransformToAncestor(rootVisual);
			var transformedDelta = trToWnd.Transform(new Point(e.HorizontalChange, e.VerticalChange)) - trToWnd.Transform(new Point());
			if (ChildLayoutTransform is Transform transform && !transform.Value.IsIdentity)
			{
				transformedDelta = transform.Transform(new Point() + transformedDelta) - new Point();
			}

			if (_side == AnchorSide.Right || _side == AnchorSide.Left)
			{
				if (GetFlowDirection(_internalHost) == FlowDirection.RightToLeft) transformedDelta.X = -transformedDelta.X;
				Canvas.SetLeft(_resizerGhost, MathHelper.MinMax(_initialStartPoint.X + transformedDelta.X, 0.0, _resizerWindowHost.Width - _resizerGhost.Width));
			}
			else
			{
				Canvas.SetTop(_resizerGhost, MathHelper.MinMax(_initialStartPoint.Y + transformedDelta.Y, 0.0, _resizerWindowHost.Height - _resizerGhost.Height));
			}
		}

		private void OnResizerDragStarted(object sender, System.Windows.Controls.Primitives.DragStartedEventArgs e)
		{
			ShowResizerOverlayWindow(sender as LayoutGridResizerControl);
			IsResizing = true;
		}

		private void OnInternalGridSizeChanged(object sender, SizeChangedEventArgs e)
		{
			InvalidateMeasure();
		}
	}
}