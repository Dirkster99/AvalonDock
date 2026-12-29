using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Markup;
using System.Xml.Serialization;

namespace AvalonDock.Layout
{
	/// <summary>
	/// Represents a layout document pane.
	/// </summary>
	[ContentProperty(nameof(Children))]
	[Serializable]
	public class LayoutDocumentPane : LayoutPositionableGroup<LayoutContent>, ILayoutDocumentPane, ILayoutPositionableElement, ILayoutContentSelector, ILayoutPaneSerializable, Core.Serialization.ISerializableLayoutPane
	{
		private bool _showHeader = true;
		private int _selectedIndex = -1;
		private string _id;

		[XmlIgnore]
		private readonly bool _autoFixSelectedContent = true;

		/// <summary>
		/// Initializes a new instance of the <see cref="LayoutDocumentPane"/> class.
		/// </summary>
		public LayoutDocumentPane()
		{
		}

		/// <summary>
		/// Initializes a new instance of the <see cref="LayoutDocumentPane"/> class.
		/// </summary>
		/// <param name="firstChild">The first child.</param>
		public LayoutDocumentPane(LayoutContent firstChild)
		{
			Children.Add(firstChild);
		}

		/// <summary>
		/// Gets or sets a value indicating whether show header is enabled.
		/// </summary>
		public bool ShowHeader
		{
			get
			{
				return _showHeader;
			}

			set
			{
				if (value == _showHeader) return;
				_showHeader = value;
				RaisePropertyChanged(nameof(ShowHeader));
			}
		}

		/// <summary>
		/// Gets or sets the selected content index.
		/// </summary>
		public int SelectedContentIndex
		{
			get
			{
				return _selectedIndex;
			}

			set
			{
				if (value < 0 || value >= Children.Count) value = -1;
				if (value == _selectedIndex) return;
				RaisePropertyChanging(nameof(SelectedContentIndex));
				RaisePropertyChanging(nameof(SelectedContent));
				if (_selectedIndex >= 0 && _selectedIndex < Children.Count) Children[_selectedIndex].IsSelected = false;
				_selectedIndex = value;
				if (_selectedIndex >= 0 && _selectedIndex < Children.Count) Children[_selectedIndex].IsSelected = true;
				RaisePropertyChanged(nameof(SelectedContentIndex));
				RaisePropertyChanged(nameof(SelectedContent));
			}
		}

		/// <summary>
		/// Gets the selected content.
		/// </summary>
		public LayoutContent SelectedContent => _selectedIndex == -1 ? null : Children[_selectedIndex];

		/// <inheritdoc/>
		string ILayoutPaneSerializable.Id
		{
			get => _id;
			set => _id = value;
		}

		/// <inheritdoc/>
		string Core.Serialization.ISerializableLayoutPane.Id
		{
			get => _id;
			set => _id = value;
		}

		/// <summary>
		/// Gets a value indicating whether this instance is hosted in floating window.
		/// </summary>
		public bool IsHostedInFloatingWindow => this.FindParent<LayoutFloatingWindow>() != null;

		/// <summary>
		/// Gets the children sorted.
		/// </summary>
		public IEnumerable<LayoutContent> ChildrenSorted
		{
			get
			{
				var listSorted = Children.ToList();
				listSorted.Sort();
				return listSorted;
			}
		}

		/// <inheritdoc/>
		protected override bool GetVisibility()
		{
			if (Parent is LayoutDocumentPaneGroup)
				return ChildrenCount > 0 && Children.Any(c => (c is LayoutDocument document && document.IsVisible) || c is LayoutAnchorable);
			return true;
		}

		/// <summary>
		/// Gets the number of pinned children. Pinned children are kept in front of the others.
		/// </summary>
		public int PinnedChildrenCount => Children.Count(c => c.IsPinned);

		/// <summary>
		/// Moves a child whose <see cref="LayoutContent.IsPinned"/> just changed to the boundary between
		/// the pinned and the other children: a newly pinned child becomes the last pinned one and an
		/// unpinned child the first of the others.
		/// </summary>
		/// <param name="child">The child to move.</param>
		internal void MoveToPinBoundary(LayoutContent child)
		{
			var index = Children.IndexOf(child);

			// The far end of the child's own side, which CoerceChildIndex stops at the boundary. Moved
			// through the collection: the pane finds its selected child again when the move is announced,
			// and MoveChild would shift the selected index a second time.
			if (index >= 0) Children.Move(index, child.IsPinned ? Children.Count - 1 : 0);

			// Raised even when the child stays where it is: the tab panel shows the pinned tabs apart.
			RaisePropertyChanged(nameof(PinnedChildrenCount));
		}

		/// <summary>
		/// Gets the child that is the preview, if this pane holds it.
		/// </summary>
		public LayoutContent PreviewChild => Children.FirstOrDefault(c => c.IsPreview);

		/// <summary>
		/// Announces that <see cref="LayoutContent.IsPreview"/> of a child changed. The tab panel shows
		/// the preview tab apart, also when the child stays where it is.
		/// </summary>
		internal void OnPreviewChildChanged() => RaisePropertyChanged(nameof(PreviewChild));

		/// <summary>
		/// Moves a child that just became the preview behind the other children.
		/// </summary>
		/// <param name="child">The child to move.</param>
		internal void MoveToEnd(LayoutContent child)
		{
			var index = Children.IndexOf(child);
			if (index >= 0) Children.Move(index, Children.Count - 1);
		}

