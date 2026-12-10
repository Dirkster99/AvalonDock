namespace AvalonDock
{
	/// <summary>
	/// The order of the document tabs in a list on the left or the right of the documents
	/// (<see cref="DockingManager.DocumentTabsPlacement"/>).
	/// </summary>
	public enum DocumentTabListSort
	{
		/// <summary>The tabs are listed in the order of their pane, which is the order they were opened in unless they were moved.</summary>
		None,

		/// <summary>The tabs are listed by title.</summary>
		Alphabetical,
	}
}