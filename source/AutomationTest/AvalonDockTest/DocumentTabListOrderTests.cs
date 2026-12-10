using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Threading;
using AvalonDock;
using AvalonDock.Controls;
using AvalonDock.Layout;
using AvalonDockTest.TestHelpers;
using AvalonDockTest.Views;
using NUnit.Framework;

namespace AvalonDockTest
{
	/// <summary>
	/// The order of a list of tabs on a side: sorted by title (<see cref="DocumentPaneTabPanel.ListSort"/>)
	/// and grouped by <see cref="LayoutContent.TabGroup"/> (<see cref="DocumentPaneTabPanel.GroupList"/>).
	/// </summary>
	[TestFixture]
	[Apartment(ApartmentState.STA)]
	public class DocumentTabListOrderTests : AutomationTestBase
	{
		private const double TabWidth = 100.0;
		private const double TabHeight = 20.0;

		/// <summary>
		/// Creates a pane with one document for each letter of <paramref name="titles"/>, and a panel on
		/// the left of the documents holding one tab of a fixed height for each of them.
		/// </summary>
		private static DocumentPaneTabPanel CreatePanel(string titles, out LayoutDocumentPane pane, Dock placement = Dock.Left)
		{
			pane = new LayoutDocumentPane();
			var panel = new DocumentPaneTabPanel { TabsPlacement = placement };
			foreach (var title in titles)
			{
				var document = new LayoutDocument { Title = title.ToString() };
				pane.Children.Add(document);
				panel.Children.Add(new TabItem { Content = document, MinWidth = TabWidth, Height = TabHeight, Margin = default(Thickness) });
			}

			return panel;
		}

		private static void Layout(DocumentPaneTabPanel panel, double height = double.PositiveInfinity)
		{
			panel.Measure(new Size(1000.0, height));
			panel.Arrange(new Rect(0.0, 0.0, panel.DesiredSize.Width, double.IsInfinity(height) ? panel.DesiredSize.Height : height));
		}

		private static LayoutDocument Document(LayoutDocumentPane pane, char title) =>
			(LayoutDocument)pane.Children.Single(child => child.Title == title.ToString());

		/// <summary>The titles of the tabs the list shows, from top to bottom.</summary>
		private static string Shown(DocumentPaneTabPanel panel) => string.Concat(panel.Children.OfType<TabItem>()
			.Where(tab => tab.Visibility == Visibility.Visible)
			.OrderBy(tab => LayoutInformation.GetLayoutSlot(tab).Top)
			.Select(tab => ((LayoutContent)tab.Content).Title));

		private static string Order(LayoutDocumentPane pane) => string.Concat(pane.Children.Select(child => child.Title));

		[Test]
		public void ByDefault_TheListKeepsTheOrderOfThePane()
		{
			var panel = CreatePanel("CAB", out _);

			Layout(panel);

			Assert.That(Shown(panel), Is.EqualTo("CAB"));
			Assert.That(panel.ListGroupHeaders, Is.Empty);
		}

		[Test]
		public void Sorted_TheListIsByTitle_And_ThePaneKeepsItsOrder()
		{
			var panel = CreatePanel("CAB", out var pane);
			panel.ListSort = DocumentTabListSort.Alphabetical;

			Layout(panel);

			Assert.That(Shown(panel), Is.EqualTo("ABC"));
			Assert.That(Order(pane), Is.EqualTo("CAB"));
			Assert.That(panel.DesiredSize.Height, Is.EqualTo(3 * TabHeight));
		}

		[Test]
		public void Sorted_PinnedTabsStayInFront_And_ThePreviewTabStaysLast()
		{
			var panel = CreatePanel("DCBA", out var pane);
			Document(pane, 'D').IsPinned = true;
			Document(pane, 'A').IsPreview = true;
			panel.ListSort = DocumentTabListSort.Alphabetical;

			Layout(panel);

			Assert.That(Shown(panel), Is.EqualTo("DBCA"));
		}

