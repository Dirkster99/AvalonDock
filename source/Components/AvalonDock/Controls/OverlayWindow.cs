using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using AvalonDock.Layout;
using AvalonDock.Platform;
using AvalonDock.Themes;

namespace AvalonDock.Controls
{
	/// <summary>
	/// Represents the overlay Window.
	/// </summary>
	public class OverlayWindow : Window, IOverlayWindow
	{
		private ResourceDictionary currentThemeResourceDictionary; // = null

		private Canvas _mainCanvasPanel;
		private Grid _gridDockingManagerDropTargets;    // Showing and activating 4 outer drop taget buttons over DockingManager
		private Grid _gridAnchorablePaneDropTargets;    // Showing and activating 5 inner drop target buttons over layout anchorable pane
		private Grid _gridDocumentPaneDropTargets;      // Showing and activating 5 inner drop target buttons over document pane
		private Grid _gridDocumentPaneFullDropTargets;  // Showing and activating 9 inner drop target buttons over document pane
		private bool _dragAlignmentPending;

		private FrameworkElement _dockingManagerDropTargetBottom; // 4 outer drop taget buttons over DockingManager
		private FrameworkElement _dockingManagerDropTargetTop;
		private FrameworkElement _dockingManagerDropTargetLeft;
		private FrameworkElement _dockingManagerDropTargetRight;

		private FrameworkElement _anchorablePaneDropTargetBottom; // 5 inner drop target buttons over layout anchorable pane
		private FrameworkElement _anchorablePaneDropTargetTop;
		private FrameworkElement _anchorablePaneDropTargetLeft;
		private FrameworkElement _anchorablePaneDropTargetRight;
		private FrameworkElement _anchorablePaneDropTargetInto;

		private FrameworkElement _documentPaneDropTargetBottom;   // 5 inner drop target buttons over document pane
		private FrameworkElement _documentPaneDropTargetTop;
		private FrameworkElement _documentPaneDropTargetLeft;
		private FrameworkElement _documentPaneDropTargetRight;
		private FrameworkElement _documentPaneDropTargetInto;

		private FrameworkElement _documentPaneDropTargetBottomAsAnchorablePane; // 9 inner drop target buttons over document pane
		private FrameworkElement _documentPaneDropTargetTopAsAnchorablePane;
		private FrameworkElement _documentPaneDropTargetLeftAsAnchorablePane;
		private FrameworkElement _documentPaneDropTargetRightAsAnchorablePane;

		private FrameworkElement _documentPaneFullDropTargetBottom;
		private FrameworkElement _documentPaneFullDropTargetTop;
		private FrameworkElement _documentPaneFullDropTargetLeft;
		private FrameworkElement _documentPaneFullDropTargetRight;
		private FrameworkElement _documentPaneFullDropTargetInto;

		private Path _previewBox;
		private readonly IOverlayWindowHost _host;
		private LayoutFloatingWindowControl _floatingWindow = null;
		private readonly List<IDropArea> _visibleAreas = new List<IDropArea>();

		/// <summary>Gets or sets a value indicating whether debug/diagnostic only: when true, every overlay window paints a bright outline at
		/// its own edges so its exact on-screen bounds are visible against the otherwise fully
		/// transparent background. Lets a test (or a human) see at a glance whether the overlay window
		/// coincides with the DockingManager or bleeds over other chrome such as the main menu.</summary>
		internal static bool DebugBorderEnabled { get; set; }
		private System.Windows.Shapes.Rectangle _debugBorder;

		/// <summary>
		/// Initializes static members of the <see cref="OverlayWindow"/> class.
		/// </summary>
		static OverlayWindow()
		{
			DefaultStyleKeyProperty.OverrideMetadata(typeof(OverlayWindow), new FrameworkPropertyMetadata(typeof(OverlayWindow)));

			OverlayWindow.AllowsTransparencyProperty.OverrideMetadata(typeof(OverlayWindow), new FrameworkPropertyMetadata(true));
			OverlayWindow.WindowStyleProperty.OverrideMetadata(typeof(OverlayWindow), new FrameworkPropertyMetadata(WindowStyle.None));
			OverlayWindow.ShowInTaskbarProperty.OverrideMetadata(typeof(OverlayWindow), new FrameworkPropertyMetadata(false));
			OverlayWindow.ShowActivatedProperty.OverrideMetadata(typeof(OverlayWindow), new FrameworkPropertyMetadata(false));
			OverlayWindow.VisibilityProperty.OverrideMetadata(typeof(OverlayWindow), new FrameworkPropertyMetadata(Visibility.Hidden));
		}

		/// <summary>
		/// Initializes a new instance of the <see cref="OverlayWindow"/> class.
		/// </summary>
		/// <param name="host">The host.</param>
		internal OverlayWindow(IOverlayWindowHost host)
		{
			_host = host;
			AllowsTransparency = true;
			WindowStyle = WindowStyle.None;
			Background = Brushes.Transparent;
			// Show() may return before the portable backend exposes the real NSWindow handle, so
			// the immediate host-side alignment can be a no-op. Repeat as soon as the native source
			// exists; Left/Top were already assigned by the overlay host before Show().
			SourceInitialized += (_, __) =>
			{
				// Capture this overlay's NSWindow while the source-to-host association is fresh.
				// ProGPU may later return another transient window's host after several transparent
				// windows have been created and closed during native drag tests.
				PlatformHelper.CacheNativeWindowHandle(this);
				AlignNativePosition();
			};
			Loaded += (_, __) =>
			{
				PlatformHelper.CacheNativeWindowHandle(this);
				AlignNativePosition();
			};
			UpdateThemeResources();
		}

		// On Windows WPF itself keeps the window at Left and Top. A second move there took these units for pixels, so that
		// above 100 % the window with the docking marks went to the corner of the screen.
		private static bool WpfPlacesTheWindow { get; } = RuntimeInformation.IsOSPlatform(OSPlatform.Windows);

		/// <summary>Moves the native window to the position WPF reports for it (portable backends only).</summary>
		internal void AlignNativePosition()
		{
			if (WpfPlacesTheWindow)
				return;
			PlatformHelper.SetWindowPosition(this, Left, Top);
			// A reused OverlayWindow can receive a newly-created native window when Show() is
			// called again. Immediately after Show the portable host mapping may still point at
			// the previous NSWindow, so repeat once layout and the dispatcher have settled.
			Dispatcher.BeginInvoke(DispatcherPriority.Loaded,
				new System.Action(NudgeManagedPosition));
			Dispatcher.BeginInvoke(DispatcherPriority.ContextIdle,
				new System.Action(NudgeManagedPosition));
		}

