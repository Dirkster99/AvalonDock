using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Xml.Serialization;
using AvalonDock;
using AvalonDock.Controls;
using AvalonDock.Core.Serialization.Dto;
using AvalonDock.Layout;
using NUnit.Framework;

namespace AvalonDockTest
{
	/// <summary>
	/// The preview document tab: the preview content stays behind the other children of its
	/// <see cref="LayoutDocumentPane"/>, and a layout has one preview at most.
	/// </summary>
	[TestFixture]
	[Apartment(ApartmentState.STA)]
	public class PreviewDocumentTests
	{
		private static LayoutDocumentPane CreatePane(out LayoutDocument a, out LayoutDocument b, out LayoutDocument c, out LayoutDocument d)
		{
			var pane = new LayoutDocumentPane();
			pane.Children.Add(a = new LayoutDocument { Title = "A", ContentId = "a" });
			pane.Children.Add(b = new LayoutDocument { Title = "B", ContentId = "b" });
			pane.Children.Add(c = new LayoutDocument { Title = "C", ContentId = "c" });
			pane.Children.Add(d = new LayoutDocument { Title = "D", ContentId = "d" });
			return pane;
		}

		private static LayoutRoot CreateRoot(LayoutDocumentPane pane) => new LayoutRoot { RootPanel = new LayoutPanel(pane) };

		private static string Order(LayoutDocumentPane pane) => string.Concat(pane.Children.Select(child => child.Title));

		[Test]
		public void Preview_MovesTheTabBehindTheOthers()
		{
			var pane = CreatePane(out var a, out _, out _, out _);

			a.IsPreview = true;

			Assert.That(Order(pane), Is.EqualTo("BCDA"));
		}

		[Test]
		public void Insert_And_Move_KeepThePreviewLast()
		{
			var pane = CreatePane(out _, out var b, out _, out _);
			b.IsPreview = true;
			Assert.That(Order(pane), Is.EqualTo("ACDB"));

			pane.Children.Add(new LayoutDocument { Title = "X" });
			Assert.That(Order(pane), Is.EqualTo("ACDXB"), "A tab added at the end goes in front of the preview.");

			pane.MoveChild(0, 4);
			Assert.That(Order(pane), Is.EqualTo("CDXAB"), "A tab cannot be moved behind the preview.");

			pane.MoveChild(4, 0);
			Assert.That(Order(pane), Is.EqualTo("CDXAB"), "The preview cannot be moved in front of another tab.");
		}

		[Test]
		public void Preview_ReplacesTheCurrentPreviewOfTheLayout()
		{
			var pane = CreatePane(out var a, out var b, out _, out _);
			var other = new LayoutDocumentPane();
			var e = new LayoutDocument { Title = "E" };
			other.Children.Add(e);
			var root = new LayoutRoot { RootPanel = new LayoutPanel(pane) };
			root.RootPanel.Children.Add(other);

			a.IsPreview = true;
			b.IsPreview = true;

			Assert.That(Order(pane), Is.EqualTo("CDB"), "The previous preview is closed.");
			Assert.That(a.Parent, Is.Null);

			// The rule holds across the panes of the layout.
			e.IsPreview = true;
			Assert.That(Order(pane), Is.EqualTo("CD"));
			Assert.That(root.Descendents().OfType<LayoutContent>().Count(content => content.IsPreview), Is.EqualTo(1));
		}

		[Test]
		public void AddingAPreview_ReplacesTheCurrentPreviewOfTheLayout()
		{
			var pane = CreatePane(out _, out _, out _, out var d);
			CreateRoot(pane);
			d.IsPreview = true;

			pane.InsertChildAt(0, new LayoutDocument { Title = "P", IsPreview = true });

			Assert.That(Order(pane), Is.EqualTo("ABCP"));
		}

		[Test]
		public void AddingAPreviewToAPaneThatHoldsOnlyThePreview_KeepsThePane()
		{
			var pane = CreatePane(out _, out _, out _, out _);
			var previewPane = new LayoutDocumentPane();
			var e = new LayoutDocument { Title = "E", IsPreview = true };
			previewPane.Children.Add(e);
			var group = new LayoutDocumentPaneGroup(pane);
			group.Children.Add(previewPane);
			var root = new LayoutRoot { RootPanel = new LayoutPanel(group) };

			previewPane.Children.Add(new LayoutDocument { Title = "P", IsPreview = true });

			Assert.That(e.Parent, Is.Null, "The previous preview is closed.");
			Assert.That(Order(previewPane), Is.EqualTo("P"));
			Assert.That(root.Descendents().OfType<LayoutDocumentPane>(), Does.Contain(previewPane), "The pane was never empty, so it is still part of the layout.");
		}

