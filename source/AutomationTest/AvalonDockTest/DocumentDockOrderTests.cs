using System;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using AvalonDock;
using AvalonDock.Controls;
using AvalonDock.Layout;
using AvalonDockTest.TestHelpers;
using NUnit.Framework;

namespace AvalonDockTest
{
	/// <summary>A document docked at a side of a document pane that has no group yet leaves the tool panes where they are.</summary>
	[TestFixture]
	[Apartment(ApartmentState.STA)]
	public class DocumentDockOrderTests : AutomationTestBase
	{
		/// <summary>The tool pane at the left stays at the left.</summary>
		/// <param name="side">The side of the document pane the document is dropped at.</param>
		[TestCase(DropTargetType.DocumentPaneDockLeft)]
		[TestCase(DropTargetType.DocumentPaneDockRight)]
		[TestCase(DropTargetType.DocumentPaneDockTop)]
		[TestCase(DropTargetType.DocumentPaneDockBottom)]
		public void DroppingADocument_KeepsTheToolPaneInItsPlace(DropTargetType side)
		{
			var tools = new LayoutAnchorablePane(new LayoutAnchorable { Title = "Tool", Content = new TextBox() }) { DockWidth = new GridLength(200) };
			var document = new LayoutDocument { Title = "Second", Content = new TextBox() };
			var documents = new LayoutDocumentPane(new LayoutDocument { Title = "First", Content = new TextBox() });
			documents.Children.Add(document);
			var panel = new LayoutPanel { Orientation = Orientation.Horizontal };
			panel.Children.Add(tools);
			panel.Children.Add(documents);
			var manager = new DockingManager { Layout = new LayoutRoot { RootPanel = panel } };
			var window = new Window { Content = manager, Width = 700, Height = 400 };
			window.Show();
			try
			{
				Settle(window);
				document.Float();
				Settle(window);

				Drop(manager, document, side);
				Settle(window);

				Assert.That(document.IsFloating, Is.False);
				Assert.That(manager.Layout.RootPanel.Children.First(), Is.SameAs(tools));
				Assert.That(manager.Layout.RootPanel.Children, Has.Count.EqualTo(2));
			}
			finally
			{
				window.Close();
			}
		}

		/// <summary>Drops the floating document as a drag does that ends on a button of the docking indicator.</summary>
		private static void Drop(DockingManager manager, LayoutDocument document, DropTargetType side)
		{
			const BindingFlags Members = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
			var pane = manager.FindVisualChildren<LayoutDocumentPaneControl>().Single();
			var type = typeof(DockingManager).Assembly.GetType("AvalonDock.Controls.DocumentPaneDropTarget");
			var target = type.GetConstructors(Members).Single(c => c.GetParameters().Length == 3).Invoke(new object[] { pane, new Rect(0, 0, 10, 10), side });
			type.GetMethods(Members).First(m => m.Name == "Drop" && m.GetParameters()[0].ParameterType == typeof(LayoutFloatingWindow))
				.Invoke(target, new object[] { document.FindParent<LayoutDocumentFloatingWindow>() });
		}

		private static void Settle(DispatcherObject window) => window.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
	}
}
