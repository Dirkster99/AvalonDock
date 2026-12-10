namespace AvalonDock.Core
{
	/// <summary>
	/// Optional extension of <see cref="IDockable"/>: a color that marks the dockable's tab.
	/// </summary>
	/// <remarks>
	/// The docking manager binds the tab of a content that implements this interface to
	/// <see cref="TabColor"/>, whether the content comes through <c>DockLayout</c>, <c>DocumentsSource</c> or <c>AnchorablesSource</c>,
	/// unless the <c>LayoutItemContainerStyle</c> already sets the tab color. Raise <c>PropertyChanged</c>
	/// for <see cref="TabColor"/> so the tab follows a change.
	/// </remarks>
	public interface ITabColored
	{
		/// <summary>
		/// Gets or sets the color that marks the dockable's tab, as WPF color text such as
		/// <c>"#4682B4"</c>, <c>"#804682B4"</c> or <c>"SteelBlue"</c>; <see langword="null"/>, empty or
		/// text that is not a color leaves the tab unmarked.
		/// </summary>
		string? TabColor { get; set; }
	}
}