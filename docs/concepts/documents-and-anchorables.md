---
title: Documents & Anchorables
layout: default
parent: Concepts
nav_order: 3
description: "Understanding the two types of dockable content in AvalonDock."
---

# Documents & Anchorables

AvalonDock distinguishes between two types of dockable content: **Documents** and **Anchorables** (tool windows). Understanding the difference is essential for building effective docking layouts.

---

## At a Glance

| Feature | LayoutDocument | LayoutAnchorable |
|:--------|:---------------|:-----------------|
| **Typical use** | File editors, viewers | Tool windows, panels |
| **Closable by default** | ✅ Yes | ❌ No |
| **Hideable by default** | ❌ No | ✅ Yes |
| **Can auto-hide** | ❌ No | ✅ Yes |
| **Can float** | ✅ Yes | ✅ Yes |
| **IDE equivalent** | Editor tabs | Solution Explorer, Properties, Output |

---

## LayoutDocument

A `LayoutDocument` represents a piece of content that the user is actively working on — like a file in an editor. Documents:

- Live in a `LayoutDocumentPane`
- Are **closable** by default (`CanClose = true`)
- Cannot be **hidden** (`CanHide = false`)
- Cannot be **auto-hidden** to a side tab
- Appear as tabs in the document well

```xml
<avalonDock:LayoutDocumentPane>
    <avalonDock:LayoutDocument Title="MainWindow.xaml"
                               ContentId="mainWindow"
                               CanClose="True">
        <TextBox Text="Document content" AcceptsReturn="True" />
    </avalonDock:LayoutDocument>
</avalonDock:LayoutDocumentPane>
```

### Key Properties

