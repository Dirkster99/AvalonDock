using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Threading;
using AvalonDock.Controls;
using AvalonDock.Layout;
using AvalonDock.Themes;
using AvalonDockTest.TestHelpers;
using AvalonDockTest.Views;
using NUnit.Framework;

namespace AvalonDockTest
{
	/// <summary>
	/// The list of tabs <see cref="DocumentPaneTabPanel"/> lays out when
	/// <see cref="DocumentPaneTabPanel.TabsPlacement"/> puts it on the left or the right of the documents,
	/// and the pane templates that move it there for <see cref="AvalonDock.DockingManager.DocumentTabsPlacement"/>.
	/// </summary>
	[TestFixture]
	[Apartment(ApartmentState.STA)]
	public class DocumentTabsPlacementTests : AutomationTestBase
	{
		private const double TabWidth = 100.0;
		private const double TabHeight = 20.0;

		/// <summary>
		/// Creates a pane with the documents A, B, C... of which the first are pinned, and a panel
		/// holding one tab for each of them. The tabs have a fixed height and a least width, so a list
		/// can make them wider.
		/// </summary>
		private static DocumentPaneTabPanel CreatePanel(Dock placement, int tabs, out LayoutDocumentPane pane, int pinned = 0)
		{
			pane = new LayoutDocumentPane();
			var panel = new DocumentPaneTabPanel { TabsPlacement = placement };
			for (var i = 0; i < tabs; i++)
			{
				var document = new LayoutDocument { Title = ((char)('A' + i)).ToString(), IsPinned = i < pinned };
				pane.Children.Add(document);
				panel.Children.Add(new TabItem { Content = document, MinWidth = TabWidth + (10.0 * i), Height = TabHeight, Margin = default(Thickness) });
			}

			return panel;
		}

		private static Size Layout(DocumentPaneTabPanel panel, double width, double height)
		{
			panel.Measure(new Size(width, height));
			panel.Arrange(new Rect(0.0, 0.0, Math.Max(panel.DesiredSize.Width, 0.0), double.IsInfinity(height) ? panel.DesiredSize.Height : height));
			return panel.DesiredSize;
		}

		private static TabItem Tab(DocumentPaneTabPanel panel, string title) =>
			panel.Children.OfType<TabItem>().Single(tab => ((LayoutContent)tab.Content).Title == title);

		private static Rect Slot(DocumentPaneTabPanel panel, string title) =>
			LayoutInformation.GetLayoutSlot(Tab(panel, title));

		private static string Order(LayoutDocumentPane pane) => string.Concat(pane.Children.Select(child => child.Title));

		[TestCase(Dock.Left)]
		[TestCase(Dock.Right)]
		public void OnASide_TheTabsAreListedOneBelowTheOther_EachAsWideAsTheList(Dock placement)
		{
			var panel = CreatePanel(placement, tabs: 3, out _);

			var size = Layout(panel, 1000.0, double.PositiveInfinity);

			// The list is as wide as its widest tab, C.
			var listWidth = TabWidth + 20.0;
			Assert.That(size, Is.EqualTo(new Size(listWidth, 3 * TabHeight)));
			Assert.That(Slot(panel, "A"), Is.EqualTo(new Rect(0.0, 0.0, listWidth, TabHeight)));
			Assert.That(Slot(panel, "B"), Is.EqualTo(new Rect(0.0, TabHeight, listWidth, TabHeight)));
			Assert.That(Slot(panel, "C"), Is.EqualTo(new Rect(0.0, 2 * TabHeight, listWidth, TabHeight)));
		}

		[TestCase(Dock.Top)]
		[TestCase(Dock.Bottom)]
		public void Otherwise_TheTabsShareOneRow(Dock placement)
		{
			var panel = CreatePanel(placement, tabs: 3, out _);

			var size = Layout(panel, 1000.0, double.PositiveInfinity);

			Assert.That(size, Is.EqualTo(new Size((3 * TabWidth) + 30.0, TabHeight)));
			Assert.That(Slot(panel, "B").TopLeft, Is.EqualTo(new Point(TabWidth, 0.0)));
			Assert.That(Slot(panel, "C").TopLeft, Is.EqualTo(new Point((2 * TabWidth) + 10.0, 0.0)));
		}

		[Test]
		public void TabsThatDoNotFitInTheList_AreHidden()
		{
			var panel = CreatePanel(Dock.Left, tabs: 4, out _);

			var size = Layout(panel, 1000.0, 2.5 * TabHeight);

			Assert.That(size.Height, Is.EqualTo(2.5 * TabHeight));
			Assert.That(Tab(panel, "A").Visibility, Is.EqualTo(Visibility.Visible));
			Assert.That(Tab(panel, "B").Visibility, Is.EqualTo(Visibility.Visible));
			Assert.That(Tab(panel, "C").Visibility, Is.EqualTo(Visibility.Hidden));
			Assert.That(Tab(panel, "D").Visibility, Is.EqualTo(Visibility.Hidden));
		}

		[Test]
		public void SelectedTabThatDoesNotFit_ComesToTheFrontOfTheUnpinnedTabs()
		{
			var panel = CreatePanel(Dock.Left, tabs: 4, out var pane, pinned: 1);
			pane.SelectedContentIndex = 3;

			Layout(panel, 1000.0, 2.5 * TabHeight);

			Assert.That(Order(pane), Is.EqualTo("ADBC"));
			Assert.That(pane.SelectedContentIndex, Is.EqualTo(1));
		}

