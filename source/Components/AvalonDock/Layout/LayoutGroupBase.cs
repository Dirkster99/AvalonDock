using System;
using System.Xml.Serialization;

namespace AvalonDock.Layout
{
	/// <summary>
	/// Provides a base class for layout group base.
	/// </summary>
	[Serializable]
	public abstract class LayoutGroupBase : LayoutElement, Core.Serialization.ISerializableLayoutContainer
	{
		/// <summary>
		/// Occurs when the children collection changed event is raised.
		/// </summary>
		[field: NonSerialized]
		[field: XmlIgnore]
		public event EventHandler ChildrenCollectionChanged;

		/// <summary>
		/// Occurs when the children tree changed event is raised.
		/// </summary>
		[field: NonSerialized]
		[field: XmlIgnore]
		public event EventHandler<ChildrenTreeChangedEventArgs> ChildrenTreeChanged;

		/// <summary>
		/// Runs an action that may change the children of this group or of the groups around it: at
		/// once, or, while one of them is still announcing a change of its children, when the outermost
		/// of those announcements has ended. Closing a content can empty its pane, which is then taken
		/// out of the group that holds it.
		/// </summary>
		/// <param name="action">The action to run.</param>
		internal void RunWhenChildrenCanChange(Action action)
		{
			LayoutGroupBase announcing = null;
			for (var group = this; group != null; group = group.Parent as LayoutGroupBase)
			{
				if (group.IsAnnouncingChildren) announcing = group;
			}

			if (announcing == null) action();
			else announcing.RunAfterChildrenAnnouncement(action);
		}

		/// <summary>
		/// Gets a value indicating whether this group is announcing a change of its children.
		/// </summary>
		internal virtual bool IsAnnouncingChildren => false;

		/// <summary>
		/// Runs an action when this group has finished announcing a change of its children.
		/// </summary>
		/// <param name="action">The action to run.</param>
		internal virtual void RunAfterChildrenAnnouncement(Action action) => action();

		/// <summary>
		/// Raises the children tree changed.
		/// </summary>
		internal void RaiseChildrenTreeChanged()
		{
			OnChildrenTreeChanged(ChildrenTreeChange.DirectChildrenChanged);
			var parentGroup = Parent as LayoutGroupBase;
			if (parentGroup != null)
				parentGroup.RaiseChildrenTreeChanged();
		}

		/// <summary>
		/// Executes the on children collection changed operation.
		/// </summary>
		protected virtual void OnChildrenCollectionChanged()
		{
			if (ChildrenCollectionChanged != null)
				ChildrenCollectionChanged(this, EventArgs.Empty);
		}

		/// <summary>
		/// Executes the on children tree changed operation.
		/// </summary>
		/// <param name="change">The change.</param>
		protected virtual void OnChildrenTreeChanged(ChildrenTreeChange change)
		{
			if (ChildrenTreeChanged != null)
				ChildrenTreeChanged(this, new ChildrenTreeChangedEventArgs(change));
		}

		/// <summary>
		/// Executes the notify children tree changed operation.
		/// </summary>
		/// <param name="change">The change.</param>
		protected void NotifyChildrenTreeChanged(ChildrenTreeChange change)
		{
			OnChildrenTreeChanged(change);
			var parentGroup = Parent as LayoutGroupBase;
			if (parentGroup != null)
				parentGroup.NotifyChildrenTreeChanged(ChildrenTreeChange.TreeChanged);
		}
	}
}