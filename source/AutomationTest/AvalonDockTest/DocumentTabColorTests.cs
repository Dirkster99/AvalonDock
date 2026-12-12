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
	/// <see cref="LayoutContent.TabColor"/>, the color a host uses to mark a tab.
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
			["Arc Light"] = () => new ArcLightTheme(),
			["Arc Dark"] = () => new ArcDarkTheme(),
		};

		private static IEnumerable<string> ThemeNames => ThemeFactories.Keys;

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

		[TestCaseSource(nameof(ThemeNames))]
		public void TheTab_ShowsTheColor_And_IsTintedUnlessSelected(string theme)
		{
			var window = CreateWindow(out var selected, out var other, ThemeFactories[theme]());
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

		[TestCaseSource(nameof(ThemeNames))]
		public void AnchorableTab_ShowsTheColor_And_IsTintedUnlessSelected(string theme)
		{
			var window = CreateWindow(out _, out _, ThemeFactories[theme]());
			try
			{
				var selected = window.dockingManager.Layout.Descendents().OfType<LayoutAnchorable>().Single();
				var other = new LayoutAnchorable { Title = "Anchorable 2", ContentId = "Anchorable2" };
				((LayoutAnchorablePane)selected.Parent).Children.Add(other);
				selected.IsSelected = true;
				Refresh(window);

				Assert.That(Part(window, selected, StripeName).Background, Is.Null, "A tab without a color has no stripe to show.");

				selected.TabColor = Brushes.Red;
				other.TabColor = Brushes.Blue;
				Refresh(window);

				Assert.That(Part(window, selected, StripeName).Background, Is.SameAs(Brushes.Red));
				Assert.That(Part(window, other, StripeName).Background, Is.SameAs(Brushes.Blue));
				Assert.That(Part(window, other, TintName).Background, Is.SameAs(Brushes.Blue));
				Assert.That(Part(window, other, TintName).Visibility, Is.EqualTo(Visibility.Visible));
				Assert.That(Part(window, selected, TintName).Visibility, Is.EqualTo(Visibility.Collapsed));

				var toggleStyle = window.dockingManager.TryFindResource("ToggleAnchorablePaneControlStyle") as Style;
				Assert.That(toggleStyle, Is.Not.Null, "The theme has a toggle anchorable pane style.");
				window.dockingManager.AnchorablePaneControlStyle = toggleStyle;
				Refresh(window);

				Assert.That(Part(window, selected, StripeName).Background, Is.SameAs(Brushes.Red));
				Assert.That(Part(window, other, StripeName).Background, Is.SameAs(Brushes.Blue));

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
			var window = CreateWindow(out var selected, out _, null);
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

		/// <summary>A named part of a tab: the tab is the child of the tab panel.</summary>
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