		[Test]
		public void LayoutItem_FollowsTheModelAndTheCommandKeepsTheTabOpen()
		{
			var pane = CreatePane(out var a, out _, out _, out _);
			var manager = new DockingManager { Layout = CreateRoot(pane) };
			var item = manager.GetLayoutItemFromModel(a);
			Assert.That(item.KeepOpenCommand.CanExecute(null), Is.False, "Only the preview can be kept open.");

			a.IsPreview = true;
			Assert.That(item.IsPreview, Is.True, "The item follows its model.");
			Assert.That(item.KeepOpenCommand.CanExecute(null), Is.True);

			item.KeepOpenCommand.Execute(null);
			Assert.That(a.IsPreview, Is.False);
			Assert.That(item.IsPreview, Is.False);
			Assert.That(Order(pane), Is.EqualTo("BCDA"), "A kept tab stays where it is.");

			item.IsPreview = true;
			Assert.That(a.IsPreview, Is.True, "The model follows its item.");
		}

		[Test]
		public void APreviewThatRefusesToClose_StaysAsAnOrdinaryTab()
		{
			var pane = CreatePane(out var a, out var b, out _, out _);
			CreateRoot(pane);
			a.IsPreview = true;
			a.Closing += (sender, e) => e.Cancel = true;

			b.IsPreview = true;

			Assert.That(Order(pane), Is.EqualTo("CDAB"));
			Assert.That(a.IsPreview, Is.False);
			Assert.That(b.IsPreview, Is.True);
		}

		[Test]
		public void Pinning_KeepsThePreviewOpen_And_PreviewingUnpins()
		{
			var pane = CreatePane(out var a, out _, out _, out var d);
			CreateRoot(pane);

			d.IsPreview = true;
			d.IsPinned = true;
			Assert.That(d.IsPreview, Is.False);
			Assert.That(Order(pane), Is.EqualTo("DABC"));

			d.IsPreview = true;
			Assert.That(d.IsPinned, Is.False);
			Assert.That(Order(pane), Is.EqualTo("ABCD"));

			// A kept tab is not replaced by the next preview.
			d.IsPreview = false;
			a.IsPreview = true;
			Assert.That(Order(pane), Is.EqualTo("BCDA"));
		}

		[Test]
		public void Preview_KeepsTheSelection_And_RaisesPropertyChangedOnce()
		{
			var pane = CreatePane(out var a, out _, out var c, out _);
			pane.SelectedContentIndex = 2;
			var changes = new List<string>();
			a.PropertyChanged += (sender, e) => changes.Add(e.PropertyName);

			a.IsPreview = true;
			a.IsPreview = true;

			Assert.That(pane.SelectedContent, Is.SameAs(c));
			Assert.That(changes.Count(name => name == nameof(LayoutContent.IsPreview)), Is.EqualTo(1));
		}

		[Test]
		public void APreviewThatCannotBeClosed_StaysAsAnOrdinaryTab()
		{
			var pane = CreatePane(out var a, out var b, out _, out _);
			CreateRoot(pane);
			a.IsPreview = true;
			a.CanClose = false;

			b.IsPreview = true;

			Assert.That(Order(pane), Is.EqualTo("CDAB"));
			Assert.That(a.IsPreview, Is.False);
			Assert.That(b.IsPreview, Is.True);
		}

		[Test]
		public void TheReplacedPreview_IsClosedWithTheCloseCommandOfItsLayoutItem()
		{
			var pane = CreatePane(out var a, out var b, out _, out _);
			var manager = new DockingManager { Layout = CreateRoot(pane) };
			a.IsPreview = true;
			var command = new CountingCommand();
			manager.GetLayoutItemFromModel(a).CloseCommand = command;

			b.IsPreview = true;

			Assert.That(command.Executed, Is.EqualTo(1), "The application's close command decides what closing means.");
			Assert.That(Order(pane), Is.EqualTo("CDAB"), "The command left the tab open, so it stays as an ordinary one.");
			Assert.That(a.IsPreview, Is.False);
			Assert.That(b.IsPreview, Is.True);
		}

		[Test]
		public void ReplaceChild_WithAPreview_RemovesTheReplacedChild()
		{
			var pane = CreatePane(out var a, out _, out _, out _);
			CreateRoot(pane);

			pane.ReplaceChild(a, new LayoutDocument { Title = "P", IsPreview = true });

			Assert.That(Order(pane), Is.EqualTo("BCDP"), "The preview went to the end, and A is the child that left.");
		}

		[Test]
		public void ReplaceChild_OfThePreviewWithAPreview_LeavesTheNewOne()
		{
			var pane = CreatePane(out _, out _, out _, out var d);
			CreateRoot(pane);
			d.IsPreview = true;

			pane.ReplaceChild(d, new LayoutDocument { Title = "P", IsPreview = true });

			Assert.That(Order(pane), Is.EqualTo("ABCP"));
		}

