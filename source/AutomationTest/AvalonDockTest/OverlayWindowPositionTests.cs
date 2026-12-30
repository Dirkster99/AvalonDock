using System;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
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
	/// <summary>
	/// The window with the docking marks covers the docking manager during a drag, at every display scale.
	/// Uses the real mouse. At a display scale of 100 % the test cannot fail: units and pixels are the same there.
	/// </summary>
	[TestFixture]
	[Apartment(ApartmentState.STA)]
	[Category("FlaUI")]
	public class OverlayWindowPositionTests : AutomationTestBase
	{
		/// <summary>While a floating tool is dragged over the docking manager, the overlay window starts where the manager starts.</summary>
		[Test]
		public void DraggingOverTheManager_ShowsTheOverlayOnTheManager()
		{
			var tool = new LayoutAnchorable { Title = "Tool", Content = new TextBox() };
			var panel = new LayoutPanel(new LayoutDocumentPane(new LayoutDocument { Title = "Document", Content = new TextBox() }));
			panel.Children.Add(new LayoutAnchorablePane(tool) { DockWidth = new GridLength(250) });
			var manager = new DockingManager { Layout = new LayoutRoot { RootPanel = panel } };
			var window = new Window { Content = manager, Left = 300, Top = 200, Width = 900, Height = 600, Topmost = true };
			window.Show();
			window.Activate();
			try
			{
				Pump(300);
				manager.GetLayoutItemFromModel(tool).FloatCommand.Execute(null);
				Pump(300);
				var floating = manager.FloatingWindows.Single();
				var title = floating.PointToScreen(new Point(60, 12));
				var from = new DrawingPoint((int)title.X, (int)title.Y);
				var over = manager.PointToScreen(new Point(manager.ActualWidth / 3, manager.ActualHeight / 2));
				var to = new DrawingPoint((int)over.X, (int)over.Y);
				var expected = manager.PointToScreen(new Point(0, 0));
				var found = default(NativeRect);
				var shown = false;

				RunInput(() =>
				{
					Mouse.Position = from;
					Thread.Sleep(200);
					Mouse.Down(MouseButton.Left);
					MoveSlowly(from, to);
					Thread.Sleep(500);
					manager.Dispatcher.Invoke(() =>
					{
						var overlay = window.OwnedWindows.OfType<OverlayWindow>().FirstOrDefault(candidate => candidate.IsVisible);
						if (overlay == null) return;
						shown = GetWindowRect(new WindowInteropHelper(overlay).Handle, out found);
					});
				});

				Assert.That(shown, Is.True, "No overlay window was shown during the drag.");
				Assert.That(found.Left, Is.EqualTo(expected.X).Within(2), $"The overlay window is at {found.Left}, {found.Top}; the manager at {expected.X}, {expected.Y}.");
				Assert.That(found.Top, Is.EqualTo(expected.Y).Within(2), $"The overlay window is at {found.Left}, {found.Top}; the manager at {expected.X}, {expected.Y}.");
			}
			finally
			{
				window.Close();
			}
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

		[DllImport("user32.dll")]
		[return: MarshalAs(UnmanagedType.Bool)]
		private static extern bool GetWindowRect(IntPtr window, out NativeRect rect);

		[StructLayout(LayoutKind.Sequential)]
		private struct NativeRect
		{
			public int Left;
			public int Top;
			public int Right;
			public int Bottom;
		}
	}
}
