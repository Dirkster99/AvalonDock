using System;
using FlaUI.Core.AutomationElements;
using FlaUI.Core.Input;
using FlaUI.Core.Tools;
using NUnit.Framework;

namespace AvalonDockTest.FlaUITests
{
    /// <summary>
    /// Regression tests for layout serialization and deserialization.
    /// Covers issues:
    ///   #440 - Facing exception in layout deserialization
    ///   #167 - Deserialising a LayoutDocumentFloatingWindow gives XML error
    ///   #356 - XmlLayoutSerializer memory leak
    ///   #443 - Content not shown after LayoutSerializationCallback
    ///   #392 - How to handle LayoutAnchorable after Deserialize
    /// </summary>
    [TestFixture]
    [Category("FlaUI")]
    public class LayoutSerializationTests : FlaUITestBase
    {
        /// <summary>
        /// Verifies that saving and loading layout preserves documents.
        /// Regression for #440 - Exception in layout deserialization.
        /// </summary>
        [Test, Order(1)]
        public void SaveAndLoadLayout_PreservesDocuments_Issue440()
        {
            var doc1 = FindDocumentTab("Document 1");
            var doc2 = FindDocumentTab("Document 2");
            Assert.That(doc1, Is.Not.Null, "Document 1 should exist before save.");
            Assert.That(doc2, Is.Not.Null, "Document 2 should exist before save.");

            // Save layout via Layout > Save > Layout_1
            ClickMenuItemByName("Layout", "Save", "Layout_1");
            System.Threading.Thread.Sleep(300);

            // Load layout via Layout > Load > Layout_1
            ClickMenuItemByName("Layout", "Load", "Layout_1");
            WaitForLayoutSettled();

            doc1 = FindDocumentTab("Document 1");
            doc2 = FindDocumentTab("Document 2");

            Assert.That(doc1, Is.Not.Null,
                "Document 1 should exist after layout restore (Issue #440).");
            Assert.That(doc2, Is.Not.Null,
                "Document 2 should exist after layout restore (Issue #440).");
        }

        /// <summary>
        /// Verifies that saving and loading layout preserves tool windows.
        /// Regression for #392 - LayoutAnchorable after Deserialize.
        /// </summary>
        [Test, Order(2)]
        public void SaveAndLoadLayout_PreservesToolWindows_Issue392()
        {
            var tool1 = FindToolWindowTab("Tool Window 1");
            var tool2 = FindToolWindowTab("Tool Window 2");
            Assert.That(tool1, Is.Not.Null, "Tool Window 1 should exist before save.");
            Assert.That(tool2, Is.Not.Null, "Tool Window 2 should exist before save.");

            ClickMenuItemByName("Layout", "Save", "Layout_1");
            System.Threading.Thread.Sleep(300);

            ClickMenuItemByName("Layout", "Load", "Layout_1");
            WaitForLayoutSettled();

            tool1 = FindToolWindowTab("Tool Window 1");
            tool2 = FindToolWindowTab("Tool Window 2");

            Assert.That(tool1, Is.Not.Null,
                "Tool Window 1 should exist after layout restore (Issue #392).");
            Assert.That(tool2, Is.Not.Null,
                "Tool Window 2 should exist after layout restore (Issue #392).");
        }

        /// <summary>
        /// Verifies that loading layout after modifications restores original state.
        /// </summary>
        [Test, Order(3)]
        public void LoadLayout_RestoresOriginalState()
        {
            // Save current layout
            ClickMenuItemByName("Layout", "Save", "Layout_2");
            System.Threading.Thread.Sleep(300);

            // Add documents via the button in Document 1
            ActivateDocumentTab("Document 1");
            var addButton = FindByName("Click to add 2 documents");
            addButton?.Click();
            Wait.UntilInputIsProcessed();
            System.Threading.Thread.Sleep(300);

            // Load saved layout to restore original state
            ClickMenuItemByName("Layout", "Load", "Layout_2");
            WaitForLayoutSettled();

            var doc1 = FindDocumentTab("Document 1");
            Assert.That(doc1, Is.Not.Null,
                "Original Document 1 should be present after layout restore.");
        }

        /// <summary>
        /// Verifies that layout save/load does not crash the application.
        /// Regression for #167 - Deserialising a LayoutDocumentFloatingWindow gives XML error.
        /// </summary>
        [Test, Order(4)]
        public void SaveLoadLayout_DoesNotCrash_Issue167()
        {
            for (int i = 0; i < 3; i++)
            {
                ClickMenuItemByName("Layout", "Save", "Layout_3");
                System.Threading.Thread.Sleep(200);

                ClickMenuItemByName("Layout", "Load", "Layout_3");
                System.Threading.Thread.Sleep(300);
            }

            Assert.That(App.HasExited, Is.False,
                "Application should not crash during repeated save/load (Issue #167).");

            var doc1 = FindDocumentTab("Document 1");
            Assert.That(doc1, Is.Not.Null,
                "Document 1 should still be accessible after repeated save/load.");
        }