		private void NudgeManagedPosition()
		{
			var left = Left;
			var top = Top;
			Left = left + 0.25;
			Top = top + 0.25;
			Left = left;
			Top = top;
			PlatformHelper.SetWindowPosition(this, left, top);
		}

		/// <summary>Re-applies the native position while a drag is in progress so the overlay does not drift.</summary>
		internal void EnsureNativePositionDuringDrag()
		{
			if (WpfPlacesTheWindow)
				return;
			PlatformHelper.CacheNativeWindowHandle(this);
			if (_dragAlignmentPending)
				return;
			_dragAlignmentPending = true;
			Dispatcher.BeginInvoke(DispatcherPriority.ContextIdle, new System.Action(() =>
			{
				_dragAlignmentPending = false;
				NudgeManagedPosition();
			}));
		}

		/// <summary>
		/// Gets a value indicating whether is Hosted In Floating Window.
		/// </summary>
		[Bindable(false)]
		[Description("Gets whether the window is hosted in a floating window.")]
		[Category("FloatingWindow")]
		public bool IsHostedInFloatingWindow => _host is LayoutDocumentFloatingWindowControl || _host is LayoutAnchorableFloatingWindowControl;

		/// <inheritdoc/>
		public override void OnApplyTemplate()
		{
			base.OnApplyTemplate();

			_mainCanvasPanel = GetTemplateChild("PART_DropTargetsContainer") as Canvas;
			_gridDockingManagerDropTargets = GetTemplateChild("PART_DockingManagerDropTargets") as Grid;
			_gridAnchorablePaneDropTargets = GetTemplateChild("PART_AnchorablePaneDropTargets") as Grid;
			_gridDocumentPaneDropTargets = GetTemplateChild("PART_DocumentPaneDropTargets") as Grid;
			_gridDocumentPaneFullDropTargets = GetTemplateChild("PART_DocumentPaneFullDropTargets") as Grid;

			_gridDockingManagerDropTargets.Visibility = System.Windows.Visibility.Hidden;
			_gridAnchorablePaneDropTargets.Visibility = System.Windows.Visibility.Hidden;
			_gridDocumentPaneDropTargets.Visibility = System.Windows.Visibility.Hidden;
			if (_gridDocumentPaneFullDropTargets != null)
				_gridDocumentPaneFullDropTargets.Visibility = System.Windows.Visibility.Hidden;

			_dockingManagerDropTargetBottom = GetTemplateChild("PART_DockingManagerDropTargetBottom") as FrameworkElement;
			_dockingManagerDropTargetTop = GetTemplateChild("PART_DockingManagerDropTargetTop") as FrameworkElement;
			_dockingManagerDropTargetLeft = GetTemplateChild("PART_DockingManagerDropTargetLeft") as FrameworkElement;
			_dockingManagerDropTargetRight = GetTemplateChild("PART_DockingManagerDropTargetRight") as FrameworkElement;

			_anchorablePaneDropTargetBottom = GetTemplateChild("PART_AnchorablePaneDropTargetBottom") as FrameworkElement;
			_anchorablePaneDropTargetTop = GetTemplateChild("PART_AnchorablePaneDropTargetTop") as FrameworkElement;
			_anchorablePaneDropTargetLeft = GetTemplateChild("PART_AnchorablePaneDropTargetLeft") as FrameworkElement;
			_anchorablePaneDropTargetRight = GetTemplateChild("PART_AnchorablePaneDropTargetRight") as FrameworkElement;
			_anchorablePaneDropTargetInto = GetTemplateChild("PART_AnchorablePaneDropTargetInto") as FrameworkElement;

			_documentPaneDropTargetBottom = GetTemplateChild("PART_DocumentPaneDropTargetBottom") as FrameworkElement;
			_documentPaneDropTargetTop = GetTemplateChild("PART_DocumentPaneDropTargetTop") as FrameworkElement;
			_documentPaneDropTargetLeft = GetTemplateChild("PART_DocumentPaneDropTargetLeft") as FrameworkElement;
			_documentPaneDropTargetRight = GetTemplateChild("PART_DocumentPaneDropTargetRight") as FrameworkElement;
			_documentPaneDropTargetInto = GetTemplateChild("PART_DocumentPaneDropTargetInto") as FrameworkElement;

			_documentPaneDropTargetBottomAsAnchorablePane = GetTemplateChild("PART_DocumentPaneDropTargetBottomAsAnchorablePane") as FrameworkElement;
			_documentPaneDropTargetTopAsAnchorablePane = GetTemplateChild("PART_DocumentPaneDropTargetTopAsAnchorablePane") as FrameworkElement;
			_documentPaneDropTargetLeftAsAnchorablePane = GetTemplateChild("PART_DocumentPaneDropTargetLeftAsAnchorablePane") as FrameworkElement;
			_documentPaneDropTargetRightAsAnchorablePane = GetTemplateChild("PART_DocumentPaneDropTargetRightAsAnchorablePane") as FrameworkElement;

			_documentPaneFullDropTargetBottom = GetTemplateChild("PART_DocumentPaneFullDropTargetBottom") as FrameworkElement;
			_documentPaneFullDropTargetTop = GetTemplateChild("PART_DocumentPaneFullDropTargetTop") as FrameworkElement;
			_documentPaneFullDropTargetLeft = GetTemplateChild("PART_DocumentPaneFullDropTargetLeft") as FrameworkElement;
			_documentPaneFullDropTargetRight = GetTemplateChild("PART_DocumentPaneFullDropTargetRight") as FrameworkElement;
			_documentPaneFullDropTargetInto = GetTemplateChild("PART_DocumentPaneFullDropTargetInto") as FrameworkElement;

			_previewBox = GetTemplateChild("PART_PreviewBox") as Path;

			if (DebugBorderEnabled && _mainCanvasPanel != null)
			{
				_debugBorder = new System.Windows.Shapes.Rectangle
				{
					Stroke = new SolidColorBrush(Colors.Red),
					StrokeThickness = 3,
					Fill = Brushes.Transparent,
					IsHitTestVisible = false,
				};
				Panel.SetZIndex(_debugBorder, int.MaxValue);
				_mainCanvasPanel.Children.Add(_debugBorder);
				UpdateDebugBorder();
				SizeChanged += (_, __) => UpdateDebugBorder();
			}
		}

