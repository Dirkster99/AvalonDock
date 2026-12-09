namespace AvalonDock.Core
{
	/// <summary>
	/// Optional extension of <see cref="IDockable"/>: a color that marks the dockable's document tab.
	/// </summary>
	/// <remarks>
	/// The docking manager the layout is bound to pushes the color onto the tab of the dockable, and
	/// again whenever the dockable raises <c>PropertyChanged</c> for <see cref="TabColor"/>. It is a
	/// decision of the application, so the manager never writes it back.
	/// </remarks>
	public interface ITabColored
	{
		/// <summary>
		/// Gets or sets the color that marks the dockable's document tab, as WPF color text such as
		/// <c>"#4682B4"</c>, <c>"#804682B4"</c> or <c>"SteelBlue"</c>; <see langword="null"/>, empty or
		/// text that is not a color leaves the tab unmarked.
		/// </summary>
		string? TabColor { get; set; }
	}
}