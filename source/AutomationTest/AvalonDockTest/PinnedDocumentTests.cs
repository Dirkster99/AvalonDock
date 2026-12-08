using System.IO;
using System.Linq;
using System.Threading;
using System.Xml.Serialization;
using AvalonDock;
using AvalonDock.Core;
using AvalonDock.Core.Serialization.Dto;
using AvalonDock.Layout;
using AvalonDock.Serializer.Json;
using AvalonDock.Serializer.Xml;
using NUnit.Framework;

namespace AvalonDockTest
{
	/// <summary>
	/// Pinned document tabs: a pinned content stays in front of the other children of its
	/// <see cref="LayoutDocumentPane"/>, whichever way a child is added or moved.
	/// </summary>
	[TestFixture]
	[Apartment(ApartmentState.STA)]
	public class PinnedDocumentTests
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

		private static string Order(LayoutDocumentPane pane) => string.Concat(pane.Children.Select(child => child.Title));

		[Test]
		public void Pin_MovesTheTabBehindTheOtherPinnedTabs()
		{
			var pane = CreatePane(out _, out var b, out _, out var d);

			d.IsPinned = true;
			Assert.That(Order(pane), Is.EqualTo("DABC"));

			b.IsPinned = true;
			Assert.That(Order(pane), Is.EqualTo("DBAC"));
			Assert.That(pane.PinnedChildrenCount, Is.EqualTo(2));
		}

		[Test]
		public void Unpin_MovesTheTabToTheFrontOfTheUnpinnedTabs()
		{
			var pane = CreatePane(out _, out var b, out _, out var d);
			d.IsPinned = true;
			b.IsPinned = true;

			d.IsPinned = false;

			Assert.That(Order(pane), Is.EqualTo("BDAC"));
			Assert.That(pane.PinnedChildrenCount, Is.EqualTo(1));
		}

		[Test]
		public void Insert_KeepsPinnedTabsInFront()
		{
			var pane = CreatePane(out var a, out _, out _, out _);
			a.IsPinned = true;

			pane.InsertChildAt(0, new LayoutDocument { Title = "X" });
			Assert.That(Order(pane), Is.EqualTo("AXBCD"), "An unpinned tab cannot be inserted in front of a pinned one.");

			pane.Children.Add(new LayoutDocument { Title = "P", IsPinned = true });
			Assert.That(Order(pane), Is.EqualTo("APXBCD"), "A pinned tab added at the end joins the pinned tabs.");
		}

		[Test]
		public void Move_CannotCrossThePinBoundary()
		{
			var pane = CreatePane(out var a, out var b, out _, out _);
			a.IsPinned = true;
			b.IsPinned = true;

			pane.MoveChild(3, 0);
			Assert.That(Order(pane), Is.EqualTo("ABDC"), "An unpinned tab stops behind the pinned ones.");

			pane.MoveChild(0, 3);
			Assert.That(Order(pane), Is.EqualTo("BADC"), "A pinned tab stays among the pinned ones.");
		}

		[Test]
		public void WithoutPinnedTabs_OrderingIsUnchanged()
		{
			var pane = CreatePane(out _, out _, out _, out _);

			pane.InsertChildAt(0, new LayoutDocument { Title = "X" });
			pane.MoveChild(4, 1);

			Assert.That(Order(pane), Is.EqualTo("XDABC"));
		}

		[Test]
		public void Pin_KeepsTheSelectedContent()
		{
			var pane = CreatePane(out _, out var b, out _, out var d);
			pane.SelectedContentIndex = 1;

			d.IsPinned = true;
			Assert.That(pane.SelectedContent, Is.SameAs(b));

			b.IsPinned = true;
			Assert.That(pane.SelectedContent, Is.SameAs(b));
			Assert.That(pane.SelectedContentIndex, Is.EqualTo(pane.Children.IndexOf(b)));
		}

		[Test]
		public void Pin_RaisesPropertyChanged()
		{
			var document = new LayoutDocument();
			var raised = 0;
			document.PropertyChanged += (s, e) => raised += e.PropertyName == nameof(LayoutContent.IsPinned) ? 1 : 0;

			document.IsPinned = true;
			document.IsPinned = true;

			Assert.That(raised, Is.EqualTo(1));
		}

