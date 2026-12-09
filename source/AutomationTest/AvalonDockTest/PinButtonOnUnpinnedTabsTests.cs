using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using AvalonDock.Controls;
using AvalonDock.Layout;
using AvalonDock.Themes;
using AvalonDock.Themes.VS;
using AvalonDockTest.TestHelpers;
using AvalonDockTest.Views;
using NUnit.Framework;

namespace AvalonDockTest
{
	/// <summary>
	/// <see cref="AvalonDock.DockingManager.ShowPinButtonOnUnpinnedDocumentTabs"/>: the pin button a
	/// theme's document tab shows on a tab that is not pinned. Every theme's document tab template has it.
	/// </summary>
	[TestFixture]
	[Apartment(ApartmentState.STA)]
	public class PinButtonOnUnpinnedTabsTests : AutomationTestBase
	{
		private const string PinButtonName = "DocumentPinButton";
		private const string KeepOpenButtonName = "DocumentKeepOpenButton";

		/// <summary>One theme per document tab template; <c>null</c> is the default theme.</summary>
		private static readonly Dictionary<string, Func<Theme>> ThemeFactories = new Dictionary<string, Func<Theme>>
		{
			["Generic"] = () => null,
			["Aero"] = () => new AeroTheme(),
			["Arc"] = () => new ArcLightTheme(),
			["Expression"] = () => new ExpressionDarkTheme(),
			["Metro"] = () => new MetroTheme(),
			["VS2010"] = () => new VS2010Theme(),
			["VS2013"] = () => new Vs2013LightTheme(),
			["VS2015"] = () => new VS2015LightTheme(),
			["VS2022"] = () => new VS2022LightTheme(),
		};

		private static IEnumerable<string> ThemeNames => ThemeFactories.Keys;

		[TestCaseSource(nameof(ThemeNames))]
		public void ByDefault_OnlyAPinnedTabShowsThePinButton(string theme)
		{
			var window = CreateWindow(out var selected, out var other, ThemeFactories[theme]());
			try
			{
				other.IsPinned = true;
				Refresh(window);

				Assert.That(PinButton(window, selected).Visibility, Is.EqualTo(Visibility.Collapsed));
				Assert.That(PinButton(window, other).Visibility, Is.EqualTo(Visibility.Visible));
			}
			finally
			{
				window.Close();
			}
		}

		[TestCaseSource(nameof(ThemeNames))]
		public void WithTheSetting_AnUnpinnedTabShowsThePinButtonWhileSelected_And_KeepsRoomForItOtherwise(string theme)
		{
			var window = CreateWindow(out var selected, out var other, ThemeFactories[theme]());
			try
			{
				window.dockingManager.ShowPinButtonOnUnpinnedDocumentTabs = true;
				Refresh(window);

				var button = PinButton(window, selected);
				Assert.That(button.Visibility, Is.EqualTo(Visibility.Visible));
				Assert.That(button.ToolTip, Is.EqualTo(AvalonDock.Properties.Resources.Document_PinTab));

				// Hidden, or visible when the pointer happens to be over the tab: never collapsed.
				Assert.That(PinButton(window, other).Visibility, Is.Not.EqualTo(Visibility.Collapsed));
			}
			finally
			{
				window.Close();
			}
		}

		[TestCaseSource(nameof(ThemeNames))]
		public void WithTheSetting_ThePinButtonPinsTheTab_And_ThenUnpinsIt(string theme)
		{
			var window = CreateWindow(out var selected, out _, ThemeFactories[theme]());
			try
			{
				window.dockingManager.ShowPinButtonOnUnpinnedDocumentTabs = true;
				Refresh(window);

				PinButton(window, selected).Command.Execute(null);
				Refresh(window);

				Assert.That(selected.IsPinned, Is.True);
				var button = PinButton(window, selected);
				Assert.That(button.Visibility, Is.EqualTo(Visibility.Visible));
				Assert.That(button.ToolTip, Is.EqualTo(AvalonDock.Properties.Resources.Document_UnpinTab));

				button.Command.Execute(null);

				Assert.That(selected.IsPinned, Is.False);
			}
			finally
			{
				window.Close();
			}
		}