		private void UpdateDebugBorder()
		{
			if (_debugBorder == null)
				return;

			// Draw exactly on the overlay edges (no inset) so the border marks the true window bounds.
			const double inset = 0d;
			Canvas.SetLeft(_debugBorder, inset);
			Canvas.SetTop(_debugBorder, inset);
			_debugBorder.Width = System.Math.Max(0d, ActualWidth - inset * 2d);
			_debugBorder.Height = System.Math.Max(0d, ActualHeight - inset * 2d);
		}

		/// <inheritdoc/>
		protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
		{
			base.OnClosing(e);
		}

		/// <summary>
		/// Executes the update Theme Resources operation.
		/// </summary>
		/// <param name="oldTheme">The old Theme.</param>
		internal void UpdateThemeResources(Theme oldTheme = null)
		{
			if (oldTheme != null) // Remove the old theme if present
			{
				if (oldTheme is DictionaryTheme)
				{
					if (currentThemeResourceDictionary != null)
					{
						Resources.MergedDictionaries.Remove(currentThemeResourceDictionary);
						currentThemeResourceDictionary = null;
					}
				}
				else
				{
					var resourceDictionaryToRemove =
						Resources.MergedDictionaries.FirstOrDefault(r => r.Source == oldTheme.GetResourceUri());
					if (resourceDictionaryToRemove != null)
					{
						Resources.MergedDictionaries.Remove(
							resourceDictionaryToRemove);
					}
				}
			}

			if (_host.Manager.Theme != null) // Implicit parameter to this method is the new theme already set here
			{
				if (_host.Manager.Theme is DictionaryTheme theme)
				{
					currentThemeResourceDictionary = theme.ThemeResourceDictionary;
					Resources.MergedDictionaries.Add(currentThemeResourceDictionary);
				}
				else
				{
					Resources.MergedDictionaries.Add(new ResourceDictionary() { Source = _host.Manager.Theme.GetResourceUri() });
				}
			}
		}

		/// <summary>
		/// Executes the enable Drop Targets operation.
		/// </summary>
		internal void EnableDropTargets()
		{
			if (_mainCanvasPanel != null)
				_mainCanvasPanel.Visibility = System.Windows.Visibility.Visible;
		}

		/// <summary>
		/// Executes the hide Drop Targets operation.
		/// </summary>
		internal void HideDropTargets()
		{
			if (_mainCanvasPanel != null)
				_mainCanvasPanel.Visibility = System.Windows.Visibility.Hidden;
		}

		/// <summary>
		/// Takes this overlay window off the screen and discards the state of the drag operation it was
		/// showing drop targets for.
		/// </summary>
		/// <remarks>
		/// An overlay window is reused for every drag over its host instead of being closed and recreated,
		/// so that an interrupted drag can never leave an ever growing number of empty, non interactive
		/// windows behind (issue #587). Reuse requires the state of the previous drag to be dropped here.
		/// </remarks>
		internal void HideOverlay()
		{
			HideDropTargets();

			if (_gridDockingManagerDropTargets != null)
				_gridDockingManagerDropTargets.Visibility = System.Windows.Visibility.Hidden;
			if (_gridAnchorablePaneDropTargets != null)
				_gridAnchorablePaneDropTargets.Visibility = System.Windows.Visibility.Hidden;
			if (_gridDocumentPaneDropTargets != null)
				_gridDocumentPaneDropTargets.Visibility = System.Windows.Visibility.Hidden;
			if (_gridDocumentPaneFullDropTargets != null)
				_gridDocumentPaneFullDropTargets.Visibility = System.Windows.Visibility.Hidden;

			// The reference to the dragged window is deliberately kept. The drag service hides this overlay
			// window before it hands the drop over and before it leaves the drop areas again, and all of
			// those steps still need to know which window is being dragged.
			_visibleAreas.Clear();
			Hide();
		}

		/// <summary>
		/// Sets the set Drop Target Into Visibility.
		/// </summary>
		/// <param name="positionableElement">The positionable Element.</param>
		private void SetDropTargetIntoVisibility(ILayoutPositionableElement positionableElement)
		{
			if (positionableElement is LayoutAnchorablePane)
			{
				_anchorablePaneDropTargetInto.Visibility = Visibility.Visible;
			}
			else if (positionableElement is LayoutDocumentPane)
			{
				_documentPaneDropTargetInto.Visibility = Visibility.Visible;
			}

			if (positionableElement == null || _floatingWindow.Model == null || positionableElement.AllowDuplicateContent)
			{
				return;
			}

			// Find all content layouts in the anchorable pane (object to drop on)
			var contentLayoutsOnPositionableElementPane = GetAllLayoutContents(positionableElement);

			// Find all content layouts in the floating window (object to drop)
			var contentLayoutsOnFloatingWindow = GetAllLayoutContents(_floatingWindow.Model);

			// If any of the content layouts is present in the drop area, then disable the DropTargetInto button.
			foreach (var content in contentLayoutsOnFloatingWindow)
			{
				if (!contentLayoutsOnPositionableElementPane.Any(item =>
					item.Title == content.Title &&
					item.ContentId == content.ContentId))
				{
					continue;
				}

				if (positionableElement is LayoutAnchorablePane)
				{
					_anchorablePaneDropTargetInto.Visibility = Visibility.Hidden;
				}
				else if (positionableElement is LayoutDocumentPane)
				{
					_documentPaneDropTargetInto.Visibility = Visibility.Hidden;
				}

				break;
			}
		}

