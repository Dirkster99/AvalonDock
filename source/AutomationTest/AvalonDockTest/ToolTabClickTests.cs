using System;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using AvalonDock;
using AvalonDock.Controls;
using AvalonDock.Layout;
using AvalonDockTest.TestHelpers;
using FlaUI.Core.Input;
using NUnit.Framework;
using DrawingPoint = System.Drawing.Point;
using Mouse = FlaUI.Core.Input.Mouse;

namespace AvalonDockTest
{
	/// <summary>A click on a tool tab is over when the button goes up. A later press elsewhere does not drag that tool. Uses the real mouse.</summary>
	[TestFixture]
	[Apartment(ApartmentState.STA)]
	[Category("FlaUI")]
	public class ToolTabClickTests : AutomationTestBase
	{
		/// <summary>After the click the mouse leaves the tab with one move. Then it is pressed on the content and passes the tabs.</summary>
		[Test]
		public void PressOnTheContent_AfterAClickOnATab_DoesNotTearTheToolOff()
		{
			var manager = CreateManager(out var first, out var second);
			first.IsActive = true;
			var window = Show(manager);
			try
			{
				var tab = TabOf(manager, first);
				var otherTab = TabOf(manager, second);
				var content = MiddleOf((FrameworkElement)first.Content);
				var outside = new DrawingPoint(content.X + 400, content.Y);
				RunInput(() =>
				{
					Mouse.Position = content;
					Thread.Sleep(200);
					Mouse.Position = tab;
					Thread.Sleep(200);
					Mouse.Down(MouseButton.Left);
					Thread.Sleep(80);
					Mouse.Up(MouseButton.Left);
					Thread.Sleep(200);

					Mouse.Position = content;
					Thread.Sleep(200);
					Mouse.Down(MouseButton.Left);
					Thread.Sleep(100);
					MoveSlowly(content, otherTab);
					MoveSlowly(otherTab, outside);
				});

				Assert.That(first.IsFloating, Is.False, "The tool of the finished click was torn off.");
				Assert.That(((LayoutAnchorablePane)first.Parent).Children.First(), Is.SameAs(first), "The tabs changed their order.");
			}
			finally
			{
				window.Close();
			}
		}

		private static DockingManager CreateManager(out LayoutAnchorable first, out LayoutAnchorable second)
		{
			first = new LayoutAnchorable { Title = "First tool", Content = new Border { Background = Brushes.Beige } };
			second = new LayoutAnchorable { Title = "Second tool", Content = new Border { Background = Brushes.Beige } };
			var tools = new LayoutAnchorablePane(first) { DockWidth = new GridLength(300) };
			tools.Children.Add(second);
			var panel = new LayoutPanel(tools);
			panel.Children.Add(new LayoutDocumentPane(new LayoutDocument { Title = "Document", Content = new Border() }));
			return new DockingManager { Layout = new LayoutRoot { RootPanel = panel } };
		}

		private static Window Show(DockingManager manager)
		{
			var window = new Window { Content = manager, Left = 200, Top = 150, Width = 900, Height = 600, Topmost = true };
			window.Show();
			window.Activate();
			Pump(300);
			return window;
		}

		private static DrawingPoint TabOf(DockingManager manager, LayoutAnchorable tool) =>
			MiddleOf(manager.FindVisualChildren<LayoutAnchorableTabItem>().Single(tab => tab.Model == tool));

		private static DrawingPoint MiddleOf(FrameworkElement element)
		{
			var middle = element.PointToScreen(new Point(element.ActualWidth / 2, element.ActualHeight / 2));
			return new DrawingPoint((int)middle.X, (int)middle.Y);
		}

		private static void MoveSlowly(DrawingPoint from, DrawingPoint to)
		{
			const int Steps = 40;
			for (var i = 1; i <= Steps; i++)
			{
				Mouse.Position = new DrawingPoint(from.X + (to.X - from.X) * i / Steps, from.Y + (to.Y - from.Y) * i / Steps);
				Thread.Sleep(15);
			}
		}

		/// <summary>Moves the mouse on another thread, because a drag blocks the thread of the window until it ends.</summary>
		private static void RunInput(Action input)
		{
			var task = System.Threading.Tasks.Task.Run(() =>
			{
				try
				{
					input();
				}
				finally
				{
					Mouse.Up(MouseButton.Left);
				}
			});
			while (!task.IsCompleted) Pump(50);
			task.GetAwaiter().GetResult();
			Pump(300);
		}

		private static void Pump(int milliseconds)
		{
			var frame = new DispatcherFrame();
			var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(milliseconds) };
			timer.Tick += (sender, args) =>
			{
				timer.Stop();
				frame.Continue = false;
			};
			timer.Start();
			Dispatcher.PushFrame(frame);
		}
	}
}
