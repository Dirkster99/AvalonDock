using System;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Threading;
using AvalonDock.Controls;
using AvalonDock.Layout;
using AvalonDockTest.TestHelpers;
using AvalonDockTest.Views;
using NUnit.Framework;

namespace AvalonDockTest
{
	/// <summary>
	/// The row of their own that <see cref="DocumentPaneTabPanel"/> gives the pinned tabs when
	/// <see cref="DocumentPaneTabPanel.PinnedTabsInSeparateRow"/> is set.
	/// </summary>
	[TestFixture]
	[Apartment(ApartmentState.STA)]
	public class PinnedTabRowTests : AutomationTestBase
	{
		private const double TabWidth = 100.0;
		private const double TabHeight = 20.0;

		/// <summary>
		/// Creates a pane with the documents A, B, C... of which the first are pinned, and a panel
		/// holding one tab of a fixed size for each of them.
		/// </summary>
		private static DocumentPaneTabPanel CreatePanel(int pinned, int others, out LayoutDocumentPane pane, bool separateRow = true)
		{
			pane = new LayoutDocumentPane();
			var panel = new DocumentPaneTabPanel { PinnedTabsInSeparateRow = separateRow };
			for (var i = 0; i < pinned + others; i++)
			{
				var document = new LayoutDocument { Title = ((char)('A' + i)).ToString(), IsPinned = i < pinned };
				pane.Children.Add(document);
				panel.Children.Add(new TabItem { Content = document, Width = TabWidth, Height = TabHeight, Margin = default(Thickness) });
			}

			return panel;
		}

		private static Size Layout(DocumentPaneTabPanel panel, double width)
		{
			panel.Measure(new Size(width, double.PositiveInfinity));
			panel.Arrange(new Rect(0.0, 0.0, width, panel.DesiredSize.Height));
			return panel.DesiredSize;
		}

		private static TabItem Tab(DocumentPaneTabPanel panel, string title) =>
			panel.Children.OfType<TabItem>().Single(tab => ((LayoutContent)tab.Content).Title == title);

		private static Point Place(DocumentPaneTabPanel panel, string title) =>
			LayoutInformation.GetLayoutSlot(Tab(panel, title)).TopLeft;

		private static string Order(LayoutDocumentPane pane) => string.Concat(pane.Children.Select(child => child.Title));

		[Test]
		public void PinnedTabs_GetARowAboveTheOthers()
		{
			var panel = CreatePanel(pinned: 2, others: 2, out _);

			var size = Layout(panel, 1000.0);

			Assert.That(size, Is.EqualTo(new Size(2 * TabWidth, 2 * TabHeight)));
			Assert.That(Place(panel, "A"), Is.EqualTo(new Point(0.0, 0.0)));
			Assert.That(Place(panel, "B"), Is.EqualTo(new Point(TabWidth, 0.0)));
			Assert.That(Place(panel, "C"), Is.EqualTo(new Point(0.0, TabHeight)));
			Assert.That(Place(panel, "D"), Is.EqualTo(new Point(TabWidth, TabHeight)));
		}

		[Test]
		public void WithoutTheOption_AllTabsShareOneRow()
		{
			var panel = CreatePanel(pinned: 2, others: 2, out _, separateRow: false);

			var size = Layout(panel, 1000.0);

			Assert.That(size, Is.EqualTo(new Size(4 * TabWidth, TabHeight)));
			Assert.That(Place(panel, "C"), Is.EqualTo(new Point(2 * TabWidth, 0.0)));
		}

		[TestCase(3, 0)]
		[TestCase(0, 3)]
		public void TabsOfOneKindOnly_ShareOneRow(int pinned, int others)
		{
			var panel = CreatePanel(pinned, others, out _);

			var size = Layout(panel, 1000.0);

			Assert.That(size, Is.EqualTo(new Size(3 * TabWidth, TabHeight)));
			Assert.That(Place(panel, "C"), Is.EqualTo(new Point(2 * TabWidth, 0.0)));
		}

		[Test]
		public void PinnedTabsThatDoNotFit_WrapOntoAnotherRow()
		{
			var panel = CreatePanel(pinned: 3, others: 1, out _);

			var size = Layout(panel, 2.5 * TabWidth);

			Assert.That(size, Is.EqualTo(new Size(2 * TabWidth, 3 * TabHeight)));
			Assert.That(Place(panel, "B"), Is.EqualTo(new Point(TabWidth, 0.0)));
			Assert.That(Place(panel, "C"), Is.EqualTo(new Point(0.0, TabHeight)));
			Assert.That(Place(panel, "D"), Is.EqualTo(new Point(0.0, 2 * TabHeight)));
			Assert.That(panel.Children.OfType<TabItem>().Select(tab => tab.Visibility), Is.All.EqualTo(Visibility.Visible));
		}

		[Test]
		public void OtherTabsThatDoNotFit_AreHidden_And_ThePinnedRowStays()
		{
			var panel = CreatePanel(pinned: 1, others: 3, out _);

			var size = Layout(panel, 2.5 * TabWidth);

			Assert.That(size, Is.EqualTo(new Size(2.5 * TabWidth, 2 * TabHeight)));
			Assert.That(Tab(panel, "A").Visibility, Is.EqualTo(Visibility.Visible));
			Assert.That(Place(panel, "C"), Is.EqualTo(new Point(TabWidth, TabHeight)));
			Assert.That(Tab(panel, "C").Visibility, Is.EqualTo(Visibility.Visible));
			Assert.That(Tab(panel, "D").Visibility, Is.EqualTo(Visibility.Hidden));
		}

		[Test]
		public void SelectedTabThatOverflowed_ComesToTheFrontOfTheOtherTabs()
		{
			var panel = CreatePanel(pinned: 1, others: 3, out var pane);
			pane.SelectedContentIndex = 3;

			Layout(panel, 2.5 * TabWidth);

			Assert.That(Order(pane), Is.EqualTo("ADBC"));
			Assert.That(pane.SelectedContentIndex, Is.EqualTo(1));
		}

		[Test]
		public void Panel_FollowsTheDockingManager()
		{
			var taskResult = WindowHelpers.CreateInvisibleWindowAsync<InheritedPropertyTestWindow>();
			taskResult.Wait();
			var window = taskResult.Result;
			try
			{
				DoEvents();
				window.UpdateLayout();
				var panel = Descendants(window.dockingManager).OfType<DocumentPaneTabPanel>().First();
				Assert.That(panel.PinnedTabsInSeparateRow, Is.False);

				window.dockingManager.DocumentPinnedTabsInSeparateRow = true;

				Assert.That(panel.PinnedTabsInSeparateRow, Is.True);
			}
			finally
			{
				window.Close();
			}
		}

		private static System.Collections.Generic.IEnumerable<DependencyObject> Descendants(DependencyObject parent)
		{
			for (var i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
			{
				var child = VisualTreeHelper.GetChild(parent, i);
				yield return child;
				foreach (var descendant in Descendants(child)) yield return descendant;
			}
		}

		private static void DoEvents()
		{
			var frame = new DispatcherFrame();
			Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() => frame.Continue = false));
			Dispatcher.PushFrame(frame);
		}
	}
}