		[TestCaseSource(nameof(ThemeNames))]
		public void WithTheSetting_ThePreviewTabShowsNoPinButton_UntilItIsKeptOpen(string theme)
		{
			var window = CreateWindow(out var selected, out _, ThemeFactories[theme]());
			try
			{
				window.dockingManager.ShowPinButtonOnUnpinnedDocumentTabs = true;
				selected.IsPreview = true;
				Refresh(window);

				// The preview tab has the keep-open button in that place.
				Assert.That(PinButton(window, selected).Visibility, Is.EqualTo(Visibility.Collapsed));
				Assert.That(TemplatePart(window, selected, KeepOpenButtonName).Visibility, Is.EqualTo(Visibility.Visible));
				Assert.That(Tab(window, selected).FontStyle, Is.EqualTo(FontStyles.Italic));

				selected.IsPreview = false;
				Refresh(window);

				Assert.That(PinButton(window, selected).Visibility, Is.EqualTo(Visibility.Visible));
				Assert.That(TemplatePart(window, selected, KeepOpenButtonName).Visibility, Is.EqualTo(Visibility.Collapsed));
			}
			finally
			{
				window.Close();
			}
		}

		[TestCaseSource(nameof(ThemeNames))]
		public void ThePinAndKeepOpenButtons_BindWithoutErrors(string theme)
		{
			var errors = new BindingErrors();
			var window = CreateWindow(out var selected, out var other, ThemeFactories[theme]());
			try
			{
				window.dockingManager.ShowPinButtonOnUnpinnedDocumentTabs = true;
				other.IsPinned = true;
				selected.IsPreview = true;
				Refresh(window);

				Assert.That(PinButton(window, other).Command, Is.Not.Null);
				Assert.That(TemplatePart(window, selected, KeepOpenButtonName).Command, Is.Not.Null);
				Assert.That(errors.Messages.Where(message => message.Contains("Pin") || message.Contains("Preview") || message.Contains("KeepOpen")), Is.Empty);
			}
			finally
			{
				window.Close();
				errors.Dispose();
			}
		}

		/// <summary>
		/// Shows a window whose document pane holds the selected "Document 1" and a second document.
		/// </summary>
		private static InheritedPropertyTestWindow CreateWindow(out LayoutDocument selected, out LayoutDocument other, Theme theme = null)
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

		private static Button PinButton(InheritedPropertyTestWindow window, LayoutDocument document) =>
			TemplatePart(window, document, PinButtonName);

		private static Button TemplatePart(InheritedPropertyTestWindow window, LayoutDocument document, string name)
		{
			var tab = Tab(window, document);
			var button = tab.Template.FindName(name, tab) as Button;
			Assert.That(button, Is.Not.Null, $"The theme's document tab has a {name}.");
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

		/// <summary>Drains the dispatcher queue, so that the tabs exist and their triggers have run.</summary>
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

		/// <summary>Collects the data binding errors WPF reports while it is alive.</summary>
		private sealed class BindingErrors : TraceListener
		{
			private readonly SourceLevels _previousLevel;

			public BindingErrors()
			{
				PresentationTraceSources.Refresh();
				_previousLevel = PresentationTraceSources.DataBindingSource.Switch.Level;
				PresentationTraceSources.DataBindingSource.Switch.Level = SourceLevels.Error;
				PresentationTraceSources.DataBindingSource.Listeners.Add(this);
			}

			public List<string> Messages { get; } = new List<string>();

			/// <inheritdoc/>
			public override void Write(string message) => Messages.Add(message);

			/// <inheritdoc/>
			public override void WriteLine(string message) => Messages.Add(message);

			/// <inheritdoc/>
			protected override void Dispose(bool disposing)
			{
				if (disposing)
				{
					PresentationTraceSources.DataBindingSource.Listeners.Remove(this);
					PresentationTraceSources.DataBindingSource.Switch.Level = _previousLevel;
				}

				base.Dispose(disposing);
			}
		}
	}
}
