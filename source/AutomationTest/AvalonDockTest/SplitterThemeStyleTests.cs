using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using AvalonDock;
using AvalonDock.Controls;
using AvalonDock.Layout;
using AvalonDock.Themes;
using AvalonDockTest.TestHelpers;
using NUnit.Framework;

namespace AvalonDockTest
{
	/// <summary>A theme's style for <see cref="LayoutGridResizerControl"/> applies to the splitters between docked panes.</summary>
	[TestFixture]
	[Apartment(ApartmentState.STA)]
	public class SplitterThemeStyleTests : AutomationTestBase
	{
		private static readonly Dictionary<string, Func<(Theme Theme, object Key)>> Themes = new Dictionary<string, Func<(Theme, object)>>
		{
			["Metro"] = () => (new MetroTheme(), "AvalonDock_ThemeMetro_BaseColor7"),
			["VS2013"] = () => (new Vs2013DarkTheme(), AvalonDock.Themes.VS2013.Themes.ResourceKeys.Background),
		};

		/// <summary>The splitter between two panes has the background its theme gives it, when the host set no splitter style.</summary>
		/// <param name="name">The theme.</param>
		[TestCase("Metro")]
		[TestCase("VS2013")]
		public void DockedSplitter_HasTheBackgroundOfTheTheme(string name)
		{
			var (theme, key) = Themes[name]();
			var panel = new LayoutPanel(new LayoutDocumentPane(new LayoutDocument { Title = "Document", Content = new TextBox() }));
			panel.Children.Add(new LayoutAnchorablePane(new LayoutAnchorable { Title = "Tool", Content = new TextBox() }) { DockWidth = new GridLength(250) });
			var manager = new DockingManager { Theme = theme, Layout = new LayoutRoot { RootPanel = panel } };
			var window = new Window { Content = manager, Left = 200, Top = 150, Width = 700, Height = 400 };
			window.Show();
			try
			{
				window.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
				var splitter = manager.FindVisualChildren<LayoutGridResizerControl>().First();
				var expected = ((SolidColorBrush)splitter.FindResource(key)).Color;
				Assert.That((splitter.Background as SolidColorBrush)?.Color, Is.EqualTo(expected));
			}
			finally
			{
				window.Close();
			}
		}
	}
}