		[Test]
		public void Sorted_ANewTitleMovesTheTab()
		{
			var panel = CreatePanel("CAB", out var pane);
			panel.ListSort = DocumentTabListSort.Alphabetical;
			Layout(panel);

			Document(pane, 'A').Title = "Z";
			Layout(panel);

			Assert.That(Shown(panel), Is.EqualTo("BCZ"));
		}

		[Test]
		public void TabsAboveTheDocuments_AreNotSorted()
		{
			var panel = CreatePanel("CAB", out _, Dock.Top);
			panel.ListSort = DocumentTabListSort.Alphabetical;
			panel.GroupList = true;

			Layout(panel);

			Assert.That(string.Concat(panel.Children.OfType<TabItem>()
				.OrderBy(tab => LayoutInformation.GetLayoutSlot(tab).Left)
				.Select(tab => ((LayoutContent)tab.Content).Title)), Is.EqualTo("CAB"));
			Assert.That(panel.ListGroupHeaders, Is.Empty);
		}

		[Test]
		public void Grouped_EachGroupHasAHeader_And_TabsWithoutAGroupComeFirst()
		{
			var panel = CreatePanel("ABCD", out var pane);
			Document(pane, 'A').TabGroup = "Tests";
			Document(pane, 'B').TabGroup = "App";
			Document(pane, 'D').TabGroup = "App";
			panel.GroupList = true;

			Layout(panel);

			// C has no group; then the groups by name, each keeping the order of the pane.
			Assert.That(Shown(panel), Is.EqualTo("CBDA"));
			Assert.That(panel.ListGroupHeaders.Select(header => header.Key), Is.EqualTo(new[] { "App", "Tests" }));

			var headers = panel.ListGroupHeaders;
			var headerHeight = headers[0].Value.Height;
			Assert.That(headerHeight, Is.GreaterThan(0.0));
			Assert.That(headers[0].Value.Top, Is.EqualTo(TabHeight), "The first header follows the tab without a group.");
			Assert.That(LayoutInformation.GetLayoutSlot(Tab(panel, 'B')).Top, Is.EqualTo(TabHeight + headerHeight));
			Assert.That(headers[1].Value.Top, Is.EqualTo((3 * TabHeight) + headerHeight));
			Assert.That(panel.DesiredSize.Height, Is.EqualTo((4 * TabHeight) + (2 * headerHeight)));
		}

		[Test]
		public void Grouped_And_Sorted_TheTabsOfAGroupAreByTitle()
		{
			var panel = CreatePanel("DCBA", out var pane);
			foreach (var title in "DBA") Document(pane, title).TabGroup = "App";
			Document(pane, 'C').TabGroup = "Tests";
			panel.GroupList = true;
			panel.ListSort = DocumentTabListSort.Alphabetical;

			Layout(panel);

			Assert.That(Shown(panel), Is.EqualTo("ABDC"));
		}

		[Test]
		public void WithoutTheOption_TheHeadersGo()
		{
			var panel = CreatePanel("AB", out var pane);
			Document(pane, 'A').TabGroup = "App";
			panel.GroupList = true;
			Layout(panel);
			Assert.That(panel.ListGroupHeaders, Is.Not.Empty);

			panel.GroupList = false;
			Layout(panel);

			Assert.That(panel.ListGroupHeaders, Is.Empty);
			Assert.That(Shown(panel), Is.EqualTo("AB"));
		}

		[Test]
		public void Sorted_ASelectedTabThatWouldNotFit_IsShownWithoutMovingInThePane()
		{
			var panel = CreatePanel("ABCDE", out var pane);
			panel.ListSort = DocumentTabListSort.Alphabetical;
			pane.SelectedContentIndex = 4;

			Layout(panel, 2.5 * TabHeight);

			// The list starts at the first tab from which the selected one fits.
			Assert.That(Shown(panel), Is.EqualTo("DE"));
			Assert.That(Order(pane), Is.EqualTo("ABCDE"));
			Assert.That(pane.SelectedContentIndex, Is.EqualTo(4));
		}