		[Test]
		public void SettingAChildByIndex_FollowsTheRulesOfAnInsertion()
		{
			var pane = CreatePane(out _, out _, out _, out var d);
			CreateRoot(pane);
			d.IsPreview = true;

			pane.Children[0] = new LayoutDocument { Title = "P", IsPreview = true };

			Assert.That(Order(pane), Is.EqualTo("BCP"), "The new preview went to the end and replaced the current one.");

			pane.ReplaceChildAt(1, new LayoutDocument { Title = "Q", IsPinned = true });

			Assert.That(Order(pane), Is.EqualTo("QBP"), "A pinned child goes in front.");
		}

		[Test]
		public void PanesThatJoinALayoutWithAPreviewEach_LeaveOnePreview()
		{
			var first = CreatePane(out var a, out _, out _, out _);
			a.IsPreview = true;
			var second = new LayoutDocumentPane();
			var x = new LayoutDocument { Title = "X", IsPreview = true };
			second.Children.Add(new LayoutDocument { Title = "W" });
			second.Children.Add(x);
			var panel = new LayoutPanel();
			panel.Children.Add(first);
			panel.Children.Add(second);

			var root = new LayoutRoot { RootPanel = panel };

			Assert.That(root.Descendents().OfType<LayoutContent>().Where(content => content.IsPreview), Is.EqualTo(new[] { x }));
			Assert.That(Order(first), Is.EqualTo("BCD"), "The preview that was replaced is closed.");
		}

		[Test]
		public void APaneThatJoinsALayoutWithAPreview_ReplacesTheCurrentPreview()
		{
			var first = CreatePane(out var a, out _, out _, out _);
			var root = CreateRoot(first);
			a.IsPreview = true;
			var second = new LayoutDocumentPane();
			var x = new LayoutDocument { Title = "X", IsPreview = true };
			second.Children.Add(x);

			// As for a shown panel: a collection with several listeners refuses a change made while it announces one.
			root.RootPanel.Children.CollectionChanged += (sender, e) => { };
			Assert.That(() => root.RootPanel.Children.Add(second), Throws.Nothing);

			Assert.That(root.Descendents().OfType<LayoutContent>().Where(content => content.IsPreview), Is.EqualTo(new[] { x }));
			Assert.That(Order(first), Is.EqualTo("BCD"));
		}

		[Test]
		public void AnAnchorableAddedAsThePreview_ReplacesTheCurrentPreview()
		{
			var pane = CreatePane(out var a, out _, out _, out _);
			var root = CreateRoot(pane);
			a.IsPreview = true;
			var anchorablePane = new LayoutAnchorablePane();
			root.RootPanel.Children.Add(anchorablePane);
			var tool = new LayoutAnchorable { Title = "T", IsPreview = true };

			anchorablePane.Children.Add(tool);

			Assert.That(root.Descendents().OfType<LayoutContent>().Where(content => content.IsPreview), Is.EqualTo(new LayoutContent[] { tool }));
			Assert.That(Order(pane), Is.EqualTo("BCD"));
		}

		[Test]
		public void Preview_And_Pin_OfAnotherTab_KeepTheSelectedOne()
		{
			var pane = CreatePane(out var a, out var b, out _, out var d);
			pane.SelectedContentIndex = 1;

			a.IsPreview = true;

			Assert.That(Order(pane), Is.EqualTo("BCDA"));
			Assert.That(pane.SelectedContent, Is.SameAs(b), "B took the index the preview left.");
			Assert.That(pane.Children.Where(child => child.IsSelected), Is.EqualTo(new[] { b }));

			d.IsPinned = true;

			Assert.That(Order(pane), Is.EqualTo("DBCA"));
			Assert.That(pane.SelectedContent, Is.SameAs(b));
			Assert.That(pane.Children.Where(child => child.IsSelected), Is.EqualTo(new[] { b }));
		}

		[Test]
		public void Pane_AnnouncesItsPreviewChild_WhenAPreviewIsAdded()
		{
			var pane = CreatePane(out _, out _, out _, out _);
			CreateRoot(pane);
			var announced = 0;
			pane.PropertyChanged += (sender, e) =>
			{
				if (e.PropertyName == nameof(LayoutDocumentPane.PreviewChild)) announced++;
			};

			pane.Children.Add(new LayoutDocument { Title = "P", IsPreview = true });

			Assert.That(announced, Is.GreaterThan(0), "A listener that read no preview before now hears of this one.");
		}