		/// <summary>
		/// Gets the get All Layout Contents.
		/// </summary>
		/// <param name="source">The source.</param>
		/// <returns>The requested value.</returns>
		private List<LayoutContent> GetAllLayoutContents(object source)
		{
			var result = new List<LayoutContent>();

			if (source is LayoutDocumentFloatingWindow documentFloatingWindow)
			{
				foreach (var layoutElement in documentFloatingWindow.Children)
				{
					result.AddRange(GetAllLayoutContents(layoutElement));
				}
			}

			if (source is LayoutAnchorableFloatingWindow anchorableFloatingWindow)
			{
				foreach (var layoutElement in anchorableFloatingWindow.Children)
				{
					result.AddRange(GetAllLayoutContents(layoutElement));
				}
			}

			if (source is LayoutDocumentPaneGroup documentPaneGroup)
			{
				foreach (var layoutDocumentPane in documentPaneGroup.Children)
				{
					result.AddRange(GetAllLayoutContents(layoutDocumentPane));
				}
			}

			if (source is LayoutAnchorablePaneGroup anchorablePaneGroup)
			{
				foreach (var layoutDocumentPane in anchorablePaneGroup.Children)
				{
					result.AddRange(GetAllLayoutContents(layoutDocumentPane));
				}
			}

			if (source is LayoutDocumentPane documentPane)
			{
				foreach (var layoutContent in documentPane.Children)
				{
					result.Add(layoutContent);
				}
			}

			if (source is LayoutAnchorablePane anchorablePane)
			{
				foreach (var layoutContent in anchorablePane.Children)
				{
					result.Add(layoutContent);
				}
			}

			if (source is LayoutDocument document)
			{
				result.Add(document);
			}

			if (source is LayoutAnchorable anchorable)
			{
				result.Add(anchorable);
			}

			return result;
		}

