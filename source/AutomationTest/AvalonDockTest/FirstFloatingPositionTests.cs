using System;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using AvalonDock;
using AvalonDock.Layout;
using AvalonDockTest.TestHelpers;
using NUnit.Framework;

namespace AvalonDockTest
{
	/// <summary>The Float command of a content that never floated opens its window next to its pane, not in the corner of the screen.</summary>
	[TestFixture]
	[Apartment(ApartmentState.STA)]
	public class FirstFloatingPositionTests : AutomationTestBase
	{
		/// <summary>The window opens inside the main window.</summary>
		/// <param name="document">Whether a document floats, or a tool.</param>
		[Test]
		public void FloatCommand_OpensInsideTheMainWindow([Values] bool document)
		{
			var file = new LayoutDocument { Title = "Document", Content = new TextBox() };
			var tool = new LayoutAnchorable { Title = "Tool", Content = new TextBox() };
			var panel = new LayoutPanel(new LayoutDocumentPane(file));
			panel.Children.Add(new LayoutAnchorablePane(tool) { DockWidth = new GridLength(250) });
			var manager = new DockingManager { Layout = new LayoutRoot { RootPanel = panel } };
			var window = new Window { Content = manager, Left = 200, Top = 150, Width = 700, Height = 400 };
			window.Show();
			try
			{
				Settle(window);
				var content = document ? (LayoutContent)file : tool;
				manager.GetLayoutItemFromModel(content).FloatCommand.Execute(null);
				Settle(window);
				var floating = manager.FloatingWindows.Single();
				Assert.That(new Rect(window.Left, window.Top, window.Width, window.Height).Contains(new Point(floating.Left, floating.Top)), Is.True,
					$"The window opened at {floating.Left}, {floating.Top}.");
			}
			finally
			{
				window.Close();
			}
		}

		private static void Settle(DispatcherObject window) => window.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
	}
}