        /// <summary>
        /// Verifies that documents are accessible after layout restore.
        /// Regression for #443 - Content not shown after LayoutSerializationCallback.
        /// </summary>
        [Test, Order(5)]
        public void AfterLayoutRestore_DocumentsAccessible_Issue443()
        {
            ClickMenuItemByName("Layout", "Save", "Layout_4");
            System.Threading.Thread.Sleep(200);

            ClickMenuItemByName("Layout", "Load", "Layout_4");
            WaitForLayoutSettled();

            var doc1 = FindDocumentTab("Document 1");
            if (doc1 != null)
            {
                doc1.Click();
                Wait.UntilInputIsProcessed();
            }

            Assert.That(doc1, Is.Not.Null,
                "Document 1 should be accessible after layout restore (Issue #443).");
            Assert.That(App.HasExited, Is.False,
                "Application should remain responsive after layout restore (Issue #443).");
        }

        /// <summary>
        /// Verifies that a tool window detached into a standalone window comes back detached after a
        /// layout round trip. This is the end to end counterpart of the DTO level tests: it detaches the
        /// tool window of a plain DockingManager, saves, puts the tool window back, and expects the
        /// restore to recreate the window.
        /// </summary>
        /// <remarks>
        /// The tool window is detached through the Tools menu of the test application, which calls
        /// <c>DockingManager.DetachAnchorableToWindow</c> - the method behind the "Window" entry of the
        /// anchorable context menu. Opening that context menu by mouse in the 50 pixel wide pane of the
        /// test application missed in about one run in five on .NET 11, and once it missed it kept
        /// missing for the rest of the session. The context menu entry itself is covered by
        /// <c>DetachedWindowLifecycleTests</c>.
        /// </remarks>
        [Test, Order(6)]
        public void SaveAndLoadLayout_RestoresDetachedWindow()
        {
            const string toolWindow = "Tool Window 1";

            FocusMainWindow();
            ClickMenuItemByName("Tools", "Detach Tool Window1");

            var detached = WaitForDetachedWindow(toolWindow);
            Assert.That(detached, Is.Not.Null,
                $"'{toolWindow}' should be hosted by a standalone window before saving.");

            FocusMainWindow();
            ClickMenuItemByName("Layout", "Save", "Layout_1");
            System.Threading.Thread.Sleep(500);

            // Put the tool window back, so a restore that ignored the detached state would be visible
            // as the absence of the window rather than as a leftover from before the save.
            detached.AsWindow()?.Close();
            var closed = Retry.WhileFalse(
                () => FindDetachedWindow(toolWindow) == null,
                timeout: TimeSpan.FromSeconds(10),
                interval: TimeSpan.FromMilliseconds(300));
            Assert.That(closed.Result, Is.True, "The standalone window should close before the restore.");

            FocusMainWindow();
            ClickMenuItemByName("Layout", "Load", "Layout_1");
            WaitForLayoutSettled();

            var restored = Retry.WhileNull(
                () => FindDetachedWindow(toolWindow),
                timeout: TimeSpan.FromSeconds(20),
                interval: TimeSpan.FromMilliseconds(400)).Result;

            Assert.That(restored, Is.Not.Null,
                $"'{toolWindow}' was detached when the layout was saved, so restoring it should recreate the standalone window.");
            Assert.That(App.HasExited, Is.False,
                "The application should survive restoring a layout that contains a detached tool window.");

            // Leave the app docked again for any test that follows.
            restored.AsWindow()?.Close();
            Retry.WhileFalse(
                () => FindDetachedWindow(toolWindow) == null,
                timeout: TimeSpan.FromSeconds(10),
                interval: TimeSpan.FromMilliseconds(300));
        }

        /// <summary>Brings the main window back to the front.</summary>
        /// <remarks>
        /// The standalone window is an ordinary top level window: it takes the foreground when it opens and
        /// can cover the menu bar, so the menu driven steps around a detach have to raise the main window
        /// first.
        /// </remarks>
        private void FocusMainWindow()
        {
            try
            {
                MainWindow.SetForeground();
                Wait.UntilInputIsProcessed();
                System.Threading.Thread.Sleep(200);
            }
            catch
            {
                // Best effort - the menu helper retries on its own.
            }
        }

        /// <summary>Finds the standalone window hosting the given tool window.</summary>
        /// <param name="toolWindowName">Title of the tool window.</param>
        /// <returns>The window, or <see langword="null"/> when nothing is detached.</returns>
        private AutomationElement FindDetachedWindow(string toolWindowName)
        {
            var mainHandle = MainWindow?.Properties.NativeWindowHandle.ValueOrDefault ?? IntPtr.Zero;

            try
            {
                foreach (var window in App.GetAllTopLevelWindows(Automation))
                {
                    try
                    {
                        if (window.Properties.NativeWindowHandle.ValueOrDefault == mainHandle) continue;
                        if (window.Title == toolWindowName) return window;
                    }
                    catch
                    {
                        // Window closed while being inspected.
                    }
                }
            }
            catch
            {
                // The application may be shutting down.
            }

            return null;
        }

        /// <summary>Waits until the standalone window is on screen.</summary>
        /// <param name="toolWindowName">Title of the tool window.</param>
        /// <returns>The window.</returns>
        private AutomationElement WaitForDetachedWindow(string toolWindowName)
        {
            return Retry.WhileNull(
                () => FindDetachedWindow(toolWindowName),
                timeout: TimeSpan.FromSeconds(25),
                interval: TimeSpan.FromMilliseconds(400)).Result;
        }
    }
}