		/// <inheritdoc/>
		[System.Diagnostics.CodeAnalysis.SuppressMessage("Maintainability", "CA1502:Avoid excessive complexity", Justification = "One branch per compass target of the overlay.")]
		IEnumerable<IDropTarget> IOverlayWindow.GetTargets()
		{
			// Closing/docking detaches the floating model before the drag service releases its
			// overlay reference. Pollers may legitimately enumerate during that dispatcher gap.
			if (_floatingWindow?.Model == null)
				yield break;

			foreach (var visibleArea in _visibleAreas)
			{
				switch (visibleArea.Type)
				{
					case DropAreaType.DockingManager:
						{
							// Dragging over DockingManager -> Add DropTarget Area
							var dropAreaDockingManager = visibleArea as DropArea<DockingManager>;
							yield return new DockingManagerDropTarget(dropAreaDockingManager.AreaElement, _dockingManagerDropTargetLeft.GetVisibleScreenArea(), DropTargetType.DockingManagerDockLeft);
							yield return new DockingManagerDropTarget(dropAreaDockingManager.AreaElement, _dockingManagerDropTargetTop.GetVisibleScreenArea(), DropTargetType.DockingManagerDockTop);
							yield return new DockingManagerDropTarget(dropAreaDockingManager.AreaElement, _dockingManagerDropTargetBottom.GetVisibleScreenArea(), DropTargetType.DockingManagerDockBottom);
							yield return new DockingManagerDropTarget(dropAreaDockingManager.AreaElement, _dockingManagerDropTargetRight.GetVisibleScreenArea(), DropTargetType.DockingManagerDockRight);
						}

						break;

					case DropAreaType.AnchorablePane:
						{
							// Dragging over AnchorablePane -> Add DropTarget Area
							var dropAreaAnchorablePane = visibleArea as DropArea<LayoutAnchorablePaneControl>;
							yield return new AnchorablePaneDropTarget(dropAreaAnchorablePane.AreaElement, _anchorablePaneDropTargetLeft.GetVisibleScreenArea(), DropTargetType.AnchorablePaneDockLeft);
							yield return new AnchorablePaneDropTarget(dropAreaAnchorablePane.AreaElement, _anchorablePaneDropTargetTop.GetVisibleScreenArea(), DropTargetType.AnchorablePaneDockTop);
							yield return new AnchorablePaneDropTarget(dropAreaAnchorablePane.AreaElement, _anchorablePaneDropTargetRight.GetVisibleScreenArea(), DropTargetType.AnchorablePaneDockRight);
							yield return new AnchorablePaneDropTarget(dropAreaAnchorablePane.AreaElement, _anchorablePaneDropTargetBottom.GetVisibleScreenArea(), DropTargetType.AnchorablePaneDockBottom);
							if (_anchorablePaneDropTargetInto.IsVisible)
								yield return new AnchorablePaneDropTarget(dropAreaAnchorablePane.AreaElement, _anchorablePaneDropTargetInto.GetVisibleScreenArea(), DropTargetType.AnchorablePaneDockInside);

							var parentPaneModel = dropAreaAnchorablePane.AreaElement.Model as LayoutAnchorablePane;
							LayoutAnchorableTabItem lastAreaTabItem = null;
							foreach (var dropAreaTabItem in dropAreaAnchorablePane.AreaElement.FindVisualChildren<LayoutAnchorableTabItem>())
								{
									var tabItemModel = dropAreaTabItem.Model as LayoutAnchorable;
									lastAreaTabItem = lastAreaTabItem == null || lastAreaTabItem.GetScreenArea().Right < dropAreaTabItem.GetScreenArea().Right ?
										dropAreaTabItem : lastAreaTabItem;
									int tabIndex = parentPaneModel.Children.IndexOf(tabItemModel);
									var tabScreenArea = ClipToOverlayBounds(dropAreaTabItem.GetScreenArea());
									if (!tabScreenArea.IsEmpty)
										yield return new AnchorablePaneDropTarget(dropAreaAnchorablePane.AreaElement, tabScreenArea, DropTargetType.AnchorablePaneDockInside, tabIndex);
								}

							if (lastAreaTabItem != null)
								{
									var lastAreaTabItemScreenArea = lastAreaTabItem.GetScreenArea();
									var newAreaTabItemScreenArea = new Rect(lastAreaTabItemScreenArea.TopRight, new Point(lastAreaTabItemScreenArea.Right + lastAreaTabItemScreenArea.Width, lastAreaTabItemScreenArea.Bottom));
									newAreaTabItemScreenArea = ClipToOverlayBounds(newAreaTabItemScreenArea);
									if (!newAreaTabItemScreenArea.IsEmpty && newAreaTabItemScreenArea.Right < dropAreaAnchorablePane.AreaElement.GetScreenArea().Right)
										yield return new AnchorablePaneDropTarget(dropAreaAnchorablePane.AreaElement, newAreaTabItemScreenArea, DropTargetType.AnchorablePaneDockInside, parentPaneModel.Children.Count);
								}

							var dropAreaTitle = dropAreaAnchorablePane.AreaElement.FindVisualChildren<AnchorablePaneTitle>().FirstOrDefault();
							if (dropAreaTitle != null)
								{
									var titleScreenArea = ClipToOverlayBounds(dropAreaTitle.GetScreenArea());
									if (!titleScreenArea.IsEmpty)
										yield return new AnchorablePaneDropTarget(dropAreaAnchorablePane.AreaElement, titleScreenArea, DropTargetType.AnchorablePaneDockInside);
								}
						}

						break;

					case DropAreaType.DocumentPane:
						{
							// Dragging over DocumentPane -> Add DropTarget Area
							bool isDraggingAnchorables = _floatingWindow.Model is LayoutAnchorableFloatingWindow;
							if (isDraggingAnchorables && _gridDocumentPaneFullDropTargets != null)
							{
								// Item dragged is a layout anchorable over the DockingManager's DocumentPane
								// -> Yield a drop target structure with 9 buttons
								var dropAreaDocumentPane = visibleArea as DropArea<LayoutDocumentPaneControl>;
								if (_documentPaneFullDropTargetLeft.IsVisible)
									yield return new DocumentPaneDropTarget(dropAreaDocumentPane.AreaElement, _documentPaneFullDropTargetLeft.GetVisibleScreenArea(), DropTargetType.DocumentPaneDockLeft);
								if (_documentPaneFullDropTargetTop.IsVisible)
									yield return new DocumentPaneDropTarget(dropAreaDocumentPane.AreaElement, _documentPaneFullDropTargetTop.GetVisibleScreenArea(), DropTargetType.DocumentPaneDockTop);
								if (_documentPaneFullDropTargetRight.IsVisible)
									yield return new DocumentPaneDropTarget(dropAreaDocumentPane.AreaElement, _documentPaneFullDropTargetRight.GetVisibleScreenArea(), DropTargetType.DocumentPaneDockRight);
								if (_documentPaneFullDropTargetBottom.IsVisible)
									yield return new DocumentPaneDropTarget(dropAreaDocumentPane.AreaElement, _documentPaneFullDropTargetBottom.GetVisibleScreenArea(), DropTargetType.DocumentPaneDockBottom);
								if (_documentPaneFullDropTargetInto.IsVisible)
									yield return new DocumentPaneDropTarget(dropAreaDocumentPane.AreaElement, _documentPaneFullDropTargetInto.GetVisibleScreenArea(), DropTargetType.DocumentPaneDockInside);

								var parentPaneModel = dropAreaDocumentPane.AreaElement.Model as LayoutDocumentPane;
								LayoutDocumentTabItem lastAreaTabItem = null;
								foreach (var dropAreaTabItem in dropAreaDocumentPane.AreaElement.FindVisualChildren<LayoutDocumentTabItem>())
									{
										var tabItemModel = dropAreaTabItem.Model;
										lastAreaTabItem = lastAreaTabItem == null || lastAreaTabItem.GetScreenArea().Right < dropAreaTabItem.GetScreenArea().Right ?
											dropAreaTabItem : lastAreaTabItem;
										int tabIndex = parentPaneModel.Children.IndexOf(tabItemModel);
										var tabScreenArea = ClipToOverlayBounds(dropAreaTabItem.GetScreenArea());
										if (!tabScreenArea.IsEmpty)
											yield return new DocumentPaneDropTarget(dropAreaDocumentPane.AreaElement, tabScreenArea, DropTargetType.DocumentPaneDockInside, tabIndex);
									}

								if (lastAreaTabItem != null)
									{
										var lastAreaTabItemScreenArea = lastAreaTabItem.GetScreenArea();
										var newAreaTabItemScreenArea = new Rect(lastAreaTabItemScreenArea.TopRight, new Point(lastAreaTabItemScreenArea.Right + lastAreaTabItemScreenArea.Width, lastAreaTabItemScreenArea.Bottom));
										newAreaTabItemScreenArea = ClipToOverlayBounds(newAreaTabItemScreenArea);
										if (!newAreaTabItemScreenArea.IsEmpty && newAreaTabItemScreenArea.Right < dropAreaDocumentPane.AreaElement.GetScreenArea().Right)
											yield return new DocumentPaneDropTarget(dropAreaDocumentPane.AreaElement, newAreaTabItemScreenArea, DropTargetType.DocumentPaneDockInside, parentPaneModel.Children.Count);
									}

								if (_documentPaneDropTargetLeftAsAnchorablePane.IsVisible)
									yield return new DocumentPaneDropAsAnchorableTarget(dropAreaDocumentPane.AreaElement, _documentPaneDropTargetLeftAsAnchorablePane.GetVisibleScreenArea(), DropTargetType.DocumentPaneDockAsAnchorableLeft);
								if (_documentPaneDropTargetTopAsAnchorablePane.IsVisible)
									yield return new DocumentPaneDropAsAnchorableTarget(dropAreaDocumentPane.AreaElement, _documentPaneDropTargetTopAsAnchorablePane.GetVisibleScreenArea(), DropTargetType.DocumentPaneDockAsAnchorableTop);
								if (_documentPaneDropTargetRightAsAnchorablePane.IsVisible)
									yield return new DocumentPaneDropAsAnchorableTarget(dropAreaDocumentPane.AreaElement, _documentPaneDropTargetRightAsAnchorablePane.GetVisibleScreenArea(), DropTargetType.DocumentPaneDockAsAnchorableRight);
								if (_documentPaneDropTargetBottomAsAnchorablePane.IsVisible)
									yield return new DocumentPaneDropAsAnchorableTarget(dropAreaDocumentPane.AreaElement, _documentPaneDropTargetBottomAsAnchorablePane.GetVisibleScreenArea(), DropTargetType.DocumentPaneDockAsAnchorableBottom);
							}
							else
							{
								// Item being dragged is a document over the DockingManager's DocumentPane
								// -> Yield a drop target structure with 5 center buttons over the document
								var dropAreaDocumentPane = visibleArea as DropArea<LayoutDocumentPaneControl>;
								if (_documentPaneDropTargetLeft.IsVisible)
									yield return new DocumentPaneDropTarget(dropAreaDocumentPane.AreaElement, _documentPaneDropTargetLeft.GetVisibleScreenArea(), DropTargetType.DocumentPaneDockLeft);
								if (_documentPaneDropTargetTop.IsVisible)
									yield return new DocumentPaneDropTarget(dropAreaDocumentPane.AreaElement, _documentPaneDropTargetTop.GetVisibleScreenArea(), DropTargetType.DocumentPaneDockTop);
								if (_documentPaneDropTargetRight.IsVisible)
									yield return new DocumentPaneDropTarget(dropAreaDocumentPane.AreaElement, _documentPaneDropTargetRight.GetVisibleScreenArea(), DropTargetType.DocumentPaneDockRight);
								if (_documentPaneDropTargetBottom.IsVisible)
									yield return new DocumentPaneDropTarget(dropAreaDocumentPane.AreaElement, _documentPaneDropTargetBottom.GetVisibleScreenArea(), DropTargetType.DocumentPaneDockBottom);
								if (_documentPaneDropTargetInto.IsVisible)
									yield return new DocumentPaneDropTarget(dropAreaDocumentPane.AreaElement, _documentPaneDropTargetInto.GetVisibleScreenArea(), DropTargetType.DocumentPaneDockInside);

								var parentPaneModel = dropAreaDocumentPane.AreaElement.Model as LayoutDocumentPane;
								LayoutDocumentTabItem lastAreaTabItem = null;
								foreach (var dropAreaTabItem in dropAreaDocumentPane.AreaElement.FindVisualChildren<LayoutDocumentTabItem>())
									{
										var tabItemModel = dropAreaTabItem.Model;
										lastAreaTabItem = lastAreaTabItem == null || lastAreaTabItem.GetScreenArea().Right < dropAreaTabItem.GetScreenArea().Right ?
											dropAreaTabItem : lastAreaTabItem;
										int tabIndex = parentPaneModel.Children.IndexOf(tabItemModel);
										var tabScreenArea = ClipToOverlayBounds(dropAreaTabItem.GetScreenArea());
										if (!tabScreenArea.IsEmpty)
											yield return new DocumentPaneDropTarget(dropAreaDocumentPane.AreaElement, tabScreenArea, DropTargetType.DocumentPaneDockInside, tabIndex);
									}

								if (lastAreaTabItem != null)
									{
										var lastAreaTabItemScreenArea = lastAreaTabItem.GetScreenArea();
										var newAreaTabItemScreenArea = new Rect(lastAreaTabItemScreenArea.TopRight, new Point(lastAreaTabItemScreenArea.Right + lastAreaTabItemScreenArea.Width, lastAreaTabItemScreenArea.Bottom));
										newAreaTabItemScreenArea = ClipToOverlayBounds(newAreaTabItemScreenArea);
										if (!newAreaTabItemScreenArea.IsEmpty && newAreaTabItemScreenArea.Right < dropAreaDocumentPane.AreaElement.GetScreenArea().Right)
											yield return new DocumentPaneDropTarget(dropAreaDocumentPane.AreaElement, newAreaTabItemScreenArea, DropTargetType.DocumentPaneDockInside, parentPaneModel.Children.Count);
									}
							}
						}

						break;

					case DropAreaType.DocumentPaneGroup:
						{
							// Dragging over DocumentPaneGroup -> Add DropTarget Area
							var dropAreaDocumentPane = visibleArea as DropArea<LayoutDocumentPaneGroupControl>;
							if (_documentPaneDropTargetInto.IsVisible)
								yield return new DocumentPaneGroupDropTarget(dropAreaDocumentPane.AreaElement, _documentPaneDropTargetInto.GetVisibleScreenArea(), DropTargetType.DocumentPaneGroupDockInside);
						}

						break;
				}
			}

			yield break;
		}

