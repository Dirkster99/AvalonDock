using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using AvalonDock.Core;
using AvalonDock.Layout;

namespace AvalonDock
{
	/// <summary>
	/// Represents the layout Sync Bridge.
	/// </summary>
	internal sealed class LayoutSyncBridge
	{
		private readonly DockingManager _manager;
		private readonly IRootDock _rootDock;
		private ObservableCollection<object> _documentModels;
		private ObservableCollection<object> _anchorableModels;
		private bool _isSyncing;
		private readonly Dictionary<object, AnchorSide> _contentToSide = new Dictionary<object, AnchorSide>();
		private readonly HashSet<INotifyPropertyChanged> _tabColorSources = new HashSet<INotifyPropertyChanged>();
		private LayoutRoot _hookedLayout;

		/// <summary>
		/// Gets a read-only view of the content-to-side mapping populated during tree walk.
		/// </summary>
		internal IReadOnlyDictionary<object, AnchorSide> ContentToSideMap => _contentToSide;

		/// <summary>
		/// Initializes a new instance of the <see cref="LayoutSyncBridge"/> class.
		/// </summary>
		/// <param name="manager">The manager.</param>
		/// <param name="rootDock">The root Dock.</param>
		public LayoutSyncBridge(DockingManager manager, IRootDock rootDock)
		{
			_manager = manager ?? throw new ArgumentNullException(nameof(manager));
			_rootDock = rootDock ?? throw new ArgumentNullException(nameof(rootDock));
		}

		/// <summary>
		/// Executes the attach operation.
		/// </summary>
		public void Attach()
		{
			_documentModels = new ObservableCollection<object>();
			_anchorableModels = new ObservableCollection<object>();

			CollectDockables(_rootDock);

			_manager.DocumentsSource = _documentModels;
			_manager.AnchorablesSource = _anchorableModels;

			SyncWindowPolicyToWpf();
			SyncActiveContentToWpf();

			SubscribeToMvvm();
			SubscribeToWpf();

			_documentModels.CollectionChanged += OnModelsChanged;
			_anchorableModels.CollectionChanged += OnModelsChanged;
			SyncTabColorSources();
			HookLayout(_manager.Layout);
			ApplyTabColors();
		}

		/// <summary>
		/// Executes the detach operation.
		/// </summary>
		public void Detach()
		{
			UnsubscribeFromWpf();
			UnsubscribeFromMvvm();

			HookLayout(null);
			_documentModels.CollectionChanged -= OnModelsChanged;
			_anchorableModels.CollectionChanged -= OnModelsChanged;
			foreach (var source in _tabColorSources)
				source.PropertyChanged -= OnDockablePropertyChanged;
			_tabColorSources.Clear();

			_manager.DocumentsSource = null;
			_manager.AnchorablesSource = null;

			_contentToSide.Clear();
			_documentModels = null;
			_anchorableModels = null;
		}

		private void CollectDockables(IDockable node)
		{
			if (node is IDocumentDock docDock && docDock.VisibleDockables != null)
			{
				foreach (var child in docDock.VisibleDockables)
				{
					if (!_documentModels.Contains(child))
						_documentModels.Add(child);
				}

				SubscribeCollection(docDock.VisibleDockables, OnDocumentCollectionChanged);
			}
			else if (node is IToolDock toolDock && toolDock.VisibleDockables != null)
			{
				var side = AlignmentToAnchorSide(toolDock.Alignment);
				foreach (var child in toolDock.VisibleDockables)
				{
					_contentToSide[child] = side;
					if (!_anchorableModels.Contains(child))
						_anchorableModels.Add(child);
				}

				SubscribeCollection(toolDock.VisibleDockables, OnAnchorableCollectionChanged);
			}

			if (node is IDock dock && dock.VisibleDockables != null)
			{
				foreach (var child in dock.VisibleDockables)
				{
					if (child is IDock)
						CollectDockables(child);
				}
			}
		}

		private void SubscribeCollection(IList<IDockable> list, NotifyCollectionChangedEventHandler handler)
		{
			if (list is INotifyCollectionChanged ncc)
				ncc.CollectionChanged += handler;
		}

		private void UnsubscribeCollection(IList<IDockable> list, NotifyCollectionChangedEventHandler handler)
		{
			if (list is INotifyCollectionChanged ncc)
				ncc.CollectionChanged -= handler;
		}

