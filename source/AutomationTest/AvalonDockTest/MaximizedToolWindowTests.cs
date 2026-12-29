using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using AvalonDock;
using AvalonDock.Controls;
using AvalonDock.Layout;
using AvalonDock.Themes;
using AvalonDock.Themes.VS;
using AvalonDockTest.TestHelpers;
using NUnit.Framework;

namespace AvalonDockTest
{
	/// <summary>Windows places a maximized window with its sizing border outside the screen. What a floating tool window shows stays inside.</summary>
	[TestFixture]
	[Apartment(ApartmentState.STA)]
	public class MaximizedToolWindowTests : AutomationTestBase
	{
		private static readonly Dictionary<string, Func<Theme>> Themes = new Dictionary<string, Func<Theme>>
		{
			["VS2015"] = () => new VS2015LightTheme(),
			["VS2022"] = () => new VS2022LightTheme(),
			["VS2013"] = () => new Vs2013LightTheme(),
			["Arc"] = () => new ArcLightTheme(),
		};

		[TestCase("VS2015")]
		[TestCase("VS2022")]
		[TestCase("VS2013")]
		[TestCase("Arc")]
		public void TheTitleAndTheContentStayOnTheScreen(string theme)
		{
			var tool = new LayoutAnchorable { Title = "Tool", Content = new System.Windows.Controls.Border() };
			var panel = new LayoutPanel(new LayoutDocumentPane());
			panel.Children.Add(new LayoutAnchorablePane(tool));
			var manager = new DockingManager { Theme = Themes[theme](), Layout = new LayoutRoot { RootPanel = panel } };
			var window = new Window { Content = manager, Width = 600, Height = 400 };
			window.Show();
			try
			{
				tool.Float();
				Settle(window);
				var floating = manager.FloatingWindows.OfType<LayoutAnchorableFloatingWindowControl>().Single();
				var header = (FrameworkElement)floating.Template.FindName("Header", floating);

				floating.WindowState = WindowState.Maximized;
				Settle(window);
				var info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
				Assert.That(GetMonitorInfo(MonitorFromWindow(new WindowInteropHelper(floating).Handle, 2), ref info), Is.True);
				var title = header.PointToScreen(default(Point));
				var content = (FrameworkElement)tool.Content;
				var start = content.PointToScreen(default(Point));
				var end = content.PointToScreen(new Point(content.ActualWidth, content.ActualHeight));
				Assert.Multiple(() =>
				{
					Assert.That(title.X, Is.InRange(info.WorkLeft, info.WorkLeft + 2));
					Assert.That(title.Y, Is.InRange(info.WorkTop, info.WorkTop + 2));
					// The content fills the work area: the frame that sizes the window is of no use while it is maximized.
					Assert.That(start.X, Is.InRange(info.WorkLeft, info.WorkLeft + 2));
					Assert.That(end.X, Is.InRange(info.WorkRight - 2, info.WorkRight));
					Assert.That(end.Y, Is.InRange(info.WorkBottom - 2, info.WorkBottom));
				});

				// As the button of the caption does: a change of the property alone is taken back while the main window owns the window.
				SystemCommands.RestoreWindow(floating);
				Settle(window);
				Assert.That(header.TranslatePoint(default(Point), floating).X, Is.LessThanOrEqualTo(1));
			}
			finally
			{
				window.Close();
			}
		}

		private static void Settle(DispatcherObject window) => window.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);

		[DllImport("user32.dll")]
		private static extern IntPtr MonitorFromWindow(IntPtr window, int flags);

		[DllImport("user32.dll", EntryPoint = "GetMonitorInfoW")]
		[return: MarshalAs(UnmanagedType.Bool)]
		private static extern bool GetMonitorInfo(IntPtr monitor, ref MonitorInfo info);

		[StructLayout(LayoutKind.Sequential)]
		private struct MonitorInfo
		{
			public int Size;
			public int Left, Top, Right, Bottom;
			public int WorkLeft, WorkTop, WorkRight, WorkBottom;
			public int Flags;
		}
	}
}