		[Test]
		public void SettingAChildByIndex_ToAPreviewTheItemStyleMarks_KeepsTheOrderOfTheOthers()
		{
			var pane = CreatePane(out _, out _, out _, out var d);
			var manager = new DockingManager { Layout = CreateRoot(pane), LayoutItemContainerStyleSelector = new PreviewStyleSelector() };
			d.IsPreview = true;

			pane.Children[0] = new LayoutDocument { Title = "P", Content = PreviewStyleSelector.PreviewContent };

			Assert.That(Order(pane), Is.EqualTo("BCP"), "The style moved the new preview before the replacement was through.");
			Assert.That(manager.Layout.Descendents().OfType<LayoutContent>().Count(content => content.IsPreview), Is.EqualTo(1));
		}

		[Test]
		public void APaneThatJoinsWithAPreviewTheItemStyleMarks_ReplacesAPreviewThatIsAloneInItsPane()
		{
			var first = new LayoutDocumentPane();
			var a = new LayoutDocument { Title = "A" };
			first.Children.Add(a);
			var root = CreateRoot(first);
			var manager = new DockingManager { Layout = root, LayoutItemContainerStyleSelector = new PreviewStyleSelector() };
			a.IsPreview = true;
			var second = new LayoutDocumentPane();
			var preview = new LayoutDocument { Title = "P", Content = PreviewStyleSelector.PreviewContent };
			second.Children.Add(preview);

			// Closing A empties its pane, which the panel then drops: not while the panel announces the new pane.
			root.RootPanel.Children.CollectionChanged += (sender, e) => { };
			Assert.That(() => root.RootPanel.Children.Add(second), Throws.Nothing);

			Assert.That(manager.Layout.Descendents().OfType<LayoutContent>().Where(content => content.IsPreview), Is.EqualTo(new LayoutContent[] { preview }));
			Assert.That(first.Children, Does.Not.Contain(a), "The previous preview was closed.");
		}

		[Test]
		public void APreviewSetByTheItemStyleWhileItIsAdded_ReplacesTheCurrentPreview()
		{
			var pane = CreatePane(out var a, out _, out _, out _);
			var manager = new DockingManager { Layout = CreateRoot(pane), LayoutItemContainerStyleSelector = new PreviewStyleSelector() };
			a.IsPreview = true;

			// A shown pane listens to its children as well, and a collection with several listeners
			// refuses a change made while it announces one.
			pane.Children.CollectionChanged += (sender, e) => { };

			var preview = new LayoutDocument { Title = "P", Content = PreviewStyleSelector.PreviewContent };
			Assert.That(() => pane.Children.Insert(0, preview), Throws.Nothing);

			Assert.That(preview.IsPreview, Is.True, "The style marked the new content.");
			Assert.That(manager.GetLayoutItemFromModel(preview).IsPreview, Is.True);
			Assert.That(Order(pane), Is.EqualTo("BCDP"), "The previous preview was closed and the new one moved behind the others.");
		}

		[Test]
		public void Pane_AnnouncesItsPreviewChild_AlsoWhenTheChildStaysInPlace()
		{
			var pane = CreatePane(out _, out _, out _, out var d);
			CreateRoot(pane);
			var announced = 0;
			pane.PropertyChanged += (sender, e) =>
			{
				if (e.PropertyName == nameof(LayoutDocumentPane.PreviewChild)) announced++;
			};

			d.IsPreview = true;

			Assert.That(Order(pane), Is.EqualTo("ABCD"), "The last child did not move.");
			Assert.That(announced, Is.EqualTo(1));
			Assert.That(pane.PreviewChild, Is.SameAs(d));

			d.IsPreview = false;

			Assert.That(announced, Is.EqualTo(2));
			Assert.That(pane.PreviewChild, Is.Null);
		}

		[Test]
		public void Preview_IsNotWrittenToALayoutFile()
		{
			var serializer = new XmlSerializer(typeof(LayoutDocumentDto));
			using var writer = new StringWriter();
			serializer.Serialize(writer, new LayoutDocumentDto { Title = "A", ContentId = "a" });

			Assert.That(typeof(LayoutContentDto).GetProperty("IsPreview"), Is.Null);
			Assert.That(writer.ToString(), Does.Not.Contain("IsPreview"));
		}

		private sealed class CountingCommand : ICommand
		{
			public event EventHandler CanExecuteChanged
			{
				add { }
				remove { }
			}

			public int Executed { get; private set; }

			public bool CanExecute(object parameter) => true;

			public void Execute(object parameter) => Executed++;
		}

		private sealed class PreviewStyleSelector : StyleSelector
		{
			public const string PreviewContent = "preview";

			private readonly Style _previewStyle = CreatePreviewStyle();

			public override Style SelectStyle(object item, DependencyObject container) => Equals(item, PreviewContent) ? _previewStyle : null;

			private static Style CreatePreviewStyle()
			{
				var style = new Style(typeof(LayoutItem));
				style.Setters.Add(new Setter(LayoutItem.IsPreviewProperty, true));
				return style;
			}
		}
	}
}
