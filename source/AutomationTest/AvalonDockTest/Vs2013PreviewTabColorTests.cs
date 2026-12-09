using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using AvalonDock.Controls;
using AvalonDock.Layout;
using AvalonDock.Themes;
using AvalonDock.Themes.VS2013.Themes;
using AvalonDockTest.TestHelpers;
using AvalonDockTest.Views;
using NUnit.Framework;

namespace AvalonDockTest
{
	/// <summary>
	/// The colors the VS2013 themes give the preview tab: the ones Visual Studio keeps for its
	/// provisional tab (<c>FileTabProvisional*</c> in the .vstheme), not those of an ordinary tab.
	/// </summary>
	[TestFixture]
	[Apartment(ApartmentState.STA)]
	public class Vs2013PreviewTabColorTests : AutomationTestBase
	{
		private const string KeyPrefix = "DocumentWellPreviewTab";

		private static IEnumerable<DictionaryTheme> Themes()
		{
			yield return new Vs2013DarkTheme();
			yield return new Vs2013LightTheme();
			yield return new Vs2013BlueTheme();
		}

		[Test]
		public void EveryTheme_HasAColorForEveryPreviewTabKey()
		{
			var keys = typeof(ResourceKeys).GetFields()
				.Where(field => field.Name.StartsWith(KeyPrefix, StringComparison.Ordinal))
				.ToList();
			Assert.That(keys, Has.Count.EqualTo(30));

			foreach (var theme in Themes())
			{
				foreach (var key in keys)
				{
					var brush = theme.ThemeResourceDictionary[key.GetValue(null)] as SolidColorBrush;
					Assert.That(brush, Is.Not.Null, $"{theme.GetType().Name} has no brush for {key.Name}");
					// A name the .vstheme does not have would read as transparent.
					Assert.That(brush.Color.A, Is.EqualTo(0xFF), $"{theme.GetType().Name}: {key.Name}");
				}
			}
		}

		[Test]
		public void TheActivePreviewTab_HasTheProvisionalColorOfTheVsTheme()
		{
			AssertColor(new Vs2013DarkTheme(), ResourceKeys.DocumentWellPreviewTabSelectedActiveBackground, "#FF68217A");
			AssertColor(new Vs2013LightTheme(), ResourceKeys.DocumentWellPreviewTabSelectedActiveBackground, "#FF68217A");
			AssertColor(new Vs2013BlueTheme(), ResourceKeys.DocumentWellPreviewTabSelectedActiveBackground, "#FF3399FF");
			AssertColor(new Vs2013DarkTheme(), ResourceKeys.DocumentWellPreviewTabUnselectedHoveredBackground, "#FFB064AB");
			AssertColor(new Vs2013DarkTheme(), ResourceKeys.DocumentWellPreviewTabButtonSelectedActiveHoveredBackground, "#FF9B4F96");

			// The ordinary tab keeps its own accent.
			AssertColor(new Vs2013DarkTheme(), ResourceKeys.DocumentWellTabSelectedActiveBackground, "#FF007ACC");
		}

		[Test]
		public void TheTab_TakesThePreviewColors_WhileItIsThePreview()
		{
			var theme = new Vs2013DarkTheme();
			var taskResult = WindowHelpers.CreateInvisibleWindowAsync<InheritedPropertyTestWindow>(created => created.dockingManager.Theme = theme);
			taskResult.Wait();
			var window = taskResult.Result;
			try
			{
				var document = window.Document1;
				document.IsSelected = true;
				document.IsPreview = true;
				DoEvents();

				Assert.That(TabBackground(window, document), Is.EqualTo(Color(theme, document.IsActive
					? ResourceKeys.DocumentWellPreviewTabSelectedActiveBackground
					: ResourceKeys.DocumentWellPreviewTabSelectedInactiveBackground)));

				document.IsPreview = false;
				DoEvents();

				Assert.That(TabBackground(window, document), Is.EqualTo(Color(theme, document.IsActive
					? ResourceKeys.DocumentWellTabSelectedActiveBackground
					: ResourceKeys.DocumentWellTabSelectedInactiveBackground)));
			}
			finally
			{
				window.Close();
			}
		}

		[Test]
		public void TheKeepOpenGlyph_IsAPartOfItsOwn_ThatFollowsTheCloseGlyphAtRest()
		{
			var theme = new Vs2013DarkTheme();
			var taskResult = WindowHelpers.CreateInvisibleWindowAsync<InheritedPropertyTestWindow>(created => created.dockingManager.Theme = theme);
			taskResult.Wait();
			var window = taskResult.Result;
			try
			{
				var document = window.Document1;
				document.IsSelected = true;
				document.IsPreview = true;
				DoEvents();

				// The hover and press triggers of the keep-open button set the fill of its own glyph, so
				// they leave the close glyph alone; without them it shows the color of the close glyph.
				var tab = Descendants(window.dockingManager).OfType<LayoutDocumentTabItem>().Single(item => ReferenceEquals(item.Model, document));
				var keepOpen = tab.Template.FindName("PART_ImgKeepOpen", tab) as Path;
				var close = tab.Template.FindName("PART_ImgPinClose", tab) as Path;
				Assert.That(keepOpen, Is.Not.Null);
				Assert.That(close, Is.Not.Null);
				Assert.That(keepOpen, Is.Not.SameAs(close));
				Assert.That(((SolidColorBrush)keepOpen.Fill).Color, Is.EqualTo(((SolidColorBrush)close.Fill).Color));
			}
			finally
			{
				window.Close();
			}
		}

		private static void AssertColor(DictionaryTheme theme, object key, string expected) =>
			Assert.That(Color(theme, key), Is.EqualTo((Color)ColorConverter.ConvertFromString(expected)), theme.GetType().Name);

		private static Color Color(DictionaryTheme theme, object key) => ((SolidColorBrush)theme.ThemeResourceDictionary[key]).Color;

		/// <summary>The background the tab of <paramref name="document"/> paints, read from its template.</summary>
		private static Color TabBackground(InheritedPropertyTestWindow window, LayoutDocument document)
		{
			var tab = Descendants(window.dockingManager).OfType<TabItem>().Single(item => ReferenceEquals(item.DataContext, document));
			var border = (Border)tab.Template.FindName("Bd", tab);
			return ((SolidColorBrush)border.Background).Color;
		}

		private static IEnumerable<DependencyObject> Descendants(DependencyObject root)
		{
			for (var i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
			{
				var child = VisualTreeHelper.GetChild(root, i);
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