		[Test]
		public void ThePreviewTab_IsShownBelowTheTabsThatFit()
		{
			var panel = CreatePanel(Dock.Left, tabs: 4, out var pane);
			pane.Children[3].IsPreview = true;

			Layout(panel, 1000.0, 2.5 * TabHeight);

			// A fits above the preview tab D; B and C do not.
			Assert.That(Tab(panel, "A").Visibility, Is.EqualTo(Visibility.Visible));
			Assert.That(Tab(panel, "B").Visibility, Is.EqualTo(Visibility.Hidden));
			Assert.That(Tab(panel, "C").Visibility, Is.EqualTo(Visibility.Hidden));
			Assert.That(Tab(panel, "D").Visibility, Is.EqualTo(Visibility.Visible));
			Assert.That(Slot(panel, "D").Top, Is.EqualTo(TabHeight));
		}

		/// <summary>The themes whose document pane template can put the tabs on a side; <c>null</c> is the default theme.</summary>
		private static readonly Dictionary<string, Func<Theme>> ThemesWithASide = new Dictionary<string, Func<Theme>>
		{
			["Generic"] = () => null,
			["VS2013"] = () => new Vs2013LightTheme(),
		};

		private static IEnumerable<string> ThemesWithASideNames => ThemesWithASide.Keys;

		[TestCaseSource(nameof(ThemesWithASideNames))]
		public void TheManagerPutsTheTabsOnASide(string theme)
		{
			var window = CreateWindow(out var first, out var second, ThemesWithASide[theme]());
			try
			{
				// Above the documents by default: side by side.
				Assert.That(Place(window, second).X, Is.GreaterThan(Place(window, first).X));
				Assert.That(Place(window, first).X, Is.LessThan(ContentPlace(window).X + 1.0).And.GreaterThanOrEqualTo(ContentPlace(window).X - TabsMargin));
				Assert.That(Place(window, first).Y, Is.LessThan(ContentPlace(window).Y));

				window.dockingManager.DocumentTabsPlacement = Dock.Left;
				Refresh(window);
				Assert.That(Place(window, second).Y, Is.GreaterThan(Place(window, first).Y), "The tabs are listed one below the other.");
				Assert.That(Place(window, second).X, Is.EqualTo(Place(window, first).X));
				Assert.That(Place(window, first).X, Is.LessThan(ContentPlace(window).X), "The list is on the left of the document.");

				window.dockingManager.DocumentTabsPlacement = Dock.Right;
				Refresh(window);
				Assert.That(Place(window, second).Y, Is.GreaterThan(Place(window, first).Y));
				Assert.That(Place(window, first).X, Is.GreaterThan(ContentPlace(window).X), "The list is on the right of the document.");

				window.dockingManager.DocumentTabsPlacement = Dock.Top;
				Refresh(window);
				Assert.That(Place(window, second).X, Is.GreaterThan(Place(window, first).X));
				Assert.That(Place(window, first).Y, Is.LessThan(ContentPlace(window).Y));
			}
			finally
			{
				window.Close();
			}
		}

		[Test]
		public void AThemeWithoutASide_KeepsTheTabsAboveTheDocuments()
		{
			var window = CreateWindow(out var first, out var second, new MetroTheme());
			try
			{
				window.dockingManager.DocumentTabsPlacement = Dock.Left;
				Refresh(window);

				Assert.That(Place(window, second).X, Is.GreaterThan(Place(window, first).X));
				Assert.That(Place(window, first).Y, Is.LessThan(ContentPlace(window).Y));
			}
			finally
			{
				window.Close();
			}
		}

		// A theme may start its tabs a few pixels left of the document's content.
		private const double TabsMargin = 8.0;

		private static InheritedPropertyTestWindow CreateWindow(out LayoutDocument first, out LayoutDocument second, Theme theme)
		{
			var taskResult = WindowHelpers.CreateInvisibleWindowAsync<InheritedPropertyTestWindow>(created =>
			{
				if (theme != null) created.dockingManager.Theme = theme;
			});
			taskResult.Wait();
			var window = taskResult.Result;

			first = window.Document1;
			second = new LayoutDocument { Title = "Document 2", ContentId = "Document2" };
			((LayoutDocumentPane)first.Parent).Children.Add(second);
			first.IsSelected = true;
			Refresh(window);
			return window;
		}

		private static Point Place(InheritedPropertyTestWindow window, LayoutDocument document)
		{
			var tab = Descendants(window.dockingManager).OfType<LayoutDocumentTabItem>().Single(item => ReferenceEquals(item.Model, document));
			return tab.TransformToAncestor(window.dockingManager).Transform(default(Point));
		}

		/// <summary>The top left corner of the area that shows the selected document.</summary>
		private static Point ContentPlace(InheritedPropertyTestWindow window)
		{
			var pane = Descendants(window.dockingManager).OfType<LayoutDocumentPaneControl>().First();
			var content = (FrameworkElement)pane.Template.FindName("PART_SelectedContentHost", pane);
			Assert.That(content, Is.Not.Null, "The theme's document pane has a PART_SelectedContentHost.");
			return content.TransformToAncestor(window.dockingManager).Transform(default(Point));
		}

		private static IEnumerable<DependencyObject> Descendants(DependencyObject parent)
		{
			for (var i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
			{
				var child = VisualTreeHelper.GetChild(parent, i);
				yield return child;
				foreach (var descendant in Descendants(child)) yield return descendant;
			}
		}

		private static void Refresh(Window window)
		{
			for (var pass = 0; pass < 2; pass++)
			{
				var frame = new DispatcherFrame();
				Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() => frame.Continue = false));
				Dispatcher.PushFrame(frame);
				window.UpdateLayout();
			}
		}
	}
}
