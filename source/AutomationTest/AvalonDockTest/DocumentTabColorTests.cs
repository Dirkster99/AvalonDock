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
	/// <see cref="LayoutContent.TabColor"/>, the color a host marks the tab of a document or an anchorable with.
	/// </summary>
	[TestFixture]
	[Apartment(ApartmentState.STA)]
	public class DocumentTabColorTests : AutomationTestBase
	{
		private const string StripeName = "TabColorStripe";
		private const string TintName = "TabColorTint";

		/// <summary>The themes that draw the color; <c>null</c> is the default theme.</summary>
		private static readonly Dictionary<string, Func<Theme>> ThemeFactories = new Dictionary<string, Func<Theme>>
		{
			["Generic"] = () => null,
			["VS2013"] = () => new Vs2013LightTheme(),
			["Arc"] = () => new ArcLightTheme(),
		};

		/// <summary>Every theme that draws the color, once for document tabs and once for anchorable tabs.</summary>
		private static IEnumerable<TestCaseData> ThemesAndTabs =>
			ThemeFactories.Keys.SelectMany(theme => new[]
			{
				new TestCaseData(theme, false).SetName($"TheTab_ShowsTheColor_And_IsTintedUnlessSelected({theme}, Document)"),
				new TestCaseData(theme, true).SetName($"TheTab_ShowsTheColor_And_IsTintedUnlessSelected({theme}, Anchorable)"),
			});

		[Test]
		public void TabColor_IsUnsetByDefault_And_AnnouncesAChange()
		{
			var document = new LayoutDocument();
			var changes = new List<string>();
			document.PropertyChanged += (sender, e) => changes.Add(e.PropertyName);
			Assert.That(document.TabColor, Is.Null);

			document.TabColor = Brushes.Red;
			document.TabColor = Brushes.Red;

			Assert.That(document.TabColor, Is.SameAs(Brushes.Red));
			Assert.That(changes.Count(name => name == nameof(LayoutContent.TabColor)), Is.EqualTo(1));
		}

		[TestCaseSource(nameof(ThemesAndTabs))]
		public void TheTab_ShowsTheColor_And_IsTintedUnlessSelected(string theme, bool anchorable)
		{
			var window = CreateWindow(out var selected, out var other, ThemeFactories[theme](), anchorable);
			try
			{
				Assert.That(Part(window, other, StripeName).Background, Is.Null, "A tab without a color has no stripe to show.");

				selected.TabColor = Brushes.Red;
				other.TabColor = Brushes.Blue;
				Refresh(window);

				Assert.That(Part(window, selected, StripeName).Background, Is.SameAs(Brushes.Red));
				Assert.That(Part(window, other, StripeName).Background, Is.SameAs(Brushes.Blue));
				Assert.That(Part(window, other, TintName).Background, Is.SameAs(Brushes.Blue));
				Assert.That(Part(window, other, TintName).Visibility, Is.EqualTo(Visibility.Visible));
				Assert.That(Part(window, selected, TintName).Visibility, Is.EqualTo(Visibility.Collapsed));

				other.TabColor = null;
				Refresh(window);

				Assert.That(Part(window, other, StripeName).Background, Is.Null);
			}
			finally
			{
				window.Close();
			}
		}

		[Test]
		public void LayoutItem_And_Content_FollowEachOther()
		{
			var window = CreateWindow(out var selected, out _, null, anchorable: false);
			try
			{
				var item = window.dockingManager.GetLayoutItemFromModel(selected);

				selected.TabColor = Brushes.Red;
				Assert.That(item.TabColor, Is.SameAs(Brushes.Red));

				item.TabColor = Brushes.Blue;
				Assert.That(selected.TabColor, Is.SameAs(Brushes.Blue));
			}
			finally
			{
				window.Close();
			}
		}

		/// <summary>A window with two documents, or two anchorables, in one pane; the first one is selected.</summary>
		private static InheritedPropertyTestWindow CreateWindow(out LayoutContent selected, out LayoutContent other, Theme theme, bool anchorable)
		{
			var taskResult = WindowHelpers.CreateInvisibleWindowAsync<InheritedPropertyTestWindow>(created =>
			{
				if (theme != null) created.dockingManager.Theme = theme;
			});
			taskResult.Wait();
			var window = taskResult.Result;

			if (anchorable)
			{
				var second = new LayoutAnchorable { Title = "Anchorable 2", ContentId = "Anchorable2" };
				((LayoutAnchorablePane)window.Anchorable1.Parent).Children.Add(second);
				selected = window.Anchorable1;
				other = second;
			}
			else
			{
				var second = new LayoutDocument { Title = "Document 2", ContentId = "Document2" };
				((LayoutDocumentPane)window.Document1.Parent).Children.Add(second);
				selected = window.Document1;
				other = second;
			}

			selected.IsSelected = true;
			Refresh(window);
			return window;
		}

		/// <summary>A named part of the tab of a content: the tab is the child of the tab panel.</summary>
		private static Border Part(InheritedPropertyTestWindow window, LayoutContent content, string name)
		{
			var tab = Descendants(window.dockingManager).OfType<TabItem>().Single(item => ReferenceEquals(item.Content, content));
			var part = tab.Template.FindName(name, tab) as Border;
			Assert.That(part, Is.Not.Null, $"The theme's tab has a {name}.");
			return part;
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