		private void SubscribeToMvvm()
		{
			if (_rootDock is INotifyPropertyChanged npc)
				npc.PropertyChanged += OnRootDockPropertyChanged;
		}

		private void UnsubscribeFromMvvm()
		{
			if (_rootDock is INotifyPropertyChanged npc)
				npc.PropertyChanged -= OnRootDockPropertyChanged;

			UnsubscribeAllCollections(_rootDock);
		}

		private void UnsubscribeAllCollections(IDockable node)
		{
			if (node is IDocumentDock docDock && docDock.VisibleDockables != null)
				UnsubscribeCollection(docDock.VisibleDockables, OnDocumentCollectionChanged);
			else if (node is IToolDock toolDock && toolDock.VisibleDockables != null)
				UnsubscribeCollection(toolDock.VisibleDockables, OnAnchorableCollectionChanged);

			if (node is IDock dock && dock.VisibleDockables != null)
			{
				foreach (var child in dock.VisibleDockables)
				{
					if (child is IDock)
						UnsubscribeAllCollections(child);
				}
			}
		}

		private void SubscribeToWpf()
		{
			_manager.ActiveContentChanged += OnWpfActiveContentChanged;
			_manager.DocumentClosed += OnWpfDocumentClosed;
			_manager.LayoutChanged += OnWpfLayoutChanged;
		}

		private void UnsubscribeFromWpf()
		{
			_manager.ActiveContentChanged -= OnWpfActiveContentChanged;
			_manager.DocumentClosed -= OnWpfDocumentClosed;
			_manager.LayoutChanged -= OnWpfLayoutChanged;
		}

		/// <summary>
		/// Converts the color text of an <see cref="ITabColored"/> into the brush of <see cref="LayoutContent.TabColor"/>.
		/// </summary>
		/// <param name="text">Color text such as <c>"#4682B4"</c> or <c>"SteelBlue"</c>.</param>
		/// <returns>A frozen brush, or <see langword="null"/> when the text is empty or not a color.</returns>
		internal static Brush ToTabColorBrush(string text)
		{
			if (string.IsNullOrWhiteSpace(text))
				return null;

			try
			{
				var brush = new BrushConverter().ConvertFromInvariantString(text.Trim()) as Brush;
				if (brush != null && brush.CanFreeze)
					brush.Freeze();
				return brush;
			}
			catch (Exception ex) when (ex is FormatException || ex is NotSupportedException || ex is ArgumentException)
			{
				return null;
			}
		}

		/// <summary>Keeps the subscriptions to <see cref="ITabColored"/> models in step with the models handed to the manager.</summary>
		private void OnModelsChanged(object sender, NotifyCollectionChangedEventArgs e) => SyncTabColorSources();

		private void SyncTabColorSources()
		{
			var current = new HashSet<INotifyPropertyChanged>(
				_documentModels.Concat(_anchorableModels).OfType<ITabColored>().OfType<INotifyPropertyChanged>());

			foreach (var gone in _tabColorSources.Where(source => !current.Contains(source)).ToList())
			{
				gone.PropertyChanged -= OnDockablePropertyChanged;
				_tabColorSources.Remove(gone);
			}

			foreach (var source in current)
			{
				if (_tabColorSources.Add(source))
					source.PropertyChanged += OnDockablePropertyChanged;
			}
		}

		private void HookLayout(LayoutRoot layout)
		{
			if (_hookedLayout != null)
				_hookedLayout.ElementAdded -= OnLayoutElementAdded;

			_hookedLayout = layout;

			if (_hookedLayout != null)
				_hookedLayout.ElementAdded += OnLayoutElementAdded;
		}

		private void OnWpfLayoutChanged(object sender, EventArgs e)
		{
			HookLayout(_manager.Layout);
			ApplyTabColors();
		}

		/// <summary>
		/// Gives content the manager has just put into the layout the tab color of its model.
		/// </summary>
		/// <remarks>
		/// A model without a color leaves the content alone here, so a color the host binds through
		/// the <see cref="DockingManager.LayoutItemContainerStyle"/> survives; only a change of the
		/// model's <see cref="ITabColored.TabColor"/> clears it.
		/// </remarks>
		private void OnLayoutElementAdded(object sender, LayoutElementEventArgs e)
		{
			ApplyTabColor(e.Element as LayoutContent);
			if (e.Element is ILayoutContainer container)
			{
				foreach (var content in container.Descendents().OfType<LayoutContent>().ToList())
					ApplyTabColor(content);
			}
		}

