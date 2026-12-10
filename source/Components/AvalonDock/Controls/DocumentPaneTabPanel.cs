using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Media;
using AvalonDock.Layout;

namespace AvalonDock.Controls
{
	/// <summary>
	/// Represents the document Pane Tab Panel.
	/// </summary>
	public class DocumentPaneTabPanel : Panel
	{
		/// <summary><see cref="WrapTabs"/> dependency property.</summary>
		public static readonly DependencyProperty WrapTabsProperty = DependencyProperty.Register(nameof(WrapTabs), typeof(bool), typeof(DocumentPaneTabPanel),
			new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsArrange));

		/// <summary>
		/// Gets or sets a value indicating whether gets or sets whether tabs wrap onto additional rows when they do not fit within the available width.
		/// </summary>
		public bool WrapTabs
		{
			get => (bool)GetValue(WrapTabsProperty);
			set => SetValue(WrapTabsProperty, value);
		}

		/// <summary><see cref="PinnedTabsInSeparateRow"/> dependency property.</summary>
		public static readonly DependencyProperty PinnedTabsInSeparateRowProperty = DependencyProperty.Register(nameof(PinnedTabsInSeparateRow), typeof(bool), typeof(DocumentPaneTabPanel),
			new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsArrange));

		/// <summary><see cref="TabsPlacement"/> dependency property.</summary>
		public static readonly DependencyProperty TabsPlacementProperty = DependencyProperty.Register(nameof(TabsPlacement), typeof(Dock), typeof(DocumentPaneTabPanel),
			new FrameworkPropertyMetadata(Dock.Top, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsArrange));

		// Pinning a tab that is already in front does not reorder the children, so the number of
		// pinned tabs is what tells the panel that its rows have changed.
		private static readonly DependencyProperty PinnedTabsCountProperty = DependencyProperty.Register("PinnedTabsCount", typeof(int), typeof(DocumentPaneTabPanel),
			new FrameworkPropertyMetadata(0, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsArrange));

		// Marking the last tab as the preview does not reorder the children either, and not every theme
		// draws the preview tab differently.
		private static readonly DependencyProperty PreviewTabProperty = DependencyProperty.Register("PreviewTab", typeof(object), typeof(DocumentPaneTabPanel),
			new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsArrange));

		/// <summary>
		/// Initializes a new instance of the <see cref="DocumentPaneTabPanel"/> class.
		/// </summary>
		public DocumentPaneTabPanel()
		{
			this.FlowDirection = System.Windows.FlowDirection.LeftToRight;
		}

		/// <summary>
		/// Gets or sets a value indicating whether the pinned tabs are shown in rows of their own, above the other tabs.
		/// Unless a value is set, it follows <see cref="DockingManager.DocumentPinnedTabsInSeparateRow"/>.
		/// </summary>
		public bool PinnedTabsInSeparateRow
		{
			get => (bool)GetValue(PinnedTabsInSeparateRowProperty);
			set => SetValue(PinnedTabsInSeparateRowProperty, value);
		}

		/// <summary>
		/// Gets or sets the side of the document pane the panel is on. On the left or the right the tabs are
		/// listed one below the other, each as wide as the panel; otherwise they are laid out in rows.
		/// A theme whose pane template can put the panel on a side binds this to
		/// <see cref="DockingManager.DocumentTabsPlacement"/>.
		/// </summary>
		public Dock TabsPlacement
		{
			get => (Dock)GetValue(TabsPlacementProperty);
			set => SetValue(TabsPlacementProperty, value);
		}

		/// <summary><see cref="ListSort"/> dependency property.</summary>
		public static readonly DependencyProperty ListSortProperty = DependencyProperty.Register(nameof(ListSort), typeof(DocumentTabListSort), typeof(DocumentPaneTabPanel),
			new FrameworkPropertyMetadata(DocumentTabListSort.None, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsArrange));

		/// <summary>
		/// Gets or sets the order of the tabs in a list on a side. Unless a value is set, it follows
		/// <see cref="DockingManager.DocumentTabListSort"/>.
		/// </summary>
		public DocumentTabListSort ListSort
		{
			get => (DocumentTabListSort)GetValue(ListSortProperty);
			set => SetValue(ListSortProperty, value);
		}

		/// <summary><see cref="GroupList"/> dependency property.</summary>
		public static readonly DependencyProperty GroupListProperty = DependencyProperty.Register(nameof(GroupList), typeof(bool), typeof(DocumentPaneTabPanel),
			new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsArrange));

		/// <summary>
		/// Gets or sets a value indicating whether the tabs in a list on a side are grouped by
		/// <see cref="LayoutContent.TabGroup"/>. Unless a value is set, it follows <see cref="DockingManager.GroupDocumentTabList"/>.
		/// </summary>
		public bool GroupList
		{
			get => (bool)GetValue(GroupListProperty);
			set => SetValue(GroupListProperty, value);
		}

		/// <summary><see cref="GroupHeaderForeground"/> dependency property.</summary>
		public static readonly DependencyProperty GroupHeaderForegroundProperty = DependencyProperty.Register(nameof(GroupHeaderForeground), typeof(Brush), typeof(DocumentPaneTabPanel),
			new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

		/// <summary>
		/// Gets or sets the brush of the group headers the panel draws in a grouped list (<see cref="GroupList"/>).
		/// Without a value the headers use the text color the panel inherits.
		/// </summary>
		public Brush GroupHeaderForeground
		{
			get => (Brush)GetValue(GroupHeaderForegroundProperty);
			set => SetValue(GroupHeaderForegroundProperty, value);
		}

		/// <summary>
		/// Gets the group headers the list shows at the moment, each with its bounds in the panel, from top to bottom.
		/// Empty unless the panel lists grouped tabs on a side.
		/// </summary>
		public IReadOnlyList<KeyValuePair<string, Rect>> ListGroupHeaders => _groupHeaders.ToList();

		private readonly List<KeyValuePair<string, Rect>> _groupHeaders = new List<KeyValuePair<string, Rect>>();

		// What an ordered list reads from a tab's content. Bound on each tab so that a change of either
		// lays the list out again; the values themselves are read from the content.
		private static readonly DependencyProperty ListTitleProperty = DependencyProperty.RegisterAttached("ListTitle", typeof(string), typeof(DocumentPaneTabPanel),
			new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsParentMeasure | FrameworkPropertyMetadataOptions.AffectsParentArrange));

		private static readonly DependencyProperty ListGroupProperty = DependencyProperty.RegisterAttached("ListGroup", typeof(string), typeof(DocumentPaneTabPanel),
			new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsParentMeasure | FrameworkPropertyMetadataOptions.AffectsParentArrange));

		private bool IsTabList => TabsPlacement == Dock.Left || TabsPlacement == Dock.Right;

		/// <summary><see cref="MinTabWidth"/> dependency property.</summary>
		public static readonly DependencyProperty MinTabWidthProperty = DependencyProperty.Register(nameof(MinTabWidth), typeof(double), typeof(DocumentPaneTabPanel),
			new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsArrange));

		/// <summary>
		/// Gets or sets the least width of a tab above the documents. Unless a value is set, it follows
		/// <see cref="DockingManager.DocumentTabMinWidth"/>. The tabs of a list on the left or the right are not limited.
		/// </summary>
		public double MinTabWidth
		{
			get => (double)GetValue(MinTabWidthProperty);
			set => SetValue(MinTabWidthProperty, value);
		}

		/// <summary><see cref="MaxTabWidth"/> dependency property.</summary>
		public static readonly DependencyProperty MaxTabWidthProperty = DependencyProperty.Register(nameof(MaxTabWidth), typeof(double), typeof(DocumentPaneTabPanel),
			new FrameworkPropertyMetadata(double.PositiveInfinity, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsArrange));

		/// <summary>
		/// Gets or sets the greatest width of a tab above the documents. Unless a value is set, it follows
		/// <see cref="DockingManager.DocumentTabMaxWidth"/>. A value below <see cref="MinTabWidth"/> counts as that width.
		/// </summary>
		public double MaxTabWidth
		{
			get => (double)GetValue(MaxTabWidthProperty);
			set => SetValue(MaxTabWidthProperty, value);
		}

		private bool IsOrderedTabList => IsTabList && (GroupList || ListSort != DocumentTabListSort.None);

		/// <inheritdoc/>
		protected override void OnInitialized(EventArgs e)
		{
			base.OnInitialized(e);

			// The panel sits in the template of a LayoutDocumentPaneControl, in every theme. Its templated
			// parent is known by now, and is bound as the source because it is not a property a binding
			// could follow.
			if (TemplatedParent == null) return;
			if (ReadLocalValue(PinnedTabsInSeparateRowProperty) == DependencyProperty.UnsetValue)
				SetBinding(PinnedTabsInSeparateRowProperty, new Binding("Model.Root.Manager.DocumentPinnedTabsInSeparateRow") { Source = TemplatedParent });
			SetBinding(PinnedTabsCountProperty, new Binding("Model.PinnedChildrenCount") { Source = TemplatedParent });
			SetBinding(PreviewTabProperty, new Binding("Model.PreviewChild") { Source = TemplatedParent });
			if (ReadLocalValue(MinTabWidthProperty) == DependencyProperty.UnsetValue)
				SetBinding(MinTabWidthProperty, new Binding("Model.Root.Manager.DocumentTabMinWidth") { Source = TemplatedParent, FallbackValue = 0.0 });
			if (ReadLocalValue(MaxTabWidthProperty) == DependencyProperty.UnsetValue)
				SetBinding(MaxTabWidthProperty, new Binding("Model.Root.Manager.DocumentTabMaxWidth") { Source = TemplatedParent, FallbackValue = double.PositiveInfinity });
			if (ReadLocalValue(ListSortProperty) == DependencyProperty.UnsetValue)
				SetBinding(ListSortProperty, new Binding("Model.Root.Manager.DocumentTabListSort") { Source = TemplatedParent, FallbackValue = DocumentTabListSort.None });
			if (ReadLocalValue(GroupListProperty) == DependencyProperty.UnsetValue)
				SetBinding(GroupListProperty, new Binding("Model.Root.Manager.GroupDocumentTabList") { Source = TemplatedParent, FallbackValue = false });
		}

		/// <inheritdoc/>
		protected override Size MeasureOverride(Size availableSize)
		{
			ApplyTabWidthLimits();
			DescribeTabGroups();

			if (IsTabList)
				return MeasureTabList(availableSize);

			if (WrapTabs)
				return MeasureWrappedTabs(availableSize);

			Size desideredSize = new Size();
			foreach (FrameworkElement child in Children)
			{
				child.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
				desideredSize.Width += child.DesiredSize.Width;

				desideredSize.Height = Math.Max(desideredSize.Height, child.DesiredSize.Height);
			}

			if (SplitPinnedTabs(out var pinnedTabs, out var otherTabs))
			{
				var pinnedSize = MeasurePinnedRows(pinnedTabs, availableSize.Width);
				desideredSize = new Size(
					Math.Max(pinnedSize.Width, otherTabs.Sum(tab => tab.DesiredSize.Width)),
					pinnedSize.Height + otherTabs.Max(tab => tab.DesiredSize.Height));
			}

			return new Size(Math.Min(desideredSize.Width, availableSize.Width), desideredSize.Height);
		}

		// The widths a tab had before the panel limited it, kept so that they come back with the limits gone.
		private static readonly DependencyProperty OwnWidthLimitsProperty = DependencyProperty.RegisterAttached("OwnWidthLimits", typeof(Size?), typeof(DocumentPaneTabPanel),
			new FrameworkPropertyMetadata(null));

		// The limits are given to the tabs themselves, so that every layout below measures and arranges
		// tabs that already have them. Without limits, and in a list on a side, where every tab is as wide
		// as the list, a tab keeps the widths its style or its host gave it.
		private void ApplyTabWidthLimits()
		{
			var min = MinTabWidth;
			var max = Math.Max(MaxTabWidth, min);
			var limited = !IsTabList && (min > 0.0 || !double.IsPositiveInfinity(max));
			foreach (UIElement child in Children)
			{
				if (!(child is FrameworkElement tab)) continue;
				var own = (Size?)tab.GetValue(OwnWidthLimitsProperty);
				if (!limited)
				{
					if (own == null) continue;
					tab.SetCurrentValue(MinWidthProperty, own.Value.Width);
					tab.SetCurrentValue(MaxWidthProperty, own.Value.Height);
					tab.ClearValue(OwnWidthLimitsProperty);
					continue;
				}

				if (own == null) tab.SetValue(OwnWidthLimitsProperty, (Size?)new Size(tab.MinWidth, tab.MaxWidth));
				if (tab.MinWidth != min) tab.SetCurrentValue(MinWidthProperty, min);
				if (tab.MaxWidth != max) tab.SetCurrentValue(MaxWidthProperty, max);
			}
		}

		/// <inheritdoc/>
		protected override Size ArrangeOverride(Size finalSize)
		{
			var arranged = ArrangeTabs(finalSize);
			ArrangeAgainForHiddenSelectedTab();
			return arranged;
		}

		private Size ArrangeTabs(Size finalSize)
		{
			if (IsOrderedTabList)
			{
				ArrangeOrderedTabList(VisibleTabs(), finalSize);
				return finalSize;
			}

			if (_groupHeaders.Count > 0)
			{
				_groupHeaders.Clear();
				InvalidateVisual();
			}

			if (IsTabList)
				return ArrangeTabList(VisibleTabs(), finalSize) ? finalSize : ArrangeTabs(finalSize);

			if (WrapTabs)
				return ArrangeWrappedTabs(finalSize);

			bool arranged;
			if (SplitPinnedTabs(out var pinnedTabs, out var otherTabs))
			{
				// The pinned tabs have rows of their own, in which they are all shown; the other tabs
				// follow below, laid out as they would be without pinned tabs.
				var top = ArrangePinnedRows(pinnedTabs, finalSize.Width);
				arranged = ArrangeTabLine(otherTabs, top, finalSize.Width, Math.Max(finalSize.Height - top, 0.0));
			}
			else
			{
				arranged = ArrangeTabLine(VisibleTabs(), 0.0, finalSize.Width, finalSize.Height);
			}

			return arranged ? finalSize : ArrangeTabs(finalSize);
		}

		// The selected tab this panel last asked another arrange pass for.
		private LayoutContent _hiddenSelectedContent;

		/// <summary>
		/// A selected tab is only brought to the front once it is hidden, so the pass that hides a
		/// tab which was shown until then (a width limit made the tabs wider) leaves it hidden.
		/// Another pass is asked for, once for each tab: a tab that cannot be brought forward, because
		/// it is in front already and still does not fit, does not make the panel arrange forever.
		/// </summary>
		private void ArrangeAgainForHiddenSelectedTab()
		{
			LayoutContent hiddenSelected = null;
			foreach (UIElement child in Children)
			{
				if (child.Visibility != Visibility.Hidden) continue;
				if ((child as ContentControl)?.Content is LayoutContent content && content.IsSelected)
				{
					hiddenSelected = content;
					break;
				}
			}

			if (hiddenSelected != null && !ReferenceEquals(hiddenSelected, _hiddenSelectedContent))
				Dispatcher.BeginInvoke(new Action(InvalidateArrange), System.Windows.Threading.DispatcherPriority.Loaded);
			_hiddenSelectedContent = hiddenSelected;
		}

		private List<UIElement> VisibleTabs() => Children.Cast<UIElement>().Where(ch => ch.Visibility != System.Windows.Visibility.Collapsed).ToList();

		/// <summary>
		/// Separates the pinned tabs from the others when they are shown in rows of their own, which
		/// needs tabs of both kinds.
		/// </summary>
		private bool SplitPinnedTabs(out List<UIElement> pinnedTabs, out List<UIElement> otherTabs)
		{
			pinnedTabs = null;
			otherTabs = null;
			if (!PinnedTabsInSeparateRow) return false;

			var tabs = VisibleTabs().ToLookup(tab => (tab as ContentControl)?.Content is LayoutContent content && content.IsPinned);
			if (!tabs[true].Any() || !tabs[false].Any()) return false;
			pinnedTabs = tabs[true].ToList();
			otherTabs = tabs[false].ToList();
			return true;
		}

		/// <summary>
		/// Lays out the pinned tabs in as many rows as they need for all of them to be shown.
		/// </summary>
		/// <param name="tabs">The pinned tabs, already measured.</param>
		/// <param name="width">The width of a row.</param>
		/// <param name="place">Called with each tab and its place, or <see langword="null"/> to measure only.</param>
		/// <returns>The width of the widest row and the bottom of the last one.</returns>
		private static Size LayOutPinnedRows(List<UIElement> tabs, double width, Action<UIElement, Rect> place)
		{
			var rowWidth = 0.0;
			var rowHeight = 0.0;
			var widest = 0.0;
			var top = 0.0;
			foreach (var tab in tabs)
			{
				var size = tab.DesiredSize;
				if (rowWidth > 0.0 && rowWidth + size.Width > width)
				{
					top += rowHeight;
					rowWidth = 0.0;
					rowHeight = 0.0;
				}

				place?.Invoke(tab, new Rect(rowWidth, top, size.Width, size.Height));
				rowWidth += size.Width;
				rowHeight = Math.Max(rowHeight, size.Height);
				widest = Math.Max(widest, rowWidth);
			}

			return new Size(widest, top + rowHeight);
		}

		private static Size MeasurePinnedRows(List<UIElement> tabs, double width) => LayOutPinnedRows(tabs, width, null);

		private static double ArrangePinnedRows(List<UIElement> tabs, double width)
		{
			return LayOutPinnedRows(tabs, width, (tab, place) =>
			{
				tab.Visibility = System.Windows.Visibility.Visible;
				tab.Arrange(place);
			}).Height;
		}

		/// <summary>
		/// Arranges tabs on one line and hides those that do not fit.
		/// </summary>
		/// <returns><see langword="false"/> when the children were reordered to bring the selected tab
		/// into view, so the panel has to be arranged again.</returns>
		private static bool ArrangeTabLine(List<UIElement> visibleChildren, double top, double width, double height)
		{
			// The preview tab is always shown, at the far end of the line: the other tabs share what
			// is left of the width.
			var previewTab = visibleChildren.OfType<TabItem>().LastOrDefault(tab => tab.Content is LayoutContent content && content.IsPreview);
			var previewWidth = previewTab == null ? 0.0 : Math.Min(previewTab.DesiredSize.Width, width);
			var tabsWidth = width - previewWidth;
			if (previewTab != null)
			{
				previewTab.Visibility = System.Windows.Visibility.Visible;
				previewTab.Arrange(new Rect(tabsWidth, top, previewWidth, height));
			}

			var offset = 0.0;
			var skipAllOthers = false;
			foreach (TabItem doc in visibleChildren)
			{
				if (ReferenceEquals(doc, previewTab)) continue;

				if (skipAllOthers || offset + doc.DesiredSize.Width > tabsWidth)
				{
					bool isLayoutContentSelected = false;
					var layoutContent = doc.Content as LayoutContent;

					if (layoutContent != null)
						isLayoutContentSelected = layoutContent.IsSelected;

					if (isLayoutContentSelected && !doc.IsVisible)
					{
						var parentContainer = layoutContent.Parent as ILayoutContainer;
						var parentSelector = layoutContent.Parent as ILayoutContentSelector;
						var parentPane = layoutContent.Parent as ILayoutPane;
						int contentIndex = parentSelector.IndexOf(layoutContent);

						// Pinned tabs stay in front: only a pinned tab may take the first place, any other
						// selected tab is brought to the front of the unpinned ones.
						var firstIndex = !layoutContent.IsPinned && parentPane is LayoutDocumentPane documentPane
							? documentPane.PinnedChildrenCount
							: 0;
						if (contentIndex > firstIndex &&
							parentContainer.ChildrenCount > 1)
						{
							parentPane.MoveChild(contentIndex, firstIndex);
							parentSelector.SelectedContentIndex = firstIndex;
							return false;
						}
					}

					doc.Visibility = System.Windows.Visibility.Hidden;
					skipAllOthers = true;
				}
				else
				{
					doc.Visibility = System.Windows.Visibility.Visible;
					doc.Arrange(new Rect(offset, top, doc.DesiredSize.Width, height));
					offset += doc.ActualWidth + doc.Margin.Left + doc.Margin.Right;
				}
			}

			return true;
		}

		private Size MeasureTabList(Size availableSize)
		{
			foreach (UIElement child in Children)
				child.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));

			var tabs = VisibleTabs();
			var width = tabs.Count == 0 ? 0.0 : tabs.Max(tab => tab.DesiredSize.Width);
			var height = tabs.Sum(tab => tab.DesiredSize.Height);
			if (IsOrderedTabList)
			{
				FollowListKeys();
				height += OrderedListRows(tabs, out _).Count(row => row.Value == null) * GroupHeaderHeight();
			}

			return new Size(Math.Min(width, availableSize.Width), Math.Min(height, availableSize.Height));
		}

		/// <summary>
		/// Arranges tabs one below the other, each as wide as the panel, and hides those that do not fit.
		/// </summary>
		/// <returns><see langword="false"/> when the children were reordered to bring the selected tab
		/// into view, so the panel has to be arranged again.</returns>
		private static bool ArrangeTabList(List<UIElement> visibleChildren, Size finalSize)
		{
			// The preview tab is always shown, below the tabs that fit above it.
			var previewTab = visibleChildren.LastOrDefault(tab => ContentOf(tab)?.IsPreview == true);
			var previewHeight = previewTab == null ? 0.0 : Math.Min(previewTab.DesiredSize.Height, finalSize.Height);
			var tabsHeight = finalSize.Height - previewHeight;

			var offset = 0.0;
			var skipAllOthers = false;
			foreach (var tab in visibleChildren)
			{
				if (ReferenceEquals(tab, previewTab)) continue;

				if (skipAllOthers || offset + tab.DesiredSize.Height > tabsHeight)
				{
					// As on a line of tabs: a selected tab that is hidden is brought to the front of the
					// tabs it belongs to, the pinned ones or the others.
					var content = ContentOf(tab);
					if (content != null && content.IsSelected && !tab.IsVisible && content.Parent is LayoutDocumentPane pane)
					{
						var index = pane.Children.IndexOf(content);
						var firstIndex = content.IsPinned ? 0 : pane.PinnedChildrenCount;
						if (index > firstIndex && pane.ChildrenCount > 1)
						{
							pane.MoveChild(index, firstIndex);
							pane.SelectedContentIndex = firstIndex;
							return false;
						}
					}

					tab.Visibility = Visibility.Hidden;
					skipAllOthers = true;
				}
				else
				{
					tab.Visibility = Visibility.Visible;
					tab.Arrange(new Rect(0.0, offset, finalSize.Width, tab.DesiredSize.Height));
					offset += tab.DesiredSize.Height;
				}
			}

			if (previewTab != null)
			{
				previewTab.Visibility = Visibility.Visible;
				previewTab.Arrange(new Rect(0.0, offset, finalSize.Width, previewHeight));
			}

			return true;
		}

		// The group the panel gave a tab as its help text, kept to tell it from a text of the host.
		private static readonly DependencyProperty GroupHelpTextProperty = DependencyProperty.RegisterAttached("GroupHelpText", typeof(string), typeof(DocumentPaneTabPanel),
			new FrameworkPropertyMetadata(null));

		/// <summary>
		/// The group headers are drawn and have no element of their own, so assistive technology learns the
		/// group of a tab from the tab: the name is its help text, unless the host or a style gave it one.
		/// </summary>
		private void DescribeTabGroups()
		{
			foreach (UIElement child in Children)
			{
				if (!(child is FrameworkElement tab)) continue;

				var content = ContentOf(tab);
				var group = IsTabList && GroupList && content != null && !content.IsPinned && !content.IsPreview && !string.IsNullOrEmpty(content.TabGroup)
					? content.TabGroup
					: null;
				var given = (string)tab.GetValue(GroupHelpTextProperty);
				if (given != null && !Equals(tab.ReadLocalValue(AutomationProperties.HelpTextProperty), given))
				{
					// The host has set a text of its own since.
					tab.ClearValue(GroupHelpTextProperty);
					given = null;
				}

				if (group == given) continue;
				if (group == null)
				{
					tab.ClearValue(AutomationProperties.HelpTextProperty);
					tab.ClearValue(GroupHelpTextProperty);
				}
				else if (given != null || DependencyPropertyHelper.GetValueSource(tab, AutomationProperties.HelpTextProperty).BaseValueSource == BaseValueSource.Default)
				{
					tab.SetValue(AutomationProperties.HelpTextProperty, group);
					tab.SetValue(GroupHelpTextProperty, group);
				}
			}
		}

		private void FollowListKeys()
		{
			foreach (UIElement child in Children)
			{
				if (!(child is FrameworkElement tab) || BindingOperations.GetBindingExpression(tab, ListTitleProperty) != null) continue;
				var content = ContentOf(tab);
				if (content == null) continue;
				tab.SetBinding(ListTitleProperty, new Binding(nameof(LayoutContent.Title)) { Source = content });
				tab.SetBinding(ListGroupProperty, new Binding(nameof(LayoutContent.TabGroup)) { Source = content });
			}
		}

		/// <summary>
		/// The rows of an ordered list from top to bottom, without the preview tab: a row with a tab, or a group
		/// header (a null value, the group's name as the key). Pinned tabs come first as they are, then the other
		/// tabs, sorted and grouped as the options say; tabs without a group come before the groups.
		/// </summary>
		private List<KeyValuePair<string, UIElement>> OrderedListRows(List<UIElement> tabs, out UIElement previewTab)
		{
			var preview = tabs.LastOrDefault(tab => ContentOf(tab)?.IsPreview == true);
			previewTab = preview;
			var rows = new List<KeyValuePair<string, UIElement>>();
			var others = new List<UIElement>();
			foreach (var tab in tabs)
			{
				if (ReferenceEquals(tab, preview)) continue;
				if (ContentOf(tab)?.IsPinned == true) rows.Add(new KeyValuePair<string, UIElement>(null, tab));
				else others.Add(tab);
			}

			// OrderBy and GroupBy keep the pane's order among tabs that compare equal.
			IEnumerable<UIElement> ordered = others;
			if (ListSort == DocumentTabListSort.Alphabetical)
				ordered = others.OrderBy(tab => ContentOf(tab)?.Title ?? string.Empty, StringComparer.CurrentCultureIgnoreCase);

			if (!GroupList)
			{
				rows.AddRange(ordered.Select(tab => new KeyValuePair<string, UIElement>(null, tab)));
				return rows;
			}

			var groups = ordered
				.GroupBy(tab => ContentOf(tab)?.TabGroup ?? string.Empty, StringComparer.CurrentCultureIgnoreCase)
				.OrderBy(group => group.Key.Length == 0 ? 0 : 1)
				.ThenBy(group => group.Key, StringComparer.CurrentCultureIgnoreCase);
			foreach (var group in groups)
			{
				if (group.Key.Length > 0) rows.Add(new KeyValuePair<string, UIElement>(group.Key, null));
				rows.AddRange(group.Select(tab => new KeyValuePair<string, UIElement>(null, tab)));
			}

			return rows;
		}

		/// <summary>
		/// Arranges a sorted or grouped list. The rows keep their order, so when the selected tab would not
		/// fit, the list starts at the first row from which it does instead of moving the tab to the front.
		/// </summary>
		private void ArrangeOrderedTabList(List<UIElement> visibleChildren, Size finalSize)
		{
			var rows = OrderedListRows(visibleChildren, out var previewTab);
			var headerHeight = GroupHeaderHeight();
			var heights = rows.Select(row => row.Value == null ? headerHeight : row.Value.DesiredSize.Height).ToList();
			var previewHeight = previewTab == null ? 0.0 : Math.Min(previewTab.DesiredSize.Height, finalSize.Height);
			var tabsHeight = finalSize.Height - previewHeight;

			var first = 0;
			var selected = rows.FindIndex(row => row.Value != null && ContentOf(row.Value)?.IsSelected == true);
			if (selected > 0)
			{
				var used = heights.Take(selected + 1).Sum();
				while (first < selected && used > tabsHeight)
					used -= heights[first++];
			}

			_groupHeaders.Clear();
			var offset = 0.0;
			var full = false;
			for (var i = 0; i < rows.Count; i++)
			{
				var tab = rows[i].Value;
				// Rows above the first one take no space, so they cannot fill the list either.
				if (i >= first) full = full || offset + heights[i] > tabsHeight;
				if (i < first || full)
				{
					if (tab != null) tab.Visibility = Visibility.Hidden;
					continue;
				}

				var bounds = new Rect(0.0, offset, finalSize.Width, heights[i]);
				if (tab == null)
				{
					_groupHeaders.Add(new KeyValuePair<string, Rect>(rows[i].Key, bounds));
				}
				else
				{
					tab.Visibility = Visibility.Visible;
					tab.Arrange(bounds);
				}

				offset += heights[i];
			}

			if (previewTab != null)
			{
				previewTab.Visibility = Visibility.Visible;
				previewTab.Arrange(new Rect(0.0, offset, finalSize.Width, previewHeight));
			}

			InvalidateVisual();
		}

		private FormattedText GroupHeaderText(string text, double maxWidth)
		{
			var typeface = new Typeface(TextElement.GetFontFamily(this), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);
			var brush = GroupHeaderForeground ?? TextElement.GetForeground(this) ?? Brushes.Black;
			var formatted = new FormattedText(text, System.Globalization.CultureInfo.CurrentUICulture, System.Windows.FlowDirection.LeftToRight, typeface,
				TextElement.GetFontSize(this), brush, VisualTreeHelper.GetDpi(this).PixelsPerDip)
			{
				MaxLineCount = 1,
				Trimming = TextTrimming.CharacterEllipsis,
			};
			if (maxWidth > 0) formatted.MaxTextWidth = maxWidth;
			return formatted;
		}

		private double GroupHeaderHeight() => Math.Ceiling(GroupHeaderText("Ag", 0.0).Height) + 8.0;

		/// <inheritdoc/>
		protected override void OnRender(DrawingContext dc)
		{
			base.OnRender(dc);
			foreach (var header in _groupHeaders)
			{
				var text = GroupHeaderText(header.Key, Math.Max(header.Value.Width - 12.0, 1.0));
				dc.DrawText(text, new Point(header.Value.X + 6.0, header.Value.Y + Math.Max((header.Value.Height - text.Height) / 2.0, 0.0)));
			}
		}

		private static LayoutContent ContentOf(UIElement tab) => (tab as ContentControl)?.Content as LayoutContent;

		private Size MeasureWrappedTabs(Size availableSize)
		{
			double rowWidth = 0;
			double rowHeight = 0;
			double desiredWidth = 0;
			double desiredHeight = 0;
			var availableWidth = availableSize.Width;

			foreach (FrameworkElement child in Children.Cast<FrameworkElement>().Where(child => child.Visibility != Visibility.Collapsed))
			{
				child.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
				var childSize = child.DesiredSize;

				if (!double.IsPositiveInfinity(availableWidth) && rowWidth > 0 && rowWidth + childSize.Width > availableWidth)
				{
					desiredWidth = Math.Max(desiredWidth, rowWidth);
					desiredHeight += rowHeight;
					rowWidth = 0;
					rowHeight = 0;
				}

				rowWidth += childSize.Width;
				rowHeight = Math.Max(rowHeight, childSize.Height);
			}

			desiredWidth = Math.Max(desiredWidth, rowWidth);
			desiredHeight += rowHeight;
			return new Size(Math.Min(desiredWidth, availableWidth), desiredHeight);
		}

		private Size ArrangeWrappedTabs(Size finalSize)
		{
			double offsetX = 0;
			double offsetY = 0;
			double rowHeight = 0;

			foreach (FrameworkElement child in Children.Cast<FrameworkElement>().Where(child => child.Visibility != Visibility.Collapsed))
			{
				var childSize = child.DesiredSize;
				if (offsetX > 0 && offsetX + childSize.Width > finalSize.Width)
				{
					offsetX = 0;
					offsetY += rowHeight;
					rowHeight = 0;
				}

				child.Visibility = Visibility.Visible;
				child.Arrange(new Rect(offsetX, offsetY, childSize.Width, childSize.Height));
				offsetX += childSize.Width;
				rowHeight = Math.Max(rowHeight, childSize.Height);
			}

			return finalSize;
		}

		/// <inheritdoc/>
		protected override void OnMouseLeave(System.Windows.Input.MouseEventArgs e)
		{
			// if (e.LeftButton == System.Windows.Input.MouseButtonState.Pressed &&
			//    LayoutDocumentTabItem.IsDraggingItem())
			// {
			//    var contentModel = LayoutDocumentTabItem.GetDraggingItem().Model;
			//    var manager = contentModel.Root.Manager;
			//    LayoutDocumentTabItem.ResetDraggingItem();
			//    System.Diagnostics.Trace.WriteLine("OnMouseLeave()");

			// manager.StartDraggingFloatingWindowForContent(contentModel);
			// }
			base.OnMouseLeave(e);
		}
	}
}