		/// <inheritdoc/>
		void IOverlayWindow.DragEnter(LayoutFloatingWindowControl floatingWindow)
		{
			_floatingWindow = floatingWindow;
			EnableDropTargets();
		}

		/// <inheritdoc/>
		void IOverlayWindow.DragLeave(LayoutFloatingWindowControl floatingWindow)
		{
			Visibility = System.Windows.Visibility.Hidden;
			_floatingWindow = null;
		}

		/// <inheritdoc cref="IOverlayWindow"/>
#pragma warning disable CA1502
		void IOverlayWindow.DragEnter(IDropArea area)
#pragma warning restore CA1502
		{
			// Final backstop: several distinct races upstream (a drag whose end was missed, a model
			// detached mid-drag by a concurrent dock/re-float, or this overlay instance being reused
			// across a host-exit/re-entry cycle without a fresh DragEnter(floatingWindow)) can all leave
			// this overlay holding a dead/never-set floating-window reference. None of them are this
			// overlay's problem to solve - it just needs to not crash the whole process when it happens.
			if (_floatingWindow?.Model?.Root == null)
				return;
			var floatingWindowManager = _floatingWindow.Model.Root.Manager;

			_visibleAreas.Add(area);

			FrameworkElement areaElement;
			switch (area.Type)
			{
				case DropAreaType.DockingManager:
					var dropAreaDockingManager = area as DropArea<DockingManager>;
					if (dropAreaDockingManager.AreaElement != floatingWindowManager)
					{
						_visibleAreas.Remove(area);
						return;
					}

					areaElement = _gridDockingManagerDropTargets;
					break;

				case DropAreaType.AnchorablePane:
					areaElement = _gridAnchorablePaneDropTargets;

					var dropAreaAnchorablePaneGroup = area as DropArea<LayoutAnchorablePaneControl>;
					var layoutAnchorablePane = dropAreaAnchorablePaneGroup.AreaElement.Model as LayoutAnchorablePane;
					if (layoutAnchorablePane.Root.Manager != floatingWindowManager)
					{
						_visibleAreas.Remove(area);
						return;
					}

					SetDropTargetIntoVisibility(layoutAnchorablePane);
					break;

				case DropAreaType.DocumentPaneGroup:
					{
						areaElement = _gridDocumentPaneDropTargets;
						var dropAreaDocumentPaneGroup = area as DropArea<LayoutDocumentPaneGroupControl>;
						var layoutDocumentPane = (dropAreaDocumentPaneGroup.AreaElement.Model as LayoutDocumentPaneGroup).Children.First() as LayoutDocumentPane;
						var parentDocumentPaneGroup = layoutDocumentPane.Parent as LayoutDocumentPaneGroup;
						if (parentDocumentPaneGroup.Root.Manager != floatingWindowManager)
						{
							_visibleAreas.Remove(area);
							return;
						}

						_documentPaneDropTargetLeft.Visibility = Visibility.Hidden;
						_documentPaneDropTargetRight.Visibility = Visibility.Hidden;
						_documentPaneDropTargetTop.Visibility = Visibility.Hidden;
						_documentPaneDropTargetBottom.Visibility = Visibility.Hidden;
					}

					break;

				case DropAreaType.DocumentPane:
				default:
					{
						bool isDraggingAnchorables = _floatingWindow.Model is LayoutAnchorableFloatingWindow;
						if (isDraggingAnchorables && _gridDocumentPaneFullDropTargets != null)
						{
							areaElement = _gridDocumentPaneFullDropTargets;
							var dropAreaDocumentPaneGroup = area as DropArea<LayoutDocumentPaneControl>;
							var layoutDocumentPane = dropAreaDocumentPaneGroup.AreaElement.Model as LayoutDocumentPane;
							var parentDocumentPaneGroup = layoutDocumentPane.Parent as LayoutDocumentPaneGroup;
							if (layoutDocumentPane.Root.Manager != floatingWindowManager)
							{
								_visibleAreas.Remove(area);
								return;
							}

							SetDropTargetIntoVisibility(layoutDocumentPane);

							if (parentDocumentPaneGroup != null &&
								parentDocumentPaneGroup.Children.Where(c => c.IsVisible).Count() > 1)
							{
								var manager = parentDocumentPaneGroup.Root.Manager;
								if (!manager.AllowMixedOrientation)
								{
									_documentPaneFullDropTargetLeft.Visibility = parentDocumentPaneGroup.Orientation == Orientation.Horizontal ? Visibility.Visible : Visibility.Hidden;
									_documentPaneFullDropTargetRight.Visibility = parentDocumentPaneGroup.Orientation == Orientation.Horizontal ? Visibility.Visible : Visibility.Hidden;
									_documentPaneFullDropTargetTop.Visibility = parentDocumentPaneGroup.Orientation == Orientation.Vertical ? Visibility.Visible : Visibility.Hidden;
									_documentPaneFullDropTargetBottom.Visibility = parentDocumentPaneGroup.Orientation == Orientation.Vertical ? Visibility.Visible : Visibility.Hidden;
								}
								else
								{
									_documentPaneFullDropTargetLeft.Visibility = Visibility.Visible;
									_documentPaneFullDropTargetRight.Visibility = Visibility.Visible;
									_documentPaneFullDropTargetTop.Visibility = Visibility.Visible;
									_documentPaneFullDropTargetBottom.Visibility = Visibility.Visible;
								}
							}
							else if (parentDocumentPaneGroup == null &&
								layoutDocumentPane != null &&
								layoutDocumentPane.ChildrenCount == 0)
							{
								_documentPaneFullDropTargetLeft.Visibility = Visibility.Hidden;
								_documentPaneFullDropTargetRight.Visibility = Visibility.Hidden;
								_documentPaneFullDropTargetTop.Visibility = Visibility.Hidden;
								_documentPaneFullDropTargetBottom.Visibility = Visibility.Hidden;
							}
							else
							{
								_documentPaneFullDropTargetLeft.Visibility = Visibility.Visible;
								_documentPaneFullDropTargetRight.Visibility = Visibility.Visible;
								_documentPaneFullDropTargetTop.Visibility = Visibility.Visible;
								_documentPaneFullDropTargetBottom.Visibility = Visibility.Visible;
							}

							if (layoutDocumentPane.IsHostedInFloatingWindow)
							{
								// Hide outer buttons if drop area is a document floating window host
								// since these 4 drop area buttons are available over the DockingManager ONLY.
								_documentPaneDropTargetBottomAsAnchorablePane.Visibility = System.Windows.Visibility.Collapsed;
								_documentPaneDropTargetLeftAsAnchorablePane.Visibility = System.Windows.Visibility.Collapsed;
								_documentPaneDropTargetRightAsAnchorablePane.Visibility = System.Windows.Visibility.Collapsed;
								_documentPaneDropTargetTopAsAnchorablePane.Visibility = System.Windows.Visibility.Collapsed;
							}
							else if (parentDocumentPaneGroup != null &&
								parentDocumentPaneGroup.Children.Where(c => c.IsVisible).Count() > 1)
							{
								int indexOfDocumentPane = parentDocumentPaneGroup.Children.Where(ch => ch.IsVisible).ToList().IndexOf(layoutDocumentPane);
								bool isFirstChild = indexOfDocumentPane == 0;
								bool isLastChild = indexOfDocumentPane == parentDocumentPaneGroup.ChildrenCount - 1;

								var manager = parentDocumentPaneGroup.Root.Manager;
								if (!manager.AllowMixedOrientation)
								{
									_documentPaneDropTargetBottomAsAnchorablePane.Visibility =
									parentDocumentPaneGroup.Orientation == Orientation.Vertical ?
										(isLastChild ? System.Windows.Visibility.Visible : System.Windows.Visibility.Hidden) :
										System.Windows.Visibility.Hidden;
									_documentPaneDropTargetTopAsAnchorablePane.Visibility =
										parentDocumentPaneGroup.Orientation == Orientation.Vertical ?
											(isFirstChild ? System.Windows.Visibility.Visible : System.Windows.Visibility.Hidden) :
											System.Windows.Visibility.Hidden;

									_documentPaneDropTargetLeftAsAnchorablePane.Visibility =
										parentDocumentPaneGroup.Orientation == Orientation.Horizontal ?
											(isFirstChild ? System.Windows.Visibility.Visible : System.Windows.Visibility.Hidden) :
											System.Windows.Visibility.Hidden;

									_documentPaneDropTargetRightAsAnchorablePane.Visibility =
										parentDocumentPaneGroup.Orientation == Orientation.Horizontal ?
											(isLastChild ? System.Windows.Visibility.Visible : System.Windows.Visibility.Hidden) :
											System.Windows.Visibility.Hidden;
								}
								else
								{
									_documentPaneDropTargetBottomAsAnchorablePane.Visibility = System.Windows.Visibility.Visible;
									_documentPaneDropTargetLeftAsAnchorablePane.Visibility = System.Windows.Visibility.Visible;
									_documentPaneDropTargetRightAsAnchorablePane.Visibility = System.Windows.Visibility.Visible;
									_documentPaneDropTargetTopAsAnchorablePane.Visibility = System.Windows.Visibility.Visible;
								}
							}
							else
							{
								_documentPaneDropTargetBottomAsAnchorablePane.Visibility = System.Windows.Visibility.Visible;
								_documentPaneDropTargetLeftAsAnchorablePane.Visibility = System.Windows.Visibility.Visible;
								_documentPaneDropTargetRightAsAnchorablePane.Visibility = System.Windows.Visibility.Visible;
								_documentPaneDropTargetTopAsAnchorablePane.Visibility = System.Windows.Visibility.Visible;
							}
						}
						else
						{
							// Showing a drop target structure with 5 centered star like buttons.
							areaElement = _gridDocumentPaneDropTargets;
							var dropAreaDocumentPaneGroup = area as DropArea<LayoutDocumentPaneControl>;
							var layoutDocumentPane = dropAreaDocumentPaneGroup.AreaElement.Model as LayoutDocumentPane;
							var parentDocumentPaneGroup = layoutDocumentPane.Parent as LayoutDocumentPaneGroup;
							if (layoutDocumentPane.Root.Manager != floatingWindowManager)
							{
								_visibleAreas.Remove(area);
								return;
							}

							SetDropTargetIntoVisibility(layoutDocumentPane);

							if (parentDocumentPaneGroup != null &&
								parentDocumentPaneGroup.Children.Where(c => c.IsVisible).Count() > 1)
							{
								var manager = parentDocumentPaneGroup.Root.Manager;
								if (!manager.AllowMixedOrientation)
								{
									_documentPaneDropTargetLeft.Visibility = parentDocumentPaneGroup.Orientation == Orientation.Horizontal ? Visibility.Visible : Visibility.Hidden;
									_documentPaneDropTargetRight.Visibility = parentDocumentPaneGroup.Orientation == Orientation.Horizontal ? Visibility.Visible : Visibility.Hidden;
									_documentPaneDropTargetTop.Visibility = parentDocumentPaneGroup.Orientation == Orientation.Vertical ? Visibility.Visible : Visibility.Hidden;
									_documentPaneDropTargetBottom.Visibility = parentDocumentPaneGroup.Orientation == Orientation.Vertical ? Visibility.Visible : Visibility.Hidden;
								}
								else
								{
									_documentPaneDropTargetLeft.Visibility = Visibility.Visible;
									_documentPaneDropTargetRight.Visibility = Visibility.Visible;
									_documentPaneDropTargetTop.Visibility = Visibility.Visible;
									_documentPaneDropTargetBottom.Visibility = Visibility.Visible;
								}
							}
							else if (parentDocumentPaneGroup == null &&
								layoutDocumentPane != null &&
								layoutDocumentPane.ChildrenCount == 0)
							{
								_documentPaneDropTargetLeft.Visibility = Visibility.Hidden;
								_documentPaneDropTargetRight.Visibility = Visibility.Hidden;
								_documentPaneDropTargetTop.Visibility = Visibility.Hidden;
								_documentPaneDropTargetBottom.Visibility = Visibility.Hidden;
							}
							else
							{
								_documentPaneDropTargetLeft.Visibility = Visibility.Visible;
								_documentPaneDropTargetRight.Visibility = Visibility.Visible;
								_documentPaneDropTargetTop.Visibility = Visibility.Visible;
								_documentPaneDropTargetBottom.Visibility = Visibility.Visible;
							}
						}
					}

					break;
			}

			if (areaElement == null)
				return;
			Canvas.SetLeft(areaElement, area.DetectionRect.Left - Left);
			Canvas.SetTop(areaElement, area.DetectionRect.Top - Top);
			areaElement.Width = area.DetectionRect.Width;
			areaElement.Height = area.DetectionRect.Height;
			areaElement.Visibility = System.Windows.Visibility.Visible;
		}