		private void ApplyTabColors()
		{
			if (_manager.Layout == null)
				return;

			foreach (var content in _manager.Layout.Descendents().OfType<LayoutContent>().ToList())
				ApplyTabColor(content);
		}

		private static void ApplyTabColor(LayoutContent content)
		{
			if (content?.Content is ITabColored colored && !string.IsNullOrWhiteSpace(colored.TabColor))
				content.TabColor = ToTabColorBrush(colored.TabColor);
		}

		private void OnDockablePropertyChanged(object sender, PropertyChangedEventArgs e)
		{
			if (!string.IsNullOrEmpty(e.PropertyName) && e.PropertyName != nameof(ITabColored.TabColor))
				return;
			if (!(sender is ITabColored colored) || _manager.Layout == null)
				return;

			var brush = ToTabColorBrush(colored.TabColor);
			foreach (var content in _manager.Layout.Descendents().OfType<LayoutContent>().Where(c => c.Content == sender).ToList())
				content.TabColor = brush;
		}

		private void OnDocumentCollectionChanged(object sender, NotifyCollectionChangedEventArgs e)
		{
			if (_isSyncing || _documentModels == null)
				return;

			_isSyncing = true;
			try
			{
				switch (e.Action)
				{
					case NotifyCollectionChangedAction.Add:
						foreach (var item in e.NewItems)
						{
							if (!_documentModels.Contains(item))
								_documentModels.Add(item);
						}

						break;
					case NotifyCollectionChangedAction.Remove:
						foreach (var item in e.OldItems)
							_documentModels.Remove(item);
						break;
					case NotifyCollectionChangedAction.Reset:
						RebuildDocuments();
						break;
				}
			}
			finally
			{
				_isSyncing = false;
			}
		}

		private void OnAnchorableCollectionChanged(object sender, NotifyCollectionChangedEventArgs e)
		{
			if (_isSyncing || _anchorableModels == null)
				return;

			_isSyncing = true;
			try
			{
				switch (e.Action)
				{
					case NotifyCollectionChangedAction.Add:
						var addSide = FindSideForSender(sender);
						foreach (var item in e.NewItems)
						{
							// The side first: adding to the models inserts the anchorable right away, and the
							// layout strategy looks the side up while it does.
							if (addSide.HasValue)
								_contentToSide[item] = addSide.Value;
							if (!_anchorableModels.Contains(item))
								_anchorableModels.Add(item);
						}

						break;
					case NotifyCollectionChangedAction.Remove:
						foreach (var item in e.OldItems)
							_anchorableModels.Remove(item);
						break;
					case NotifyCollectionChangedAction.Reset:
						RebuildAnchorables();
						break;
				}
			}
			finally
			{
				_isSyncing = false;
			}
		}

		private void OnRootDockPropertyChanged(object sender, PropertyChangedEventArgs e)
		{
			if (_isSyncing)
				return;

			if (e.PropertyName == nameof(IRootDock.ActiveDockable)
				|| e.PropertyName == nameof(IDock.ActiveDockable))
			{
				SyncActiveContentToWpf();
			}
			else if (e.PropertyName == nameof(IRootDock.AllowFloatingWindows)
				|| e.PropertyName == nameof(IRootDock.AllowDetachedWindows))
			{
				SyncWindowPolicyToWpf();
			}
		}

		/// <summary>
		/// Pushes the window policy declared by the view model layout onto the docking manager.
		/// </summary>
		/// <remarks>
		/// One way by design: these are a decision the application makes about its layout, so the manager
		/// follows the view model and never writes back. It lets an application built with
		/// <c>AvalonDock.Mvvm</c> or the dependency injection package switch floating and standalone
		/// windows off without touching the view.
		/// </remarks>
		private void SyncWindowPolicyToWpf()
		{
			_manager.AllowFloatingWindows = _rootDock.AllowFloatingWindows;
			_manager.AllowDetachedWindows = _rootDock.AllowDetachedWindows;
		}

		private void OnWpfActiveContentChanged(object sender, EventArgs e)
		{
			if (_isSyncing)
				return;

			_isSyncing = true;
			try
			{
				var active = _manager.ActiveContent;
				if (active is IDockable dockable)
					_rootDock.ActiveDockable = dockable;
				else
					FindAndSetActiveDockable(active);
			}
			finally
			{
				_isSyncing = false;
			}
		}

