using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.Linq;

namespace AvalonDock.Layout
{
	/// <summary>
	/// Provides a base class for layout group.
	/// </summary>
	/// <typeparam name="T">The type of the related layout element.</typeparam>
	[Serializable]
	public abstract class LayoutGroup<T> : LayoutGroupBase, ILayoutGroup
		where T : class, ILayoutElement
	{
		private readonly ChildCollection _children;
		private bool _isVisible = true;

		[NonSerialized]
		private int _childrenNotifications;

		[NonSerialized]
		private List<Action> _actionsAfterChildrenNotification;

		/// <summary>
		/// Initializes a new instance of the <see cref="LayoutGroup{T}"/> class.
		/// </summary>
		internal LayoutGroup()
		{
			_children = new ChildCollection(this);
			_children.CollectionChanged += Children_CollectionChanged;
		}

		/// <summary>
		/// Gets the children.
		/// </summary>
		public ObservableCollection<T> Children => _children;

		/// <summary>
		/// Gets the children count.
		/// </summary>
		public int ChildrenCount => _children.Count;

		/// <inheritdoc/>
		IEnumerable<ILayoutElement> ILayoutContainer.Children => _children.Cast<ILayoutElement>();

		/// <summary>
		/// Gets or sets a value indicating whether this instance is visible.
		/// </summary>
		public bool IsVisible
		{
			get
			{
				return _isVisible;
			}

			protected set
			{
				if (value == _isVisible) return;
				RaisePropertyChanging(nameof(IsVisible));
				_isVisible = value;
				OnIsVisibleChanged();
				RaisePropertyChanged(nameof(IsVisible));
			}
		}

		/// <summary>
		/// Executes the compute visibility operation.
		/// </summary>
		public void ComputeVisibility() => IsVisible = GetVisibility();

		/// <summary>
		/// Executes the move child operation.
		/// </summary>
		/// <param name="oldIndex">The old index.</param>
		/// <param name="newIndex">The new index.</param>
		public void MoveChild(int oldIndex, int newIndex)
		{
			if (oldIndex == newIndex) return;
			newIndex = CoerceChildIndex(newIndex, _children[oldIndex]);
			if (oldIndex == newIndex) return;
			_children.MoveCoerced(oldIndex, newIndex);
			ChildMoved(oldIndex, newIndex);
		}

		/// <summary>
		/// Adjusts the index a child is about to be inserted at or moved to. Every change of the
		/// <see cref="Children"/> order goes through here, so a group can keep an ordering rule
		/// (pinned documents first) whichever code path placed the child.
		/// </summary>
		/// <param name="index">The requested index.</param>
		/// <param name="child">The child being inserted or moved.</param>
		/// <returns>The index to use.</returns>
		protected virtual int CoerceChildIndex(int index, T child) => index;

		/// <summary>
		/// Called after a child was inserted into <see cref="Children"/> and the change was announced,
		/// so the collection may be changed again.
		/// </summary>
		/// <param name="child">The inserted child.</param>
		protected virtual void OnChildInserted(T child)
		{
		}

		/// <inheritdoc/>
		internal override bool IsAnnouncingChildren => _childrenNotifications > 0;

		/// <summary>
		/// Keeps an action until the change of <see cref="Children"/> has been announced. The collection
		/// refuses a change made by one of the listeners it is announcing a change to.
		/// </summary>
		/// <param name="action">The action to run.</param>
		internal override void RunAfterChildrenAnnouncement(Action action)
		{
			if (_childrenNotifications == 0)
			{
				action();
				return;
			}

			(_actionsAfterChildrenNotification ?? (_actionsAfterChildrenNotification = new List<Action>())).Add(action);
		}

		private void RunActionsAfterChildrenNotification()
		{
			while (_childrenNotifications == 0 && _actionsAfterChildrenNotification != null && _actionsAfterChildrenNotification.Count > 0)
			{
				var action = _actionsAfterChildrenNotification[0];
				_actionsAfterChildrenNotification.RemoveAt(0);
				action();
			}
		}

		/// <summary>
		/// Removes the child at.
		/// </summary>
		/// <param name="childIndex">The child index.</param>
		public void RemoveChildAt(int childIndex)
		{
			_children.RemoveAt(childIndex);
		}

		/// <summary>
		/// Executes the index of child operation.
		/// </summary>
		/// <param name="element">The layout element.</param>
		/// <returns>The resulting value.</returns>
		public int IndexOfChild(ILayoutElement element)
		{
			return _children.Cast<ILayoutElement>().ToList().IndexOf(element);
		}

		/// <summary>
		/// Inserts the child at.
		/// </summary>
		/// <param name="index">The zero-based index.</param>
		/// <param name="element">The layout element.</param>
		public void InsertChildAt(int index, ILayoutElement element)
		{
			if (element is T t)
				_children.Insert(index, t);
		}

		/// <summary>
		/// Removes the child.
		/// </summary>
		/// <param name="element">The layout element.</param>
		public void RemoveChild(ILayoutElement element)
		{
			if (element is T t)
				_children.Remove(t);
		}

		/// <summary>
		/// Replaces the child.
		/// </summary>
		/// <param name="oldElement">The existing layout element.</param>
		/// <param name="newElement">The replacement layout element.</param>
		public void ReplaceChild(ILayoutElement oldElement, ILayoutElement newElement)
		{
			if (oldElement is T oldT && newElement is T newT)
			{
				var index = _children.IndexOf(oldT);
				_children.Insert(index, newT);

				// Not by index: the group may have placed the new child elsewhere (a pinned or a preview
				// document), and a new preview has closed the old child already when that was the preview.
				_children.Remove(oldT);
			}
		}

		/// <summary>
		/// Replaces the child at.
		/// </summary>
		/// <param name="index">The zero-based index.</param>
		/// <param name="element">The layout element.</param>
		public void ReplaceChildAt(int index, ILayoutElement element)
		{
			_children[index] = (T)element;
		}

		/// <summary>
		/// Executes the on is visible changed operation.
		/// </summary>
		protected virtual void OnIsVisibleChanged()
		{
			UpdateParentVisibility();
		}

		/// <summary>
		/// Gets the visibility.
		/// </summary>
		/// <returns><see langword="true"/> if the operation succeeds; otherwise, <see langword="false"/>.</returns>
		protected abstract bool GetVisibility();

		/// <summary>
		/// Executes the child moved operation.
		/// </summary>
		/// <param name="oldIndex">The old index.</param>
		/// <param name="newIndex">The new index.</param>
		protected virtual void ChildMoved(int oldIndex, int newIndex)
		{
		}

		/// <inheritdoc/>
		protected override void OnParentChanged(ILayoutContainer oldValue, ILayoutContainer newValue)
		{
			base.OnParentChanged(oldValue, newValue);
			ComputeVisibility();
		}

		/// <summary>
		/// Executes the children collection changed operation.
		/// </summary>
		/// <param name="sender">The sender.</param>
		/// <param name="e">The e.</param>
		private void Children_CollectionChanged(object sender, NotifyCollectionChangedEventArgs e)
		{
			if (e.Action == NotifyCollectionChangedAction.Remove || e.Action == NotifyCollectionChangedAction.Replace)
			{
				if (e.OldItems != null)
				{
					foreach (LayoutElement element in e.OldItems)
						if (element.Parent == this || e.Action == NotifyCollectionChangedAction.Remove) element.Parent = null;
				}
			}

			if (e.Action == NotifyCollectionChangedAction.Add || e.Action == NotifyCollectionChangedAction.Replace)
			{
				if (e.NewItems != null)
				{
					foreach (LayoutElement element in e.NewItems)
					{
						if (element.Parent == this) continue;
						element.Parent?.RemoveChild(element);
						element.Parent = this;
					}
				}
			}

			ComputeVisibility();
			OnChildrenCollectionChanged();

			if (e.Action == NotifyCollectionChangedAction.Add)
				// #81 - Make parents update their children up the tree. Otherwise, they will not be redrawn.
				RaiseChildrenTreeChanged();
			else
				NotifyChildrenTreeChanged(ChildrenTreeChange.DirectChildrenChanged);
			RaisePropertyChanged(nameof(ChildrenCount));
		}

		/// <summary>
		/// Updates the parent visibility.
		/// </summary>
		private void UpdateParentVisibility()
		{
			if (Parent is ILayoutElementWithVisibility parentPane)
				parentPane.ComputeVisibility();
		}

		/// <summary>
		/// The children collection, which asks the group where an inserted or moved child may go.
		/// </summary>
		[Serializable]
		private sealed class ChildCollection : ObservableCollection<T>
		{
			[NonSerialized]
			private readonly LayoutGroup<T> _owner;

			public ChildCollection(LayoutGroup<T> owner)
			{
				_owner = owner;
			}

			/// <inheritdoc/>
			protected override void InsertItem(int index, T item)
			{
				base.InsertItem(_owner.CoerceChildIndex(index, item), item);
				_owner.OnChildInserted(item);
			}

			/// <inheritdoc/>
			protected override void SetItem(int index, T item)
			{
				base.SetItem(index, item);

				// A replacement follows the rules of an insertion: the group may want the new child
				// elsewhere, and hears about it once it is in place.
				// A listener may have moved the new child already, or taken it out again.
				index = IndexOf(item);
				if (index < 0) return;
				Move(index, index);
				_owner.OnChildInserted(item);
			}

			/// <inheritdoc/>
			protected override void OnCollectionChanged(NotifyCollectionChangedEventArgs e)
			{
				_owner._childrenNotifications++;
				try
				{
					base.OnCollectionChanged(e);
				}
				finally
				{
					_owner._childrenNotifications--;
				}

				_owner.RunActionsAfterChildrenNotification();
			}

			/// <inheritdoc/>
			protected override void MoveItem(int oldIndex, int newIndex)
			{
				newIndex = _owner.CoerceChildIndex(newIndex, this[oldIndex]);
				if (newIndex != oldIndex) base.MoveItem(oldIndex, newIndex);
			}

			/// <summary>Moves an item to an index its group has coerced already.</summary>
			/// <param name="oldIndex">The index of the item.</param>
			/// <param name="newIndex">The coerced index to move it to.</param>
			internal void MoveCoerced(int oldIndex, int newIndex) => base.MoveItem(oldIndex, newIndex);
		}
	}
}