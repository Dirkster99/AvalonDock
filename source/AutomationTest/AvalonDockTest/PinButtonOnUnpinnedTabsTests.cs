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
	/// theme's document tab shows on a tab that is not pinned.
	/// </summary>
	[TestFixture]
	[Apartment(ApartmentState.STA)]
	public class PinButtonOnUnpinnedTabsTests : AutomationTestBase
	{
		private const string PinButtonName = "DocumentPinButton";

		[Test]
		public void ByDefault_OnlyAPinnedTabShowsThePinButton()
		{
			var window = CreateWindow(out var selected, out var other);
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

		[Test]
		public void WithTheSetting_AnUnpinnedTabShowsThePinButtonWhileSelected_And_KeepsRoomForItOtherwise()
		{
			var window = CreateWindow(out var selected, out var other);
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

		[Test]
		public void WithTheSetting_ThePinButtonPinsTheTab_And_ThenUnpinsIt()
		{
			var window = CreateWindow(out var selected, out _);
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

		[Test]
		public void WithTheSetting_ThePreviewTabShowsNoPinButton_UntilItIsKeptOpen()
		{
			var window = CreateWindow(out var selected, out _);
			try
			{
				window.dockingManager.ShowPinButtonOnUnpinnedDocumentTabs = true;
				selected.IsPreview = true;
				Refresh(window);

				// The preview tab has the keep-open button in that place.
				Assert.That(PinButton(window, selected).Visibility, Is.EqualTo(Visibility.Collapsed));

				selected.IsPreview = false;
				Refresh(window);

				Assert.That(PinButton(window, selected).Visibility, Is.EqualTo(Visibility.Visible));
			}
			finally
			{
				window.Close();
			}
		}

		[Test]
		public void AThemeWithoutAPinButton_IgnoresTheSetting()
		{
			var errors = new BindingErrors();
			var window = CreateWindow(out var selected, out var other, new VS2022LightTheme());
			try
			{
				window.dockingManager.ShowPinButtonOnUnpinnedDocumentTabs = true;
				Refresh(window);

				Assert.That(Tab(window, selected).Template.FindName(PinButtonName, Tab(window, selected)), Is.Null);
				Assert.That(Tab(window, other).Template.FindName(PinButtonName, Tab(window, other)), Is.Null);
				Assert.That(errors.Messages.Where(message => message.Contains(nameof(AvalonDock.DockingManager.ShowPinButtonOnUnpinnedDocumentTabs))), Is.Empty);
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

		private static Button PinButton(InheritedPropertyTestWindow window, LayoutDocument document)
		{
			var tab = Tab(window, document);
			var button = tab.Template.FindName(PinButtonName, tab) as Button;
			Assert.That(button, Is.Not.Null, "The default theme's document tab has a pin button.");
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
