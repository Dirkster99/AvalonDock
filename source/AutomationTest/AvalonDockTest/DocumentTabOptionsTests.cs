using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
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
	/// The document tab options of <see cref="AvalonDock.DockingManager"/>: the close button, the bold
	/// selected tab and the least and greatest width of a tab.
	/// </summary>
	[TestFixture]
	[Apartment(ApartmentState.STA)]
	public class DocumentTabOptionsTests : AutomationTestBase
	{
		private const double TabWidth = 100.0;
		private const double TabHeight = 20.0;
		private const string CloseButtonName = "DocumentCloseButton";

		/// <summary>The themes that hide the close button and bold the selected tab; <c>null</c> is the default theme.</summary>
		private static readonly Dictionary<string, Func<Theme>> ThemeFactories = new Dictionary<string, Func<Theme>>
		{
			["Generic"] = () => null,
			["VS2013"] = () => new Vs2013LightTheme(),
		};

		private static IEnumerable<string> ThemeNames => ThemeFactories.Keys;

		private static DocumentPaneTabPanel CreatePanel(int tabs)
		{
			var pane = new LayoutDocumentPane();
			var panel = new DocumentPaneTabPanel();
			for (var i = 0; i < tabs; i++)
			{
				var document = new LayoutDocument { Title = ((char)('A' + i)).ToString() };
				pane.Children.Add(document);
				panel.Children.Add(new TabItem { Content = document, Width = TabWidth, Height = TabHeight, Margin = default(Thickness) });
			}

			return panel;
		}

		private static double[] Widths(DocumentPaneTabPanel panel)
		{
			panel.Measure(new Size(10000.0, double.PositiveInfinity));
			panel.Arrange(new Rect(0.0, 0.0, 10000.0, panel.DesiredSize.Height));
			return panel.Children.OfType<TabItem>().Select(tab => tab.DesiredSize.Width).ToArray();
		}

		[Test]
		public void ByDefault_ATabIsAsWideAsItsContent()
		{
			var panel = CreatePanel(2);

			Assert.That(Widths(panel), Is.All.EqualTo(TabWidth));
		}

		[Test]
		public void MinTabWidth_MakesANarrowTabWider()
		{
			var panel = CreatePanel(2);
			panel.MinTabWidth = 150.0;

			Assert.That(Widths(panel), Is.All.EqualTo(150.0));

			panel.MinTabWidth = 0.0;

			Assert.That(Widths(panel), Is.All.EqualTo(TabWidth));
		}

		[Test]
		public void MaxTabWidth_MakesAWideTabNarrower()
		{
			var panel = CreatePanel(2);
			panel.MaxTabWidth = 60.0;

			Assert.That(Widths(panel), Is.All.EqualTo(60.0));

			panel.MaxTabWidth = double.PositiveInfinity;

			Assert.That(Widths(panel), Is.All.EqualTo(TabWidth));
		}

		[Test]
		public void AMaxTabWidthBelowTheMinTabWidth_LosesToIt()
		{
			var panel = CreatePanel(2);
			panel.MinTabWidth = 150.0;
			panel.MaxTabWidth = 60.0;

			Assert.That(Widths(panel), Is.All.EqualTo(150.0));
		}

		[Test]
		public void WithoutLimits_ATabKeepsItsOwnWidths()
		{
			var panel = CreatePanel(2);
			var tab = panel.Children.OfType<TabItem>().First();
			tab.MinWidth = 150.0;
			tab.MaxWidth = 170.0;

			Assert.That(Widths(panel).First(), Is.EqualTo(150.0));
			Assert.That(tab.MaxWidth, Is.EqualTo(170.0));

			// A limit replaces them, and they come back when it is gone.
			panel.MaxTabWidth = 60.0;
			Assert.That(Widths(panel).First(), Is.EqualTo(60.0));

			panel.ClearValue(DocumentPaneTabPanel.MaxTabWidthProperty);
			Assert.That(Widths(panel).First(), Is.EqualTo(150.0));
			Assert.That(tab.MaxWidth, Is.EqualTo(170.0));
		}

		[Test]
		public void TabsListedOnASide_AreNotLimited()
		{
			var panel = CreatePanel(2);
			panel.TabsPlacement = Dock.Left;
			panel.MinTabWidth = 150.0;
			panel.MaxTabWidth = 160.0;

			Assert.That(Widths(panel), Is.All.EqualTo(TabWidth));
			Assert.That(panel.Children.OfType<TabItem>().Select(tab => tab.MaxWidth), Is.All.EqualTo(double.PositiveInfinity));
		}

		[TestCase(-1.0)]
		[TestCase(double.NaN)]
		[TestCase(double.PositiveInfinity)]
		public void DocumentTabMinWidth_RejectsAValueThatIsNotAWidth(double value)
		{
			var manager = new AvalonDock.DockingManager();

			Assert.That(() => manager.DocumentTabMinWidth = value, Throws.ArgumentException);
		}

		[Test]
		public void ThePanel_FollowsTheDockingManager()
		{
			var window = CreateWindow(out _, out _, null);
			try
			{
				var panel = Descendants(window.dockingManager).OfType<DocumentPaneTabPanel>().First();
				Assert.That(panel.MinTabWidth, Is.EqualTo(0.0));
				Assert.That(panel.MaxTabWidth, Is.EqualTo(double.PositiveInfinity));

				window.dockingManager.DocumentTabMinWidth = 150.0;
				window.dockingManager.DocumentTabMaxWidth = 300.0;

				Assert.That(panel.MinTabWidth, Is.EqualTo(150.0));
				Assert.That(panel.MaxTabWidth, Is.EqualTo(300.0));
			}
			finally
			{
				window.Close();
			}
		}

		[TestCaseSource(nameof(ThemeNames))]
		public void WithoutTheCloseButton_TheSelectedTabShowsNone(string theme)
		{
			var window = CreateWindow(out var selected, out _, ThemeFactories[theme]());
			try
			{
				Assert.That(CloseButton(window, selected).Visibility, Is.EqualTo(Visibility.Visible));

				window.dockingManager.ShowCloseButtonOnDocumentTabs = false;
				Refresh(window);

				Assert.That(CloseButton(window, selected).Visibility, Is.EqualTo(Visibility.Collapsed));
			}
			finally
			{
				window.Close();
			}
		}

		[TestCaseSource(nameof(ThemeNames))]
		public void WithTheSetting_OnlyTheSelectedTabIsBold(string theme)
		{
			var window = CreateWindow(out var selected, out var other, ThemeFactories[theme]());
			try
			{
				Assert.That(Tab(window, selected).FontWeight, Is.EqualTo(FontWeights.Normal));

				window.dockingManager.BoldSelectedDocumentTabs = true;
				Refresh(window);

				Assert.That(Tab(window, selected).FontWeight, Is.EqualTo(FontWeights.Bold));
				Assert.That(Tab(window, other).FontWeight, Is.EqualTo(FontWeights.Normal));

				other.IsSelected = true;
				Refresh(window);

				Assert.That(Tab(window, selected).FontWeight, Is.EqualTo(FontWeights.Normal));
				Assert.That(Tab(window, other).FontWeight, Is.EqualTo(FontWeights.Bold));
			}
			finally
			{
				window.Close();
			}
		}

		[Test]
		public void TheSelectedTab_StaysInView_WhenAMinimumWidthLeavesNoRoomForIt()
		{
			var window = CreateWindow(out _, out var second, null);
			try
			{
				var pane = (LayoutDocumentPane)second.Parent;
				pane.Children.Add(new LayoutDocument { Title = "Document 3", ContentId = "Document3" });
				var view = new Label { Content = "Document 4" };
				var last = new LayoutDocument { Title = "Document 4", ContentId = "Document4", Content = view };
				pane.Children.Add(last);
				Refresh(window);
				window.dockingManager.ActiveContent = view;
				Refresh(window);
				Assert.That(pane.SelectedContent, Is.SameAs(last));
				var paneWidth = Descendants(window.dockingManager).OfType<LayoutDocumentPaneControl>().First().ActualWidth;
				Assert.That(TabContainer(window, last).Visibility, Is.EqualTo(Visibility.Visible), "All four tabs fit to begin with.");
				Assert.That(pane.Children.IndexOf(last), Is.EqualTo(3));

				// Room for two tabs and a half.
				window.dockingManager.DocumentTabMinWidth = paneWidth / 2.5;
				Refresh(window);

				Assert.That(pane.Children.IndexOf(last), Is.EqualTo(0), "The selected tab was brought to the front.");
				Assert.That(last.IsSelected, Is.True);
				Assert.That(TabContainer(window, last).Visibility, Is.EqualTo(Visibility.Visible));
			}
			finally
			{
				window.Close();
			}
		}

		private static InheritedPropertyTestWindow CreateWindow(out LayoutDocument selected, out LayoutDocument other, Theme theme)
		{
			var taskResult = WindowHelpers.CreateInvisibleWindowAsync<InheritedPropertyTestWindow>(created =>
			{
				if (theme != null) created.dockingManager.Theme = theme;
			});
			taskResult.Wait();
			var window = taskResult.Result;

			selected = window.Document1;
			other = new LayoutDocument { Title = "Document 2", ContentId = "Document2" };
			((LayoutDocumentPane)selected.Parent).Children.Add(other);
			selected.IsSelected = true;
			Refresh(window);
			return window;
		}

		private static LayoutDocumentTabItem Tab(InheritedPropertyTestWindow window, LayoutDocument document) =>
			Descendants(window.dockingManager).OfType<LayoutDocumentTabItem>().Single(tab => ReferenceEquals(tab.Model, document));

		/// <summary>The child of the tab panel that holds the tab of a document, which is what the panel shows or hides.</summary>
		private static TabItem TabContainer(InheritedPropertyTestWindow window, LayoutDocument document) =>
			Descendants(window.dockingManager).OfType<TabItem>().Single(item => ReferenceEquals(item.Content, document));

		private static Button CloseButton(InheritedPropertyTestWindow window, LayoutDocument document)
		{
			var tab = Tab(window, document);
			var button = tab.Template.FindName(CloseButtonName, tab) as Button;
			Assert.That(button, Is.Not.Null, $"The theme's document tab has a {CloseButtonName}.");
			return button;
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