		[Test]
		public void Grouped_ASkippedHeader_DoesNotHideASelectedTabThatFits()
		{
			var panel = CreatePanel("A", out var pane);
			Document(pane, 'A').TabGroup = "App";
			panel.GroupList = true;
			pane.SelectedContentIndex = 0;
			Layout(panel);
			Assert.That(panel.ListGroupHeaders.Single().Value.Height, Is.GreaterThan(TabHeight), "The header must be the row that does not fit.");

			Layout(panel, TabHeight);

			Assert.That(Shown(panel), Is.EqualTo("A"));
			Assert.That(panel.ListGroupHeaders, Is.Empty);
		}

		[Test]
		public void Grouped_AutomationReportsTheGroupOfATab()
		{
			var panel = CreatePanel("ABCDE", out var pane);
			foreach (var title in "ABDE") Document(pane, title).TabGroup = "App";
			Document(pane, 'A').IsPinned = true;
			Document(pane, 'E').IsPreview = true;
			AutomationProperties.SetHelpText(Tab(panel, 'D'), "Host");
			panel.GroupList = true;

			Layout(panel);

			// Pinned tabs and the preview tab are outside the groups, and a text of the host stays.
			Assert.That(HelpTexts(panel, "ABCDE"), Is.EqualTo(new[] { string.Empty, "App", string.Empty, "Host", string.Empty }));

			Document(pane, 'B').TabGroup = "Tests";
			Layout(panel);
			Assert.That(HelpTexts(panel, "B"), Is.EqualTo(new[] { "Tests" }));

			panel.TabsPlacement = Dock.Top;
			Layout(panel);
			Assert.That(HelpTexts(panel, "BD"), Is.EqualTo(new[] { string.Empty, "Host" }));
		}

		[Test]
		public void ThePanel_FollowsTheDockingManager_And_TheLayoutItemItsContent()
		{
			var taskResult = WindowHelpers.CreateInvisibleWindowAsync<InheritedPropertyTestWindow>();
			taskResult.Wait();
			var window = taskResult.Result;
			try
			{
				DoEvents();
				window.UpdateLayout();
				var panel = Descendants(window.dockingManager).OfType<DocumentPaneTabPanel>().First();
				Assert.That(panel.ListSort, Is.EqualTo(DocumentTabListSort.None));
				Assert.That(panel.GroupList, Is.False);

				window.dockingManager.DocumentTabListSort = DocumentTabListSort.Alphabetical;
				window.dockingManager.GroupDocumentTabList = true;

				Assert.That(panel.ListSort, Is.EqualTo(DocumentTabListSort.Alphabetical));
				Assert.That(panel.GroupList, Is.True);

				var item = window.dockingManager.GetLayoutItemFromModel(window.Document1);
				window.Document1.TabGroup = "App";
				Assert.That(item.TabGroup, Is.EqualTo("App"));
				item.TabGroup = "Tests";
				Assert.That(window.Document1.TabGroup, Is.EqualTo("Tests"));
			}
			finally
			{
				window.Close();
			}
		}

		/// <summary>The help texts UI Automation reports for the tabs with <paramref name="titles"/>.</summary>
		private static string[] HelpTexts(DocumentPaneTabPanel panel, string titles) =>
			titles.Select(title => UIElementAutomationPeer.CreatePeerForElement(Tab(panel, title)).GetHelpText()).ToArray();

		private static TabItem Tab(DocumentPaneTabPanel panel, char title) =>
			panel.Children.OfType<TabItem>().Single(tab => ((LayoutContent)tab.Content).Title == title.ToString());

		private static IEnumerable<DependencyObject> Descendants(DependencyObject parent)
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