| Property | Type | Description |
|:---------|:-----|:------------|
| `Title` | `string` | Display title shown on the tab. |
| `ContentId` | `string` | Unique identifier used for serialization and lookup. |
| `Content` | `object` | The UI content to display. |
| `CanClose` | `bool` | Whether the document can be closed. Default: `true`. |
| `CanFloat` | `bool` | Whether the document can be floated. Default: `true`. |
| `IsActive` | `bool` | Whether this document is currently active/focused. |
| `IsSelected` | `bool` | Whether this document's tab is selected in its pane. |
| `IsPinned` | `bool` | Whether the tab is pinned. Default: `false`. See [Pinned Tabs](#pinned-tabs). |
| `IsPreview` | `bool` | Whether this is the preview tab. Default: `false`. See [Preview Tab](#preview-tab). |
| `TabColor` | `Brush` | A color that marks the tab. Default: `null`. See [Tab Color](#tab-color). |
| `IconSource` | `ImageSource` | Icon displayed on the tab. |
| `ToolTip` | `object` | Tooltip shown when hovering the tab. |

`IconSource` is rendered by the default document header template of the themes that also show
icons on tool window tabs — the built-in default plus Aero, Metro, VS2010 and Expression. The
VS2013, VS, VS2022 and Arc themes deliberately render title-only headers everywhere; to show an
icon there, supply your own `DockingManager.DocumentHeaderTemplate`. Leaving `IconSource` unset
costs nothing: the icon column collapses and the header looks exactly as it would without it.

### Pinned Tabs

A pinned tab stays in front of the other tabs of its `LayoutDocumentPane`, as in Visual Studio. Set
`LayoutContent.IsPinned`, bind `LayoutItem.IsPinned` in a `LayoutItemContainerStyle`, or let the user
choose **Pin Tab** / **Unpin Tab** from the tab's context menu.

```csharp
document.IsPinned = true;   // becomes the last pinned tab
document.IsPinned = false;  // becomes the first of the other tabs
```

- The pane keeps the pinned tabs first whichever way a tab is added, moved or dropped: a tab
  cannot be dragged across the boundary between the pinned and the other tabs.
- A selected tab that overflows is brought to the front of the unpinned tabs, not in front of the
  pinned ones.
- **Close All But Pinned** (`LayoutItem.CloseAllButPinnedCommand`) closes every other document;
  **Close All** and **Close All But This** still close pinned documents too.
- `IsPinned` is stored in the layout file, so pinned tabs are restored pinned.
- Every built-in theme shows a pin button on a pinned tab and offers the context menu entries.

A pane without pinned tabs behaves exactly as before.

#### A Row for the Pinned Tabs

By default the pinned tabs share the row of the other tabs. Set
`DockingManager.DocumentPinnedTabsInSeparateRow` to give them rows of their own, above the others:

```xml
<DockingManager DocumentPinnedTabsInSeparateRow="True" />
```

- Every pinned tab is shown: pinned tabs that do not fit in one row wrap onto another.
- The other tabs keep their single row below, where a tab that does not fit is hidden and a
  selected one is brought to the front, as before.
- A pane whose tabs are all pinned, or all unpinned, has one row.

The setting is a display preference of the `DockingManager` and is not stored in the layout file.
It works in every theme, because the rows are laid out by `DocumentPaneTabPanel`. A theme or a
custom pane template can set `DocumentPaneTabPanel.PinnedTabsInSeparateRow` on its panel to decide
for itself instead of following the `DockingManager`.

#### A Pin Button on Every Tab

By default only a pinned tab shows a pin button, which unpins it. Set
`DockingManager.ShowPinButtonOnUnpinnedDocumentTabs` to let the user pin a tab from its header too:

```xml
<DockingManager ShowPinButtonOnUnpinnedDocumentTabs="True" />
```

- An unpinned tab then shows the pin button while it is selected or the pointer is over it. The
  glyph is turned on its side and the tooltip reads **Pin Tab**.
- Every unpinned tab keeps room for the button, so a tab does not change width when the button
  appears.
- The button belongs to the document tab template of every built-in theme. A custom tab template
  without a `DocumentPinButton` ignores the setting; the context menu still offers **Pin Tab**.
- The [preview tab](#preview-tab) shows no pin button: it has its keep-open button there. Its
  context menu still offers **Pin Tab**, which keeps it open and pins it.

The setting is a display preference of the `DockingManager` and is not stored in the layout file.

### Tabs on a Side

By default the tabs of a document pane are above its documents. Set
`DockingManager.DocumentTabsPlacement` to list them on the left or the right instead, as Visual
Studio's vertical tabs do:

```xml
<DockingManager DocumentTabsPlacement="Left" />
```

- The tabs are listed one below the other, each as wide as the list, with the title on the left
  and the buttons on the right. The list is as wide as its widest tab.
- A tab that does not fit in the height of the pane is hidden, and a selected one is brought to
  the front, as in a row of tabs. Pinned tabs stay first, and the [preview tab](#preview-tab) is
  shown below the tabs that fit.
- The button that lists all documents of the pane moves below the list.
- `DocumentTabsWrap` and `DocumentPinnedTabsInSeparateRow` only apply to tabs above the documents.

The default theme and the VS2013 themes support it. Any other theme, and `Dock.Bottom` in every
theme, keeps the tabs above the documents: the list is laid out by `DocumentPaneTabPanel`, but
only a pane template that can move the panel to a side sets its `TabsPlacement`. A custom pane
template does the same to support it.

The setting is a display preference of the `DockingManager` and is not stored in the layout file.

### Tab Appearance

A few display preferences of the `DockingManager` change how the document tabs look, as the tab
options of Visual Studio do:

```xml
<DockingManager
    ShowCloseButtonOnDocumentTabs="False"
    BoldSelectedDocumentTabs="True"
    DocumentTabMinWidth="80"
    DocumentTabMaxWidth="240" />
```

- `ShowCloseButtonOnDocumentTabs` (default `True`): without the button a document is still closed
  from the context menu of its tab, with the middle mouse button or by a command.
- `BoldSelectedDocumentTabs` (default `False`): the selected tab of each pane shows its title in
  bold.
- `DocumentTabMinWidth` (default `0`) and `DocumentTabMaxWidth` (default: no limit): a tab is as
  wide as its content within these limits. A maximum below the minimum loses to it.
  [Tabs on a side](#tabs-on-a-side) are not limited: they are all as wide as the list.

The two widths work in every theme, because `DocumentPaneTabPanel` applies them. The close button
and the bold title are supported by the default theme and the VS2013 themes; other themes ignore
them. None of the settings is stored in the layout file.

#### Sorting and Grouping the List

A list of tabs on a side can be put in an order of its own, as Visual Studio's vertical tabs can:

```xml
<DockingManager
    DocumentTabsPlacement="Left"
    DocumentTabListSort="Alphabetical"
    GroupDocumentTabList="True" />
```

- `DocumentTabListSort="Alphabetical"` lists the tabs by title. The default, `None`, keeps the
  order of the pane.
- `GroupDocumentTabList` groups the tabs by `LayoutContent.TabGroup`, a name the host gives each
  content (its project, for example; bind `LayoutItem.TabGroup` in a `LayoutItemContainerStyle`).
  Each group has a header with its name; tabs without a group come first, without a header, and
  the groups follow by name.
- Pinned tabs stay in front, outside the groups, and the preview tab stays last.
- Only the list is ordered: the children of the pane keep their order, which the tabs above the
  documents and a layout file use. A selected tab that would not fit is therefore not moved to
  the front; the list starts further down instead.
- The headers are drawn by `DocumentPaneTabPanel`, so a theme needs no template for them; it can
  set the panel's `GroupHeaderForeground`. For screen readers each tab of a group has the name of
  the group as its `AutomationProperties.HelpText`, unless the tab already has a help text.

Both settings are ignored while the tabs are above the documents, and neither they nor `TabGroup`
are stored in the layout file.

### Preview Tab

The preview tab shows a document the user is only looking at, as in Visual Studio: opening the next
preview replaces it instead of adding another tab. Mark the content when you add it, or later:

```csharp
documentPane.Children.Add(new LayoutDocument { Title = "File.cs", Content = view, IsPreview = true });
```

- A layout has one preview at most. The content that becomes the preview, or is added as one
  (alone, or in a pane that joins the layout),
  takes the place of the current one, which is closed as the user would close it: with the
  `CloseCommand` of its layout item, so a command of your own runs. A preview that stays open
  (`CanClose` is off, or closing was cancelled) becomes an ordinary tab.
- The preview is the last tab of its `LayoutDocumentPane`. The tab panel shows it at the far end
  and never hides it when the tabs overflow.
- Clearing `IsPreview` keeps the tab open where it is; so does **Keep Tab Open**
  (`LayoutItem.KeepOpenCommand`) from the context menu. Pinning the tab keeps it open too: a
  content is never pinned and the preview at once.
- `IsPreview` is not stored in the layout file, so a restored layout has no preview.
- Every built-in theme shows a keep-open button and an italic title on the preview tab and offers
  the context menu entry.
- The VS2013 themes also paint the preview tab in the colors Visual Studio gives its provisional
  tab (purple in the light and the dark theme), taken from the `.vstheme` file of each theme. A custom VS2013 palette
  sets them through the `DocumentWellPreviewTab*` keys of `ResourceKeys`.

### Tab Color

A host can mark the tab of a document or an anchorable with a color, to tell tabs apart at a
glance: one color per project or per file type, as Visual Studio offers. Set `TabColor` on the content, or bind
`LayoutItem.TabColor` in the `LayoutItemContainerStyle`:

```csharp
document.TabColor = Brushes.SteelBlue;
```

```xml
<Style TargetType="{x:Type avalonDock:LayoutItem}">
    <Setter Property="TabColor" Value="{Binding Model.TabColor}" />
</Style>
```

- The default theme, the VS2013 themes and the Arc themes draw the color and tint a tab that is
  not selected. On a document tab the stripe runs along the top; on an anchorable tab, in a
  classic or a toggle docking pane, along the bottom. Other themes ignore it.
- An anchorable pane only shows its tabs while it holds more than one anchorable.
- AvalonDock only draws the color: which tab gets which color is up to the host. `null`, the
  default, leaves the tab as it is.
- `TabColor` is not stored in the layout file.
- With `AvalonDock.Mvvm`, set `TabColor` on the view model instead, as color text; see
  [MVVM Integration]({{ site.baseurl }}{% link guides/mvvm.md %}#tab-color).

### Events

| Event | Description |
|:------|:------------|
| `Closing` | Raised before the document closes. Can be cancelled. |
| `Closed` | Raised after the document is closed. |

---

## LayoutAnchorable

A `LayoutAnchorable` represents a supporting tool window — like Solution Explorer or the Properties panel. Anchorables:

- Live in a `LayoutAnchorablePane` or auto-hide in a `LayoutAnchorGroup`
- Are **not closable** by default (`CanClose = false`)
- Are **hideable** by default (`CanHide = true`)
- Can be **auto-hidden** to a side tab
- Can be docked to any side of the layout

```xml
<avalonDock:LayoutAnchorablePane>
    <avalonDock:LayoutAnchorable Title="Solution Explorer"
                                  ContentId="solutionExplorer"
                                  CanClose="False"
                                  CanHide="True"
                                  CanAutoHide="True">
        <TreeView>
            <!-- Explorer content -->
        </TreeView>
    </avalonDock:LayoutAnchorable>
</avalonDock:LayoutAnchorablePane>
```

### Key Properties

| Property | Type | Description |
|:---------|:-----|:------------|
| `Title` | `string` | Display title shown on the tab or header. |
| `ContentId` | `string` | Unique identifier for serialization and lookup. |
| `Content` | `object` | The UI content to display. |
| `CanClose` | `bool` | Whether the anchorable can be closed. Default: `false`. |
| `CanHide` | `bool` | Whether the anchorable can be hidden. Default: `true`. |
| `CanAutoHide` | `bool` | Whether auto-hide is available. Default: `true`. |
| `CanFloat` | `bool` | Whether the anchorable can be floated. Default: `true`. |
| `CanDockAsTabbedDocument` | `bool` | Whether it can be docked into the document area. |
| `AutoHideWidth` / `AutoHideHeight` | `double` | Size when in auto-hide mode. |
| `IsActive` | `bool` | Whether this anchorable is currently active. |
| `IsVisible` | `bool` | Whether the anchorable is currently visible (not hidden). |

### Events

| Event | Description |
|:------|:------------|
| `Closing` | Raised before the anchorable closes. Can be cancelled. |
| `Hiding` | Raised before the anchorable hides. Can be cancelled. |
| `IsVisibleChanged` | Raised when visibility changes. |

---

## Show Strategies

When making an anchorable visible programmatically, you can specify where it should appear using `AnchorableShowStrategy`:

```csharp
anchorable.Show();           // Show in its previous location
anchorable.Show(dockManager, AnchorableShowStrategy.Left);   // Dock to left
anchorable.Show(dockManager, AnchorableShowStrategy.Right);  // Dock to right
anchorable.Show(dockManager, AnchorableShowStrategy.Top);    // Dock to top
anchorable.Show(dockManager, AnchorableShowStrategy.Bottom); // Dock to bottom
```

---

## Auto-Hide

Anchorables can be auto-hidden to a side tab. When auto-hidden, they appear as a small tab on the edge of the docking area and expand when hovered or clicked.

```xml
<!-- Define auto-hidden anchorables on the bottom side -->
<avalonDock:LayoutRoot.BottomSide>
    <avalonDock:LayoutAnchorSide>
        <avalonDock:LayoutAnchorGroup>
            <avalonDock:LayoutAnchorable Title="Output"
                                          ContentId="output" />
            <avalonDock:LayoutAnchorable Title="Error List"
                                          ContentId="errorList" />
        </avalonDock:LayoutAnchorGroup>
    </avalonDock:LayoutAnchorSide>
</avalonDock:LayoutRoot.BottomSide>
```

Toggle auto-hide programmatically:

```csharp
anchorable.ToggleAutoHide();
```