		private void OnWpfDocumentClosed(object sender, DocumentClosedEventArgs e)
		{
			if (_isSyncing)
				return;

			_isSyncing = true;
			try
			{
				var content = e.Document.Content;
				_documentModels?.Remove(content);

				if (content is IDockable dockable)
					RemoveDockableFromTree(_rootDock, dockable, isDocument: true);
			}
			finally
			{
				_isSyncing = false;
			}
		}

		private void RemoveDockableFromTree(IDockable node, IDockable target, bool isDocument)
		{
			if (isDocument && node is IDocumentDock docDock)
			{
				docDock.VisibleDockables?.Remove(target);
				return;
			}

			if (!isDocument && node is IToolDock toolDock)
			{
				toolDock.VisibleDockables?.Remove(target);
				return;
			}

			if (node is IDock dock && dock.VisibleDockables != null)
			{
				foreach (var child in dock.VisibleDockables)
				{
					if (child is IDock)
						RemoveDockableFromTree(child, target, isDocument);
				}
			}
		}

		private void SyncActiveContentToWpf()
		{
			if (_isSyncing)
				return;

			_isSyncing = true;
			try
			{
				var activeDockable = _rootDock.ActiveDockable;
				if (activeDockable != null)
					_manager.ActiveContent = activeDockable;
			}
			finally
			{
				_isSyncing = false;
			}
		}

		private void FindAndSetActiveDockable(object content)
		{
			if (content == null)
			{
				_rootDock.ActiveDockable = null;
				return;
			}

			var match = _documentModels?.OfType<IDockable>().FirstOrDefault(d => d.Context == content)
				?? _anchorableModels?.OfType<IDockable>().FirstOrDefault(d => d.Context == content);

			_rootDock.ActiveDockable = match;
		}

		private void RebuildDocuments()
		{
			_documentModels.Clear();
			RebuildDocumentsFromTree(_rootDock);
		}

		private void RebuildDocumentsFromTree(IDockable node)
		{
			if (node is IDocumentDock docDock && docDock.VisibleDockables != null)
			{
				foreach (var child in docDock.VisibleDockables)
				{
					if (!_documentModels.Contains(child))
						_documentModels.Add(child);
				}
			}

			if (node is IDock dock && dock.VisibleDockables != null)
			{
				foreach (var child in dock.VisibleDockables)
				{
					if (child is IDock)
						RebuildDocumentsFromTree(child);
				}
			}
		}

		private void RebuildAnchorables()
		{
			_anchorableModels.Clear();
			RebuildAnchorablesFromTree(_rootDock);
		}

		private void RebuildAnchorablesFromTree(IDockable node)
		{
			if (node is IToolDock toolDock && toolDock.VisibleDockables != null)
			{
				var side = AlignmentToAnchorSide(toolDock.Alignment);
				foreach (var child in toolDock.VisibleDockables)
				{
					if (!_anchorableModels.Contains(child))
						_anchorableModels.Add(child);
					_contentToSide[child] = side;
				}
			}

			if (node is IDock dock && dock.VisibleDockables != null)
			{
				foreach (var child in dock.VisibleDockables)
				{
					if (child is IDock)
						RebuildAnchorablesFromTree(child);
				}
			}
		}

		private AnchorSide? FindSideForSender(object sender)
		{
			return FindToolDockForCollection(_rootDock, sender) is IToolDock td
				? (AnchorSide?)AlignmentToAnchorSide(td.Alignment)
				: null;
		}

		private static IToolDock FindToolDockForCollection(IDockable node, object sender)
		{
			if (node is IToolDock toolDock && toolDock.VisibleDockables == sender)
				return toolDock;

			if (node is IDock dock && dock.VisibleDockables != null)
			{
				foreach (var child in dock.VisibleDockables)
				{
					if (child is IDock)
					{
						var found = FindToolDockForCollection(child, sender);
						if (found != null)
							return found;
					}
				}
			}

			return null;
		}

		private static AnchorSide AlignmentToAnchorSide(DockAlignment alignment)
		{
			switch (alignment)
			{
				case DockAlignment.Left: return AnchorSide.Left;
				case DockAlignment.Right: return AnchorSide.Right;
				case DockAlignment.Top: return AnchorSide.Top;
				case DockAlignment.Bottom: return AnchorSide.Bottom;
				default: return AnchorSide.Right;
			}
		}
	}
}