		/// <inheritdoc/>
		void IOverlayWindow.DragLeave(IDropArea area)
		{
			_visibleAreas.Remove(area);

			FrameworkElement areaElement;
			switch (area.Type)
			{
				case DropAreaType.DockingManager:
					areaElement = _gridDockingManagerDropTargets;
					break;

				case DropAreaType.AnchorablePane:
					areaElement = _gridAnchorablePaneDropTargets;
					break;

				case DropAreaType.DocumentPaneGroup:
					areaElement = _gridDocumentPaneDropTargets;
					break;

				case DropAreaType.DocumentPane:
				default:
					{
						bool isDraggingAnchorables = _floatingWindow.Model is LayoutAnchorableFloatingWindow;
						if (isDraggingAnchorables && _gridDocumentPaneFullDropTargets != null)
							areaElement = _gridDocumentPaneFullDropTargets;
						else
							areaElement = _gridDocumentPaneDropTargets;
					}

					break;
			}

			areaElement.Visibility = System.Windows.Visibility.Hidden;
		}

		/// <inheritdoc/>
		void IOverlayWindow.DragEnter(IDropTarget target)
		{
			var previewBoxPath = target.GetPreviewPath(this, _floatingWindow.Model as LayoutFloatingWindow);
			if (previewBoxPath != null)
			{
				_previewBox.Data = previewBoxPath;
				_previewBox.Visibility = System.Windows.Visibility.Visible;
			}
		}

		/// <inheritdoc/>
		void IOverlayWindow.DragLeave(IDropTarget target)
		{
			_previewBox.Visibility = System.Windows.Visibility.Hidden;
		}

		/// <inheritdoc/>
		void IOverlayWindow.DragDrop(IDropTarget target)
		{
			target.Drop(_floatingWindow.Model as LayoutFloatingWindow);
		}

		private Rect ClipToOverlayBounds(Rect screenArea)
		{
			if (screenArea.IsEmpty)
				return Rect.Empty;

			var overlayBounds = new Rect(Left, Top, ActualWidth, ActualHeight);
			screenArea.Intersect(overlayBounds);
			return screenArea;
		}
	}
}