		[Test]
		public void Dto_WritesIsPinnedOnlyWhenPinned_AndReadsFilesWithoutIt()
		{
			var serializer = new XmlSerializer(typeof(LayoutDocumentDto));

			string Write(LayoutDocumentDto dto)
			{
				using var writer = new StringWriter();
				serializer.Serialize(writer, dto);
				return writer.ToString();
			}

			Assert.That(Write(new LayoutDocumentDto { Title = "A" }), Does.Not.Contain("IsPinned"));

			var pinnedXml = Write(new LayoutDocumentDto { Title = "A", IsPinned = true });
			Assert.That(pinnedXml, Does.Contain("IsPinned=\"true\""));

			using var pinnedReader = new StringReader(pinnedXml);
			Assert.That(((LayoutDocumentDto)serializer.Deserialize(pinnedReader)).IsPinned, Is.True);

			using var legacyReader = new StringReader("<LayoutDocument Title=\"A\" />");
			Assert.That(((LayoutDocumentDto)serializer.Deserialize(legacyReader)).IsPinned, Is.False);
		}

		[Test]
		public void LayoutItem_FollowsTheModelAndTheCommandTogglesIt()
		{
			var pane = CreatePane(out var a, out var b, out _, out _);
			var manager = new DockingManager { Layout = new LayoutRoot { RootPanel = new LayoutPanel(new LayoutDocumentPaneGroup(pane)) } };
			var item = manager.GetLayoutItemFromModel(b);

			b.IsPinned = true;
			Assert.That(item.IsPinned, Is.True, "The item follows its model.");

			item.IsPinned = false;
			Assert.That(b.IsPinned, Is.False, "The model follows its item.");

			Assert.That(item.TogglePinCommand.CanExecute(null), Is.True);
			item.TogglePinCommand.Execute(null);
			Assert.That(b.IsPinned, Is.True);
			Assert.That(Order(pane), Is.EqualTo("BACD"));
			Assert.That(a.IsPinned, Is.False);
		}

		[Test]
		public void CloseAllButPinned_ClosesOnlyTheUnpinnedDocuments()
		{
			var pane = CreatePane(out var a, out _, out var c, out _);
			var manager = new DockingManager { Layout = new LayoutRoot { RootPanel = new LayoutPanel(new LayoutDocumentPaneGroup(pane)) } };
			a.IsPinned = true;
			c.IsPinned = true;
			var command = manager.GetLayoutItemFromModel(a).CloseAllButPinnedCommand;

			Assert.That(command.CanExecute(null), Is.True);
			command.Execute(null);

			Assert.That(Order(pane), Is.EqualTo("AC"));
			Assert.That(command.CanExecute(null), Is.False, "Nothing is left to close.");
		}

		[TestCase(false)]
		[TestCase(true)]
		public void LayoutRoundTrip_RestoresPinnedTabsInFront(bool json)
		{
			var pane = CreatePane(out _, out _, out var c, out _);
			c.IsPinned = true;
			var source = new DockingManager { Layout = new LayoutRoot { RootPanel = new LayoutPanel(new LayoutDocumentPaneGroup(pane)) } };
			var target = new DockingManager();

			using var stream = new MemoryStream();
			(json ? (LayoutSerializerBase)new JsonLayoutSerializer(source) : new XmlLayoutSerializer(source)).Serialize(stream);
			stream.Position = 0;

			LayoutSerializerBase serializer = json ? new JsonLayoutSerializer(target) : new XmlLayoutSerializer(target);
			serializer.LayoutSerializationCallback += (s, e) => e.Content = new object();
			serializer.Deserialize(stream);

			var restored = target.Layout.Descendents().OfType<LayoutDocumentPane>().Single();
			Assert.That(Order(restored), Is.EqualTo("CABD"));
			Assert.That(restored.Children.Select(child => child.IsPinned), Is.EqualTo(new[] { true, false, false, false }));
		}
	}
}