		/// <inheritdoc/>
		protected override int CoerceChildIndex(int index, LayoutContent child)
		{
			if (child == null) return index;

			// The index counts the other children, for an insertion as for a move.
			int others = 0, pinnedOthers = 0, previewOthers = 0;
			foreach (var other in Children)
			{
				if (ReferenceEquals(other, child)) continue;
				others++;
				if (other.IsPinned) pinnedOthers++;
				else if (other.IsPreview) previewOthers++;
			}

			// The preview is the last child.
			if (child.IsPreview) return others;

			// Without pinned or preview children nothing is constrained, and an invalid index still fails as before.
			if (pinnedOthers == 0 && previewOthers == 0 && !child.IsPinned) return index;

			// An unpinned child may not go in front of the pinned ones, a pinned child not behind them,
			// and neither behind the preview.
			var coerced = child.IsPinned ? Math.Min(index, pinnedOthers) : Math.Max(index, pinnedOthers);
			return Math.Min(coerced, others - previewOthers);
		}

		/// <inheritdoc/>
		protected override void OnChildInserted(LayoutContent child)
		{
			// The layout has one preview: a preview added from outside takes the place of the current one.
			// The current one is closed after the insertion, so a pane that held nothing else is not
			// collected as empty in between.
			if (child != null && child.IsPreview) child.ReplaceOtherPreviews();
		}

		/// <inheritdoc/>
		protected override void ChildMoved(int oldIndex, int newIndex)
		{
			if (_selectedIndex == oldIndex)
			{
				RaisePropertyChanging(nameof(SelectedContentIndex));
				_selectedIndex = newIndex;
				RaisePropertyChanged(nameof(SelectedContentIndex));
			}

			base.ChildMoved(oldIndex, newIndex);
		}

		/// <inheritdoc/>
		protected override void OnChildrenCollectionChanged()
		{
			AutoFixSelectedContent();
			for (var i = 0; i < Children.Count; i++)
			{
				if (!Children[i].IsSelected) continue;
				SelectedContentIndex = i;
				break;
			}

			// TODO: MK who's properties are these??
			// RaisePropertyChanged(nameof(CanClose));
			// RaisePropertyChanged(nameof(CanHide));
			RaisePropertyChanged(nameof(IsDirectlyHostedInFloatingWindow));
			base.OnChildrenCollectionChanged();
			RaisePropertyChanged(nameof(ChildrenSorted));

			// The preview may have come or gone with the change.
			RaisePropertyChanged(nameof(PreviewChild));
		}

		/// <summary>
		/// Executes the auto fix selected content operation.
		/// </summary>
		private void AutoFixSelectedContent()
		{
			if (!_autoFixSelectedContent) return;
			if (SelectedContentIndex >= ChildrenCount) SelectedContentIndex = Children.Count - 1;
			if (SelectedContentIndex == -1 && ChildrenCount > 0) SetLastActivatedIndex();
		}

		/// <summary>
		/// Gets a value indicating whether this instance is directly hosted in floating window.
		/// </summary>
		public bool IsDirectlyHostedInFloatingWindow
		{
			get
			{
				var parentFloatingWindow = this.FindParent<LayoutDocumentFloatingWindow>();
				return parentFloatingWindow != null && parentFloatingWindow.IsSinglePane;
				// return Parent != null && Parent.ChildrenCount == 1 && Parent.Parent is LayoutFloatingWindow;
			}
		}

#if TRACE
		/// <inheritdoc/>
		public override void ConsoleDump(int tab)
		{
			System.Diagnostics.Trace.Write(new string(' ', tab * 4));
			System.Diagnostics.Trace.WriteLine("DocumentPane()");

			foreach (LayoutElement child in Children)
				child.ConsoleDump(tab + 1);
		}
#endif

		/// <summary>
		/// Executes the index of operation.
		/// </summary>
		/// <param name="content">The layout content.</param>
		/// <returns>The resulting value.</returns>
		public int IndexOf(LayoutContent content)
		{
			return !(content is LayoutDocument documentChild) ? -1 : Children.IndexOf(documentChild);
		}

		/// <summary>
		/// Sets the next selected index.
		/// </summary>
		internal void SetNextSelectedIndex()
		{
			SelectedContentIndex = -1;
			for (var i = 0; i < Children.Count; ++i)
			{
				if (!Children[i].IsEnabled) continue;
				SelectedContentIndex = i;
				return;
			}
		}

		/// <summary>
		/// Sets the last activated index.
		/// </summary>
		private void SetLastActivatedIndex()
		{
			var lastActivatedDocument = Children.Where(c => c.IsEnabled).OrderByDescending(c => c.LastActivationTimeStamp.GetValueOrDefault()).FirstOrDefault();
			SelectedContentIndex = Children.IndexOf(lastActivatedDocument);
		}

		/// <summary>
		/// Updates the is directly hosted in floating window.
		/// </summary>
		internal void UpdateIsDirectlyHostedInFloatingWindow() => RaisePropertyChanged(nameof(IsDirectlyHostedInFloatingWindow));

		/// <inheritdoc/>
		protected override void OnParentChanged(ILayoutContainer oldValue, ILayoutContainer newValue)
		{
			if (oldValue is ILayoutGroup oldGroup) oldGroup.ChildrenCollectionChanged -= OnParentChildrenCollectionChanged;
			RaisePropertyChanged(nameof(IsDirectlyHostedInFloatingWindow));
			if (newValue is ILayoutGroup newGroup) newGroup.ChildrenCollectionChanged += OnParentChildrenCollectionChanged;
			base.OnParentChanged(oldValue, newValue);
		}

		/// <summary>
		/// Executes the on parent children collection changed operation.
		/// </summary>
		/// <param name="sender">The sender.</param>
		/// <param name="e">The e.</param>
		private void OnParentChildrenCollectionChanged(object sender, EventArgs e) => RaisePropertyChanged(nameof(IsDirectlyHostedInFloatingWindow));
	}
}