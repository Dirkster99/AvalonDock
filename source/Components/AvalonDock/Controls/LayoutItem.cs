using System;
using System.ComponentModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using AvalonDock.Commands;
using AvalonDock.Converters;
using AvalonDock.Layout;

namespace AvalonDock.Controls
{
	/// <summary>
	/// Represents the layout item.
	/// </summary>
	public abstract class LayoutItem : FrameworkElement
	{
		private ICommand _defaultCloseCommand;
		private ICommand _defaultFloatCommand;
		private ICommand _defaultDockAsDocumentCommand;
		private ICommand _defaultCloseAllButThisCommand;
		private ICommand _defaultCloseAllCommand;
		private ICommand _defaultTogglePinCommand;
		private ICommand _defaultCloseAllButPinnedCommand;
		private ICommand _defaultKeepOpenCommand;
		private ICommand _defaultActivateCommand;
		private ICommand _defaultNewVerticalTabGroupCommand;
		private ICommand _defaultNewHorizontalTabGroupCommand;
		private ICommand _defaultMoveToNextTabGroupCommand;
		private ICommand _defaultMoveToPreviousTabGroupCommand;
		private Binding _defaultTabColorBinding;
		private ContentPresenter _view = null;
		private readonly ReentrantFlag _isSelectedReentrantFlag = new ReentrantFlag();
		private readonly ReentrantFlag _isActiveReentrantFlag = new ReentrantFlag();

		static LayoutItem()
		{
			ToolTipProperty.OverrideMetadata(typeof(LayoutItem), new FrameworkPropertyMetadata(null, OnToolTipChanged));
			VisibilityProperty.OverrideMetadata(typeof(LayoutItem), new FrameworkPropertyMetadata(Visibility.Visible, OnVisibilityChanged));
		}

		/// <summary>
		/// Initializes a new instance of the <see cref="LayoutItem"/> class.
		/// </summary>
		internal LayoutItem()
		{
		}

		/// <summary>
		/// Gets the layout element.
		/// </summary>
		public LayoutContent LayoutElement { get; private set; }

		/// <summary>
		/// Gets the model.
		/// </summary>
		public object Model { get; private set; }

		/// <summary>
		/// Gets the view.
		/// </summary>
		public ContentPresenter View
		{
			get
			{
				if (_view != null) return _view;
				_view = new ContentPresenter();
				_view.SetBinding(ContentPresenter.ContentProperty, new Binding(nameof(ContentPresenter.Content)) { Source = LayoutElement });
				if (LayoutElement?.Root == null) return _view;
				_view.SetBinding(ContentPresenter.ContentTemplateProperty, new Binding(nameof(DockingManager.LayoutItemTemplate)) { Source = LayoutElement.Root.Manager });
				_view.SetBinding(ContentPresenter.ContentTemplateSelectorProperty, new Binding(nameof(DockingManager.LayoutItemTemplateSelector)) { Source = LayoutElement.Root.Manager });
				LayoutElement.Root.Manager?.InternalAddLogicalChild(_view);
				return _view;
			}
		}

		/// <summary>
		/// <see cref="Title"/> dependency property.
		/// </summary>
		public static readonly DependencyProperty TitleProperty = DependencyProperty.Register(nameof(Title), typeof(string), typeof(LayoutItem),
				new FrameworkPropertyMetadata(null, OnTitleChanged));

		/// <summary>
		/// Gets or sets the title.
		/// </summary>
		[Bindable(true)]
		[Description("Gets/sets the the title of the element.")]
		[Category("Other")]
		public string Title
		{
			get => (string)GetValue(TitleProperty);
			set => SetValue(TitleProperty, value);
		}

		/// <summary>Handles changes to the <see cref="Title"/> property.</summary>
		private static void OnTitleChanged(DependencyObject d, DependencyPropertyChangedEventArgs e) => ((LayoutItem)d).OnTitleChanged(e);

		/// <summary>
		/// Raises the title changed event.
		/// </summary>
		/// <param name="e">The event arguments.</param>
		protected virtual void OnTitleChanged(DependencyPropertyChangedEventArgs e)
		{
			if (LayoutElement != null) LayoutElement.Title = (string)e.NewValue;
		}

		/// <summary>
		/// <see cref="IconSource"/> dependency property.
		/// </summary>
		public static readonly DependencyProperty IconSourceProperty = DependencyProperty.Register(nameof(IconSource), typeof(ImageSource), typeof(LayoutItem),
				new FrameworkPropertyMetadata(null, OnIconSourceChanged));

		/// <summary>
		/// Gets or sets the icon source.
		/// </summary>
		[Bindable(true)]
		[Description("Gets/sets the icon associated with the item.")]
		[Category("Other")]
		public ImageSource IconSource
		{
			get => (ImageSource)GetValue(IconSourceProperty);
			set => SetValue(IconSourceProperty, value);
		}

		/// <summary>Handles changes to the <see cref="IconSource"/> property.</summary>
		private static void OnIconSourceChanged(DependencyObject d, DependencyPropertyChangedEventArgs e) => ((LayoutItem)d).OnIconSourceChanged(e);

		/// <summary>
		/// Raises the icon source changed event.
		/// </summary>
		/// <param name="e">The event arguments.</param>
		protected virtual void OnIconSourceChanged(DependencyPropertyChangedEventArgs e)
		{
			if (LayoutElement != null) LayoutElement.IconSource = IconSource;
		}

		/// <summary>
		/// <see cref="ContentId"/> dependency property.
		/// </summary>
		public static readonly DependencyProperty ContentIdProperty = DependencyProperty.Register(nameof(ContentId), typeof(string), typeof(LayoutItem),
				new FrameworkPropertyMetadata(null, OnContentIdChanged));

		/// <summary>
		/// Gets or sets the content id.
		/// </summary>
		[Bindable(true)]
		[Description("Gets/sets the content id used to retrieve content when deserializing layouts.")]
		[Category("Other")]
		public string ContentId
		{
			get => (string)GetValue(ContentIdProperty);
			set => SetValue(ContentIdProperty, value);
		}

		/// <summary>Handles changes to the <see cref="ContentId"/> property.</summary>
		private static void OnContentIdChanged(DependencyObject d, DependencyPropertyChangedEventArgs e) => ((LayoutItem)d).OnContentIdChanged(e);

		/// <summary>
		/// Raises the content id changed event.
		/// </summary>
		/// <param name="e">The event arguments.</param>
		protected virtual void OnContentIdChanged(DependencyPropertyChangedEventArgs e)
		{
			if (LayoutElement != null) LayoutElement.ContentId = (string)e.NewValue;
		}

		/// <summary>
		/// <see cref="IsSelected"/> dependency property.
		/// </summary>
		public static readonly DependencyProperty IsSelectedProperty = DependencyProperty.Register(nameof(IsSelected), typeof(bool), typeof(LayoutItem),
				new FrameworkPropertyMetadata(false, OnIsSelectedChanged));

		/// <summary>
		/// Gets or sets a value indicating whether this instance is selected.
		/// </summary>
		[Bindable(true)]
		[Description("Gets/sets wether the item is selected inside its container or not.")]
		[Category("Other")]
		public bool IsSelected
		{
			get => (bool)GetValue(IsSelectedProperty);
			set => SetValue(IsSelectedProperty, value);
		}

		/// <summary>Handles changes to the <see cref="IsSelected"/> property.</summary>
		private static void OnIsSelectedChanged(DependencyObject d, DependencyPropertyChangedEventArgs e) => ((LayoutItem)d).OnIsSelectedChanged(e);

		/// <summary>
		/// Raises the is selected changed event.
		/// </summary>
		/// <param name="e">The event arguments.</param>
		protected virtual void OnIsSelectedChanged(DependencyPropertyChangedEventArgs e)
		{
			if (!_isSelectedReentrantFlag.CanEnter) return;
			using (_isSelectedReentrantFlag.Enter())
			{
				if (LayoutElement != null) LayoutElement.IsSelected = (bool)e.NewValue;
			}
		}

		/// <summary>
		/// <see cref="IsActive"/> dependency property.
		/// </summary>
		public static readonly DependencyProperty IsActiveProperty = DependencyProperty.Register(nameof(IsActive), typeof(bool), typeof(LayoutItem),
				new FrameworkPropertyMetadata(false, OnIsActiveChanged));

		/// <summary>
		/// Gets or sets a value indicating whether this instance is active.
		/// </summary>
		[Bindable(true)]
		[Description("Gets/sets wether the item is active in the UI or not.")]
		[Category("Other")]
		public bool IsActive
		{
			get => (bool)GetValue(IsActiveProperty);
			set => SetValue(IsActiveProperty, value);
		}

		/// <summary>Handles changes to the <see cref="IsActive"/> property.</summary>
		private static void OnIsActiveChanged(DependencyObject d, DependencyPropertyChangedEventArgs e) => ((LayoutItem)d).OnIsActiveChanged(e);

		/// <summary>
		/// Raises the is active changed event.
		/// </summary>
		/// <param name="e">The event arguments.</param>
		protected virtual void OnIsActiveChanged(DependencyPropertyChangedEventArgs e)
		{
			if (!_isActiveReentrantFlag.CanEnter) return;
			using (_isActiveReentrantFlag.Enter())
			{
				if (LayoutElement != null) LayoutElement.IsActive = (bool)e.NewValue;
			}
		}

		/// <summary>
		/// <see cref="CanClose"/> dependency property.
		/// </summary>
		public static readonly DependencyProperty CanCloseProperty = DependencyProperty.Register(nameof(CanClose), typeof(bool), typeof(LayoutItem),
				new FrameworkPropertyMetadata(true, OnCanCloseChanged));

		/// <summary>
		/// Gets or sets a value indicating whether this instance can close.
		/// </summary>
		[Bindable(true)]
		[Description("Gets/sets wetherthe item can be closed or not.")]
		[Category("Other")]
		public bool CanClose
		{
			get => (bool)GetValue(CanCloseProperty);
			set => SetValue(CanCloseProperty, value);
		}

		/// <summary>Handles changes to the <see cref="CanClose"/> property.</summary>
		private static void OnCanCloseChanged(DependencyObject d, DependencyPropertyChangedEventArgs e) => ((LayoutItem)d).OnCanCloseChanged(e);

		/// <summary>
		/// Raises the can close changed event.
		/// </summary>
		/// <param name="e">The event arguments.</param>
		protected virtual void OnCanCloseChanged(DependencyPropertyChangedEventArgs e)
		{
			if (LayoutElement != null) LayoutElement.CanClose = (bool)e.NewValue;
		}

		/// <summary>
		/// <see cref="CanFloat"/> dependency property.
		/// </summary>
		public static readonly DependencyProperty CanFloatProperty = DependencyProperty.Register(nameof(CanFloat), typeof(bool), typeof(LayoutItem),
				new FrameworkPropertyMetadata(true, OnCanFloatChanged));

		/// <summary>
		/// Gets or sets a value indicating whether this instance can float.
		/// </summary>
		[Bindable(true)]
		[Description("Gets/sets wether the user can move the layout element dragging it to another position.")]
		[Category("Other")]
		public bool CanFloat
		{
			get => (bool)GetValue(CanFloatProperty);
			set => SetValue(CanFloatProperty, value);
		}

		/// <summary>Handles changes to the <see cref="CanFloat"/> property.</summary>
		private static void OnCanFloatChanged(DependencyObject d, DependencyPropertyChangedEventArgs e) => ((LayoutItem)d).OnCanFloatChanged(e);

		/// <summary>
		/// Raises the can float changed event.
		/// </summary>
		/// <param name="e">The event arguments.</param>
		protected virtual void OnCanFloatChanged(DependencyPropertyChangedEventArgs e)
		{
			if (LayoutElement != null) LayoutElement.CanFloat = (bool)e.NewValue;
		}

		/// <summary>
		/// <see cref="CloseCommand"/> dependency property.
		/// </summary>
		public static readonly DependencyProperty CloseCommandProperty = DependencyProperty.Register(nameof(CloseCommand), typeof(ICommand), typeof(LayoutItem),
				new FrameworkPropertyMetadata(null, OnCloseCommandChanged, CoerceCloseCommandValue));

		/// <summary>
		/// Gets or sets the close command.
		/// </summary>
		[Bindable(true)]
		[Description("Gets/sets the command to execute when user click the document close button.")]
		[Category("Other")]
		public ICommand CloseCommand
		{
			get => (ICommand)GetValue(CloseCommandProperty);
			set => SetValue(CloseCommandProperty, value);
		}

		/// <summary>Handles changes to the <see cref="CloseCommand"/> property.</summary>
		private static void OnCloseCommandChanged(DependencyObject d, DependencyPropertyChangedEventArgs e) => ((LayoutItem)d).OnCloseCommandChanged(e);

		/// <summary>
		/// Raises the close command changed event.
		/// </summary>
		/// <param name="e">The event arguments.</param>
		protected virtual void OnCloseCommandChanged(DependencyPropertyChangedEventArgs e)
		{
		}

		/// <summary>Coerces the <see cref="CloseCommand"/>  value.</summary>
		private static object CoerceCloseCommandValue(DependencyObject d, object value) => value;

		private bool CanExecuteCloseCommand(object parameter) => LayoutElement != null && LayoutElement.CanClose;

		private void ExecuteCloseCommand(object parameter) => Close();

		/// <summary>
		/// Close.
		/// </summary>
		protected abstract void Close();

		/// <summary>
		/// <see cref="FloatCommand"/> dependency property.
		/// </summary>
		public static readonly DependencyProperty FloatCommandProperty = DependencyProperty.Register(nameof(FloatCommand), typeof(ICommand), typeof(LayoutItem),
				new FrameworkPropertyMetadata(null, OnFloatCommandChanged, CoerceFloatCommandValue));

		/// <summary>
		/// Gets or sets the float command.
		/// </summary>
		[Bindable(true)]
		[Description("Gets/sets the command to execute when the user clicks the float button.")]
		[Category("Other")]
		public ICommand FloatCommand
		{
			get => (ICommand)GetValue(FloatCommandProperty);
			set => SetValue(FloatCommandProperty, value);
		}

		/// <summary>Handles changes to the <see cref="FloatCommand"/> property.</summary>
		private static void OnFloatCommandChanged(DependencyObject d, DependencyPropertyChangedEventArgs e) => ((LayoutItem)d).OnFloatCommandChanged(e);

		/// <summary>
		/// Raises the float command changed event.
		/// </summary>
		/// <param name="e">The event arguments.</param>
		protected virtual void OnFloatCommandChanged(DependencyPropertyChangedEventArgs e)
		{
		}

		/// <summary>Coerces the <see cref="FloatCommand"/> value.</summary>
		private static object CoerceFloatCommandValue(DependencyObject d, object value) => value;

		private bool CanExecuteFloatCommand(object anchorable) =>
			LayoutElement != null
			&& LayoutElement.CanFloat
			&& LayoutElement.Root?.Manager?.AllowFloatingWindows != false
			&& LayoutElement.FindParent<LayoutFloatingWindow>() == null;

		/// <summary>Executes to float the content of this LayoutItem in a separate <see cref="LayoutFloatingWindowControl"/>.</summary>
		/// <param name="parameter">The command parameter.</param>
		private void ExecuteFloatCommand(object parameter) => LayoutElement.Root.Manager.ExecuteFloatCommand(LayoutElement);

		/// <summary>
		/// <see cref="DockAsDocumentCommand"/> dependency property.
		/// </summary>
		public static readonly DependencyProperty DockAsDocumentCommandProperty = DependencyProperty.Register(nameof(DockAsDocumentCommand), typeof(ICommand), typeof(LayoutItem),
				new FrameworkPropertyMetadata(null, OnDockAsDocumentCommandChanged, CoerceDockAsDocumentCommandValue));

		/// <summary>
		/// Gets or sets the dock as document command.
		/// </summary>
		[Bindable(true)]
		[Description("Gets/sets the command to execute when user click the DockAsDocument button.")]
		[Category("Other")]
		public ICommand DockAsDocumentCommand
		{
			get => (ICommand)GetValue(DockAsDocumentCommandProperty);
			set => SetValue(DockAsDocumentCommandProperty, value);
		}

		/// <summary>Handles changes to the <see cref="DockAsDocumentCommand"/> property.</summary>
		private static void OnDockAsDocumentCommandChanged(DependencyObject d, DependencyPropertyChangedEventArgs e) => ((LayoutItem)d).OnDockAsDocumentCommandChanged(e);

		/// <summary>
		/// Raises the dock as document command changed event.
		/// </summary>
		/// <param name="e">The event arguments.</param>
		protected virtual void OnDockAsDocumentCommandChanged(DependencyPropertyChangedEventArgs e)
		{
		}

		/// <summary>Coerces the <see cref="DockAsDocumentCommand"/> value.</summary>
		private static object CoerceDockAsDocumentCommandValue(DependencyObject d, object value) => value;

		/// <summary>
		/// Determines whether the dock as document command can execute.
		/// </summary>
		/// <returns>true if the instance can execute dock as document command; otherwise, false.</returns>
		protected virtual bool CanExecuteDockAsDocumentCommand() => LayoutElement != null && LayoutElement.FindParent<LayoutDocumentPane>() == null;

		private bool CanExecuteDockAsDocumentCommand(object parameter) => CanExecuteDockAsDocumentCommand();

		private void ExecuteDockAsDocumentCommand(object parameter) => LayoutElement.Root.Manager.ExecuteDockAsDocumentCommand(LayoutElement);

		/// <summary>
		/// <see cref="CloseAllButThisCommand"/> dependency property.
		/// </summary>
		public static readonly DependencyProperty CloseAllButThisCommandProperty = DependencyProperty.Register(nameof(CloseAllButThisCommand), typeof(ICommand), typeof(LayoutItem),
				new FrameworkPropertyMetadata(null, OnCloseAllButThisCommandChanged, CoerceCloseAllButThisCommandValue));

		/// <summary>
		/// Gets or sets the close all but this command.
		/// </summary>
		[Bindable(true)]
		[Description("Gets/sets the the 'Close All But This' command.")]
		[Category("Other")]
		public ICommand CloseAllButThisCommand
		{
			get => (ICommand)GetValue(CloseAllButThisCommandProperty);
			set => SetValue(CloseAllButThisCommandProperty, value);
		}

		/// <summary>Handles changes to the <see cref="CloseAllButThisCommand"/> property.</summary>
		private static void OnCloseAllButThisCommandChanged(DependencyObject d, DependencyPropertyChangedEventArgs e) => ((LayoutItem)d).OnCloseAllButThisCommandChanged(e);

		/// <summary>
		/// Raises the close all but this command changed event.
		/// </summary>
		/// <param name="e">The event arguments.</param>
		protected virtual void OnCloseAllButThisCommandChanged(DependencyPropertyChangedEventArgs e)
		{
		}

		/// <summary>Coerces the <see cref="CloseAllButThisCommand"/> value.</summary>
		private static object CoerceCloseAllButThisCommandValue(DependencyObject d, object value) => value;

		private bool CanExecuteCloseAllButThisCommand(object parameter)
		{
			var root = LayoutElement?.Root;
			if (root == null) return false;
			return LayoutElement.Root.Manager.Layout.Descendents().OfType<LayoutContent>().Any(d => d != LayoutElement && (d.Parent is LayoutDocumentPane || d.Parent is LayoutDocumentFloatingWindow));
		}

		private void ExecuteCloseAllButThisCommand(object parameter) => LayoutElement.Root.Manager.ExecuteCloseAllButThisCommand(LayoutElement);

		/// <summary>
		/// <see cref="CloseAllCommand"/> dependency property.
		/// </summary>
		public static readonly DependencyProperty CloseAllCommandProperty = DependencyProperty.Register(nameof(CloseAllCommand), typeof(ICommand), typeof(LayoutItem),
				new FrameworkPropertyMetadata(null, OnCloseAllCommandChanged, CoerceCloseAllCommandValue));

		/// <summary>
		/// Gets or sets the close all command.
		/// </summary>
		[Bindable(true)]
		[Description("Gets/sets the 'Close All' command.")]
		[Category("Other")]
		public ICommand CloseAllCommand
		{
			get => (ICommand)GetValue(CloseAllCommandProperty);
			set => SetValue(CloseAllCommandProperty, value);
		}

		/// <summary>Handles changes to the <see cref="CloseAllCommand"/> property.</summary>
		private static void OnCloseAllCommandChanged(DependencyObject d, DependencyPropertyChangedEventArgs e) => ((LayoutItem)d).OnCloseAllCommandChanged(e);

		/// <summary>
		/// Raises the close all command changed event.
		/// </summary>
		/// <param name="e">The event arguments.</param>
		protected virtual void OnCloseAllCommandChanged(DependencyPropertyChangedEventArgs e)
		{
		}

		/// <summary>Coerces the <see cref="CloseAllCommand"/> value.</summary>
		private static object CoerceCloseAllCommandValue(DependencyObject d, object value) => value;

		private bool CanExecuteCloseAllCommand(object parameter)
		{
			var root = LayoutElement?.Root;
			if (root == null) return false;
			return LayoutElement.Root.Manager.Layout.Descendents().OfType<LayoutContent>().Any(d => d.Parent is LayoutDocumentPane || d.Parent is LayoutDocumentFloatingWindow);
		}

		private void ExecuteCloseAllCommand(object parameter) => LayoutElement.Root.Manager.ExecuteCloseAllCommand(LayoutElement);

		/// <summary>
		/// <see cref="IsPinned"/> dependency property.
		/// </summary>
		public static readonly DependencyProperty IsPinnedProperty = DependencyProperty.Register(nameof(IsPinned), typeof(bool), typeof(LayoutItem),
				new FrameworkPropertyMetadata(false, OnIsPinnedChanged));

		/// <summary>
		/// Gets or sets a value indicating whether the content's tab is pinned in its document pane.
		/// </summary>
		[Bindable(true)]
		[Description("Gets/sets whether the tab is pinned, which keeps it in front of the other tabs of its document pane.")]
		[Category("Other")]
		public bool IsPinned
		{
			get => (bool)GetValue(IsPinnedProperty);
			set => SetValue(IsPinnedProperty, value);
		}

		/// <summary>Handles changes to the <see cref="IsPinned"/> property.</summary>
		private static void OnIsPinnedChanged(DependencyObject d, DependencyPropertyChangedEventArgs e) => ((LayoutItem)d).OnIsPinnedChanged(e);

		/// <summary>
		/// Carries a changed <see cref="IsPinned"/> value over to the layout model.
		/// </summary>
		/// <param name="e">The event arguments.</param>
		protected virtual void OnIsPinnedChanged(DependencyPropertyChangedEventArgs e)
		{
			if (LayoutElement != null) LayoutElement.IsPinned = (bool)e.NewValue;
		}

		/// <summary>
		/// <see cref="TogglePinCommand"/> dependency property.
		/// </summary>
		public static readonly DependencyProperty TogglePinCommandProperty = DependencyProperty.Register(nameof(TogglePinCommand), typeof(ICommand), typeof(LayoutItem),
				new FrameworkPropertyMetadata(null));

		/// <summary>
		/// Gets or sets the command that pins the tab, or unpins a pinned one.
		/// </summary>
		[Bindable(true)]
		[Description("Gets/sets the command that pins or unpins the tab.")]
		[Category("Other")]
		public ICommand TogglePinCommand
		{
			get => (ICommand)GetValue(TogglePinCommandProperty);
			set => SetValue(TogglePinCommandProperty, value);
		}

		private bool CanExecuteTogglePinCommand(object parameter) => LayoutElement?.Parent is LayoutDocumentPane;

		private void ExecuteTogglePinCommand(object parameter) => LayoutElement.IsPinned = !LayoutElement.IsPinned;

		/// <summary>
		/// <see cref="CloseAllButPinnedCommand"/> dependency property.
		/// </summary>
		public static readonly DependencyProperty CloseAllButPinnedCommandProperty = DependencyProperty.Register(nameof(CloseAllButPinnedCommand), typeof(ICommand), typeof(LayoutItem),
				new FrameworkPropertyMetadata(null));

		/// <summary>
		/// Gets or sets the command that closes every document except the pinned ones.
		/// </summary>
		[Bindable(true)]
		[Description("Gets/sets the 'Close All But Pinned' command.")]
		[Category("Other")]
		public ICommand CloseAllButPinnedCommand
		{
			get => (ICommand)GetValue(CloseAllButPinnedCommandProperty);
			set => SetValue(CloseAllButPinnedCommandProperty, value);
		}

		private bool CanExecuteCloseAllButPinnedCommand(object parameter) => LayoutElement?.Root?.Manager.UnpinnedDocuments().Any() == true;

		private void ExecuteCloseAllButPinnedCommand(object parameter) => LayoutElement.Root.Manager.ExecuteCloseAllButPinnedCommand();

		/// <summary>
		/// <see cref="IsPreview"/> dependency property.
		/// </summary>
		public static readonly DependencyProperty IsPreviewProperty = DependencyProperty.Register(nameof(IsPreview), typeof(bool), typeof(LayoutItem),
				new FrameworkPropertyMetadata(false, OnIsPreviewChanged));

		/// <summary>
		/// Gets or sets a value indicating whether the content's tab is the preview tab of the layout.
		/// </summary>
		[Bindable(true)]
		[Description("Gets/sets whether the tab is the preview tab, which the next preview replaces.")]
		[Category("Other")]
		public bool IsPreview
		{
			get => (bool)GetValue(IsPreviewProperty);
			set => SetValue(IsPreviewProperty, value);
		}

		/// <summary>Handles changes to the <see cref="IsPreview"/> property.</summary>
		private static void OnIsPreviewChanged(DependencyObject d, DependencyPropertyChangedEventArgs e) => ((LayoutItem)d).OnIsPreviewChanged(e);

		/// <summary>
		/// Carries a changed <see cref="IsPreview"/> value over to the layout model.
		/// </summary>
		/// <param name="e">The event arguments.</param>
		protected virtual void OnIsPreviewChanged(DependencyPropertyChangedEventArgs e)
		{
			if (LayoutElement != null) LayoutElement.IsPreview = (bool)e.NewValue;
		}

		/// <summary>
		/// <see cref="TabColor"/> dependency property.
		/// </summary>
		public static readonly DependencyProperty TabColorProperty = DependencyProperty.Register(nameof(TabColor), typeof(Brush), typeof(LayoutItem),
				new FrameworkPropertyMetadata(null, OnTabColorChanged));

		/// <summary>
		/// Gets or sets the color that marks the content's document tab, see <see cref="LayoutContent.TabColor"/>.
		/// </summary>
		[Bindable(true)]
		[Description("Gets/sets the color that marks the content's document tab.")]
		[Category("Other")]
		public Brush TabColor
		{
			get => (Brush)GetValue(TabColorProperty);
			set => SetValue(TabColorProperty, value);
		}

		private static void OnTabColorChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
		{
			var item = (LayoutItem)d;
			if (item.LayoutElement != null) item.LayoutElement.TabColor = (Brush)e.NewValue;
		}

		/// <summary>
		/// <see cref="TabGroup"/> dependency property.
		/// </summary>
		public static readonly DependencyProperty TabGroupProperty = DependencyProperty.Register(nameof(TabGroup), typeof(string), typeof(LayoutItem),
				new FrameworkPropertyMetadata(null, OnTabGroupChanged));

		/// <summary>
		/// Gets or sets the name of the group the content's document tab belongs to, see <see cref="LayoutContent.TabGroup"/>.
		/// </summary>
		[Bindable(true)]
		[Description("Gets/sets the name of the group the content's document tab belongs to.")]
		[Category("Other")]
		public string TabGroup
		{
			get => (string)GetValue(TabGroupProperty);
			set => SetValue(TabGroupProperty, value);
		}

		private static void OnTabGroupChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
		{
			var item = (LayoutItem)d;
			if (item.LayoutElement != null) item.LayoutElement.TabGroup = (string)e.NewValue;
		}

		/// <summary>
		/// <see cref="KeepOpenCommand"/> dependency property.
		/// </summary>
		public static readonly DependencyProperty KeepOpenCommandProperty = DependencyProperty.Register(nameof(KeepOpenCommand), typeof(ICommand), typeof(LayoutItem),
				new FrameworkPropertyMetadata(null));

		/// <summary>
		/// Gets or sets the command that keeps the preview tab open as an ordinary tab.
		/// </summary>
		[Bindable(true)]
		[Description("Gets/sets the command that keeps the preview tab open.")]
		[Category("Other")]
		public ICommand KeepOpenCommand
		{
			get => (ICommand)GetValue(KeepOpenCommandProperty);
			set => SetValue(KeepOpenCommandProperty, value);
		}

		private bool CanExecuteKeepOpenCommand(object parameter) => LayoutElement != null && LayoutElement.IsPreview;

		private void ExecuteKeepOpenCommand(object parameter) => LayoutElement.IsPreview = false;

		/// <summary>
		/// <see cref="ActivateCommand"/> dependency property.
		/// </summary>
		public static readonly DependencyProperty ActivateCommandProperty = DependencyProperty.Register(nameof(ActivateCommand), typeof(ICommand), typeof(LayoutItem),
				new FrameworkPropertyMetadata(null, OnActivateCommandChanged, CoerceActivateCommandValue));

		/// <summary>
		/// Gets or sets the activate command.
		/// </summary>
		[Bindable(true)]
		[Description("Gets/sets the command to execute when user wants to activate a content (either a Document or an Anchorable).")]
		[Category("Other")]
		public ICommand ActivateCommand
		{
			get => (ICommand)GetValue(ActivateCommandProperty);
			set => SetValue(ActivateCommandProperty, value);
		}

		/// <summary>Handles changes to the <see cref="ActivateCommand"/> property.</summary>
		private static void OnActivateCommandChanged(DependencyObject d, DependencyPropertyChangedEventArgs e) => ((LayoutItem)d).OnActivateCommandChanged(e);

		/// <summary>
		/// Raises the activate command changed event.
		/// </summary>
		/// <param name="e">The event arguments.</param>
		protected virtual void OnActivateCommandChanged(DependencyPropertyChangedEventArgs e)
		{
		}

		/// <summary>Coerces the <see cref="ActivateCommand"/> value.</summary>
		private static object CoerceActivateCommandValue(DependencyObject d, object value) => value;

		private bool CanExecuteActivateCommand(object parameter) => LayoutElement != null;

		private void ExecuteActivateCommand(object parameter) => LayoutElement.Root.Manager.ExecuteContentActivateCommand(LayoutElement);

		/// <summary>
		/// <see cref="NewVerticalTabGroupCommand"/> dependency property.
		/// </summary>
		public static readonly DependencyProperty NewVerticalTabGroupCommandProperty = DependencyProperty.Register(nameof(NewVerticalTabGroupCommand), typeof(ICommand), typeof(LayoutItem),
				new FrameworkPropertyMetadata(null, OnNewVerticalTabGroupCommandChanged));

		/// <summary>
		/// Gets or sets the new vertical tab group command.
		/// </summary>
		[Bindable(true)]
		[Description("Gets/sets the new vertical tab group command.")]
		[Category("Other")]
		public ICommand NewVerticalTabGroupCommand
		{
			get => (ICommand)GetValue(NewVerticalTabGroupCommandProperty);
			set => SetValue(NewVerticalTabGroupCommandProperty, value);
		}

		/// <summary>Handles changes to the <see cref="NewVerticalTabGroupCommand"/> property.</summary>
		private static void OnNewVerticalTabGroupCommandChanged(DependencyObject d, DependencyPropertyChangedEventArgs e) => ((LayoutItem)d).OnNewVerticalTabGroupCommandChanged(e);

		/// <summary>
		/// Raises the new vertical tab group command changed event.
		/// </summary>
		/// <param name="e">The event arguments.</param>
		protected virtual void OnNewVerticalTabGroupCommandChanged(DependencyPropertyChangedEventArgs e)
		{
		}

		private bool CanExecuteNewVerticalTabGroupCommand(object parameter)
		{
			if (LayoutElement == null) return false;
			if (LayoutElement is LayoutDocument layoutDocument && !layoutDocument.CanMove) return false;
			var parentDocumentGroup = LayoutElement.FindParent<LayoutDocumentPaneGroup>();
			return (parentDocumentGroup == null ||
					  parentDocumentGroup.ChildrenCount == 1 ||
					  parentDocumentGroup.Root.Manager.AllowMixedOrientation ||
					  parentDocumentGroup.Orientation == Orientation.Horizontal) &&
					 LayoutElement.Parent is LayoutDocumentPane parentDocumentPane &&
					 parentDocumentPane.ChildrenCount > 1;
		}

		private void ExecuteNewVerticalTabGroupCommand(object parameter)
		{
			var layoutElement = LayoutElement;
			var parentDocumentGroup = layoutElement.FindParent<LayoutDocumentPaneGroup>();
			var parentDocumentPane = layoutElement.Parent as LayoutDocumentPane;

			if (parentDocumentGroup == null)
			{
				var grandParent = parentDocumentPane.Parent;
				parentDocumentGroup = new LayoutDocumentPaneGroup { Orientation = Orientation.Horizontal };
				grandParent.ReplaceChild(parentDocumentPane, parentDocumentGroup);
				parentDocumentGroup.Children.Add(parentDocumentPane);
			}

			parentDocumentGroup.Orientation = Orientation.Horizontal;
			var indexOfParentPane = parentDocumentGroup.IndexOfChild(parentDocumentPane);
			parentDocumentGroup.InsertChildAt(indexOfParentPane + 1, new LayoutDocumentPane(layoutElement));
			layoutElement.IsActive = true;
			layoutElement.Root.CollectGarbage();
		}

		/// <summary>
		/// <see cref="NewHorizontalTabGroupCommand"/> dependency property.
		/// </summary>
		public static readonly DependencyProperty NewHorizontalTabGroupCommandProperty = DependencyProperty.Register(nameof(NewHorizontalTabGroupCommand), typeof(ICommand), typeof(LayoutItem),
				new FrameworkPropertyMetadata(null, OnNewHorizontalTabGroupCommandChanged));

		/// <summary>
		/// Gets or sets the new horizontal tab group command.
		/// </summary>
		[Bindable(true)]
		[Description("Gets/sets the new horizontal tab group command.")]
		[Category("Other")]
		public ICommand NewHorizontalTabGroupCommand
		{
			get => (ICommand)GetValue(NewHorizontalTabGroupCommandProperty);
			set => SetValue(NewHorizontalTabGroupCommandProperty, value);
		}

		/// <summary>Handles changes to the <see cref="NewHorizontalTabGroupCommand"/> property.</summary>
		private static void OnNewHorizontalTabGroupCommandChanged(DependencyObject d, DependencyPropertyChangedEventArgs e) => ((LayoutItem)d).OnNewHorizontalTabGroupCommandChanged(e);

		/// <summary>
		/// Raises the new horizontal tab group command changed event.
		/// </summary>
		/// <param name="e">The event arguments.</param>
		protected virtual void OnNewHorizontalTabGroupCommandChanged(DependencyPropertyChangedEventArgs e)
		{
		}

		private bool CanExecuteNewHorizontalTabGroupCommand(object parameter)
		{
			if (LayoutElement == null) return false;
			if (LayoutElement is LayoutDocument layoutDocument && !layoutDocument.CanMove) return false;
			var parentDocumentGroup = LayoutElement.FindParent<LayoutDocumentPaneGroup>();
			return (parentDocumentGroup == null ||
					  parentDocumentGroup.ChildrenCount == 1 ||
					  parentDocumentGroup.Root.Manager.AllowMixedOrientation ||
					  parentDocumentGroup.Orientation == Orientation.Vertical) &&
					 LayoutElement.Parent is LayoutDocumentPane parentDocumentPane &&
					 parentDocumentPane.ChildrenCount > 1;
		}

		private void ExecuteNewHorizontalTabGroupCommand(object parameter)
		{
			var layoutElement = LayoutElement;
			var parentDocumentGroup = layoutElement.FindParent<LayoutDocumentPaneGroup>();
			var parentDocumentPane = layoutElement.Parent as LayoutDocumentPane;

			if (parentDocumentGroup == null)
			{
				var grandParent = parentDocumentPane.Parent;
				parentDocumentGroup = new LayoutDocumentPaneGroup { Orientation = Orientation.Vertical };
				grandParent.ReplaceChild(parentDocumentPane, parentDocumentGroup);
				parentDocumentGroup.Children.Add(parentDocumentPane);
			}

			parentDocumentGroup.Orientation = Orientation.Vertical;
			var indexOfParentPane = parentDocumentGroup.IndexOfChild(parentDocumentPane);
			parentDocumentGroup.InsertChildAt(indexOfParentPane + 1, new LayoutDocumentPane(layoutElement));
			layoutElement.IsActive = true;
			layoutElement.Root.CollectGarbage();
		}

		/// <summary>
		/// <see cref="MoveToNextTabGroupCommand"/> dependency property.
		/// </summary>
		public static readonly DependencyProperty MoveToNextTabGroupCommandProperty = DependencyProperty.Register(nameof(MoveToNextTabGroupCommand), typeof(ICommand), typeof(LayoutItem),
				new FrameworkPropertyMetadata(null, OnMoveToNextTabGroupCommandChanged));

		/// <summary>
		/// Gets or sets the move to next tab group command.
		/// </summary>
		[Bindable(true)]
		[Description("Gets/sets the move to next tab group command.")]
		[Category("Other")]
		public ICommand MoveToNextTabGroupCommand
		{
			get => (ICommand)GetValue(MoveToNextTabGroupCommandProperty);
			set => SetValue(MoveToNextTabGroupCommandProperty, value);
		}

		/// <summary>Handles changes to the <see cref="MoveToNextTabGroupCommand"/> property.</summary>
		private static void OnMoveToNextTabGroupCommandChanged(DependencyObject d, DependencyPropertyChangedEventArgs e) => ((LayoutItem)d).OnMoveToNextTabGroupCommandChanged(e);

		/// <summary>
		/// Raises the move to next tab group command changed event.
		/// </summary>
		/// <param name="e">The event arguments.</param>
		protected virtual void OnMoveToNextTabGroupCommandChanged(DependencyPropertyChangedEventArgs e)
		{
		}

		private bool CanExecuteMoveToNextTabGroupCommand(object parameter)
		{
			if (LayoutElement == null) return false;
			var parentDocumentGroup = LayoutElement.FindParent<LayoutDocumentPaneGroup>();
			return parentDocumentGroup != null &&
					 LayoutElement.Parent is LayoutDocumentPane parentDocumentPane &&
					 parentDocumentGroup.ChildrenCount > 1 &&
					 parentDocumentGroup.IndexOfChild(parentDocumentPane) < parentDocumentGroup.ChildrenCount - 1 &&
					 parentDocumentGroup.Children[parentDocumentGroup.IndexOfChild(parentDocumentPane) + 1] is LayoutDocumentPane;
		}

		private void ExecuteMoveToNextTabGroupCommand(object parameter)
		{
			var layoutElement = LayoutElement;
			var parentDocumentGroup = layoutElement.FindParent<LayoutDocumentPaneGroup>();
			var parentDocumentPane = layoutElement.Parent as LayoutDocumentPane;
			var indexOfParentPane = parentDocumentGroup.IndexOfChild(parentDocumentPane);
			var nextDocumentPane = parentDocumentGroup.Children[indexOfParentPane + 1] as LayoutDocumentPane;
			nextDocumentPane.InsertChildAt(0, layoutElement);
			layoutElement.IsActive = true;
			layoutElement.Root.CollectGarbage();
		}

		/// <summary>
		/// <see cref="MoveToPreviousTabGroupCommand"/> dependency property.
		/// </summary>
		public static readonly DependencyProperty MoveToPreviousTabGroupCommandProperty = DependencyProperty.Register(nameof(MoveToPreviousTabGroupCommand), typeof(ICommand), typeof(LayoutItem),
				new FrameworkPropertyMetadata(null, OnMoveToPreviousTabGroupCommandChanged));

		/// <summary>
		/// Gets or sets the move to previous tab group command.
		/// </summary>
		[Bindable(true)]
		[Description("Gets/sets the move to previous tab group command.")]
		[Category("Other")]
		public ICommand MoveToPreviousTabGroupCommand
		{
			get => (ICommand)GetValue(MoveToPreviousTabGroupCommandProperty);
			set => SetValue(MoveToPreviousTabGroupCommandProperty, value);
		}

		/// <summary>Handles changes to the <see cref="MoveToPreviousTabGroupCommand"/> property.</summary>
		private static void OnMoveToPreviousTabGroupCommandChanged(DependencyObject d, DependencyPropertyChangedEventArgs e) => ((LayoutItem)d).OnMoveToPreviousTabGroupCommandChanged(e);

		/// <summary>
		/// Raises the move to previous tab group command changed event.
		/// </summary>
		/// <param name="e">The event arguments.</param>
		protected virtual void OnMoveToPreviousTabGroupCommandChanged(DependencyPropertyChangedEventArgs e)
		{
		}

		private bool CanExecuteMoveToPreviousTabGroupCommand(object parameter)
		{
			if (LayoutElement == null) return false;
			var parentDocumentGroup = LayoutElement.FindParent<LayoutDocumentPaneGroup>();
			return parentDocumentGroup != null &&
					 LayoutElement.Parent is LayoutDocumentPane parentDocumentPane &&
					 parentDocumentGroup.ChildrenCount > 1 &&
					 parentDocumentGroup.IndexOfChild(parentDocumentPane) > 0 &&
					 parentDocumentGroup.Children[parentDocumentGroup.IndexOfChild(parentDocumentPane) - 1] is LayoutDocumentPane;
		}

		private void ExecuteMoveToPreviousTabGroupCommand(object parameter)
		{
			var layoutElement = LayoutElement;
			var parentDocumentGroup = layoutElement.FindParent<LayoutDocumentPaneGroup>();
			var parentDocumentPane = layoutElement.Parent as LayoutDocumentPane;
			var indexOfParentPane = parentDocumentGroup.IndexOfChild(parentDocumentPane);
			var nextDocumentPane = parentDocumentGroup.Children[indexOfParentPane - 1] as LayoutDocumentPane;
			nextDocumentPane.InsertChildAt(0, layoutElement);
			layoutElement.IsActive = true;
			layoutElement.Root.CollectGarbage();
		}

		/// <summary>
		/// Init default commands.
		/// </summary>
		protected virtual void InitDefaultCommands()
		{
			_defaultCloseCommand = new RelayCommand<object>(ExecuteCloseCommand, CanExecuteCloseCommand);
			_defaultFloatCommand = new RelayCommand<object>(ExecuteFloatCommand, CanExecuteFloatCommand);
			_defaultDockAsDocumentCommand = new RelayCommand<object>(ExecuteDockAsDocumentCommand, CanExecuteDockAsDocumentCommand);
			_defaultCloseAllButThisCommand = new RelayCommand<object>(ExecuteCloseAllButThisCommand, CanExecuteCloseAllButThisCommand);
			_defaultCloseAllCommand = new RelayCommand<object>(ExecuteCloseAllCommand, CanExecuteCloseAllCommand);
			_defaultTogglePinCommand = new RelayCommand<object>(ExecuteTogglePinCommand, CanExecuteTogglePinCommand);
			_defaultCloseAllButPinnedCommand = new RelayCommand<object>(ExecuteCloseAllButPinnedCommand, CanExecuteCloseAllButPinnedCommand);
			_defaultKeepOpenCommand = new RelayCommand<object>(ExecuteKeepOpenCommand, CanExecuteKeepOpenCommand);
			_defaultActivateCommand = new RelayCommand<object>(ExecuteActivateCommand, CanExecuteActivateCommand);
			_defaultNewVerticalTabGroupCommand = new RelayCommand<object>(ExecuteNewVerticalTabGroupCommand, CanExecuteNewVerticalTabGroupCommand);
			_defaultNewHorizontalTabGroupCommand = new RelayCommand<object>(ExecuteNewHorizontalTabGroupCommand, CanExecuteNewHorizontalTabGroupCommand);
			_defaultMoveToNextTabGroupCommand = new RelayCommand<object>(ExecuteMoveToNextTabGroupCommand, CanExecuteMoveToNextTabGroupCommand);
			_defaultMoveToPreviousTabGroupCommand = new RelayCommand<object>(ExecuteMoveToPreviousTabGroupCommand, CanExecuteMoveToPreviousTabGroupCommand);
		}

		/// <summary>
		/// Clear default bindings.
		/// </summary>
		protected virtual void ClearDefaultBindings()
		{
			if (CloseCommand == _defaultCloseCommand)
				BindingOperations.ClearBinding(this, CloseCommandProperty);
			if (FloatCommand == _defaultFloatCommand)
				BindingOperations.ClearBinding(this, FloatCommandProperty);
			if (DockAsDocumentCommand == _defaultDockAsDocumentCommand)
				BindingOperations.ClearBinding(this, DockAsDocumentCommandProperty);
			if (CloseAllButThisCommand == _defaultCloseAllButThisCommand)
				BindingOperations.ClearBinding(this, CloseAllButThisCommandProperty);
			if (CloseAllCommand == _defaultCloseAllCommand)
				BindingOperations.ClearBinding(this, CloseAllCommandProperty);
			if (TogglePinCommand == _defaultTogglePinCommand)
				BindingOperations.ClearBinding(this, TogglePinCommandProperty);
			if (CloseAllButPinnedCommand == _defaultCloseAllButPinnedCommand)
				BindingOperations.ClearBinding(this, CloseAllButPinnedCommandProperty);
			if (KeepOpenCommand == _defaultKeepOpenCommand)
				BindingOperations.ClearBinding(this, KeepOpenCommandProperty);
			if (ActivateCommand == _defaultActivateCommand)
				BindingOperations.ClearBinding(this, ActivateCommandProperty);
			if (NewVerticalTabGroupCommand == _defaultNewVerticalTabGroupCommand)
				BindingOperations.ClearBinding(this, NewVerticalTabGroupCommandProperty);
			if (NewHorizontalTabGroupCommand == _defaultNewHorizontalTabGroupCommand)
				BindingOperations.ClearBinding(this, NewHorizontalTabGroupCommandProperty);
			if (MoveToNextTabGroupCommand == _defaultMoveToNextTabGroupCommand)
				BindingOperations.ClearBinding(this, MoveToNextTabGroupCommandProperty);
			if (MoveToPreviousTabGroupCommand == _defaultMoveToPreviousTabGroupCommand)
				BindingOperations.ClearBinding(this, MoveToPreviousTabGroupCommandProperty);
			if (_defaultTabColorBinding != null && BindingOperations.GetBinding(this, TabColorProperty) == _defaultTabColorBinding)
				BindingOperations.ClearBinding(this, TabColorProperty);
			_defaultTabColorBinding = null;
		}

		/// <summary>
		/// Sets the default bindings.
		/// </summary>
		protected virtual void SetDefaultBindings()
		{
			if (CloseCommand == null)
				CloseCommand = _defaultCloseCommand;
			if (FloatCommand == null)
				FloatCommand = _defaultFloatCommand;
			if (DockAsDocumentCommand == null)
				DockAsDocumentCommand = _defaultDockAsDocumentCommand;
			if (CloseAllButThisCommand == null)
				CloseAllButThisCommand = _defaultCloseAllButThisCommand;
			if (CloseAllCommand == null)
				CloseAllCommand = _defaultCloseAllCommand;
			if (TogglePinCommand == null)
				TogglePinCommand = _defaultTogglePinCommand;
			if (CloseAllButPinnedCommand == null)
				CloseAllButPinnedCommand = _defaultCloseAllButPinnedCommand;
			if (KeepOpenCommand == null)
				KeepOpenCommand = _defaultKeepOpenCommand;
			if (ActivateCommand == null)
				ActivateCommand = _defaultActivateCommand;
			if (NewVerticalTabGroupCommand == null)
				NewVerticalTabGroupCommand = _defaultNewVerticalTabGroupCommand;
			if (NewHorizontalTabGroupCommand == null)
				NewHorizontalTabGroupCommand = _defaultNewHorizontalTabGroupCommand;
			if (MoveToNextTabGroupCommand == null)
				MoveToNextTabGroupCommand = _defaultMoveToNextTabGroupCommand;
			if (MoveToPreviousTabGroupCommand == null)
				MoveToPreviousTabGroupCommand = _defaultMoveToPreviousTabGroupCommand;

			IsSelected = LayoutElement.IsSelected;
			IsActive = LayoutElement.IsActive;

			// Seed CanClose from the model with SetCurrentValue rather than a local value. A local value outranks
			// a Style setter, so the plain assignment used to defeat a <Setter Property="CanClose" Value="False"/>
			// whenever the style arrived after the item had already been created - which is what happens when the
			// DataContext is declared in XAML and DocumentsSource is therefore resolved before
			// LayoutItemContainerStyle(Selector) is assigned.
			SetCurrentValue(CanCloseProperty, LayoutElement.CanClose);

			// Only a pinned model is carried over: writing the default would push false through a two-way
			// binding into a view model that has not been read yet.
			if (LayoutElement.IsPinned) SetCurrentValue(IsPinnedProperty, true);
			if (LayoutElement.IsPreview) SetCurrentValue(IsPreviewProperty, true);

			// A model that carries its own tab color (AvalonDock.Mvvm) is bound by default, unless the
			// LayoutItemContainerStyle or the host already gives the item one.
			if (LayoutElement.Content is Core.ITabColored colored
				&& DependencyPropertyHelper.GetValueSource(this, TabColorProperty).BaseValueSource == BaseValueSource.Default)
			{
				_defaultTabColorBinding = new Binding(nameof(Core.ITabColored.TabColor))
				{
					Source = colored,
					Mode = BindingMode.OneWay,
					Converter = new TabColorTextToBrushConverter(),
				};
				SetBinding(TabColorProperty, _defaultTabColorBinding);
			}

			if (LayoutElement.TabColor != null) SetCurrentValue(TabColorProperty, LayoutElement.TabColor);
			if (LayoutElement.TabGroup != null) SetCurrentValue(TabGroupProperty, LayoutElement.TabGroup);
		}

		/// <summary>
		/// Raises the visibility changed event.
		/// </summary>
		protected virtual void OnVisibilityChanged()
		{
			if (LayoutElement != null && Visibility == Visibility.Collapsed)
				LayoutElement.Close();
		}

		/// <summary>
		/// Attaches the handler.
		/// </summary>
		/// <param name="model">The layout model.</param>
		internal virtual void Attach(LayoutContent model)
		{
			LayoutElement = model;
			Model = model.Content;
			InitDefaultCommands();
			LayoutElement.IsSelectedChanged += LayoutElement_IsSelectedChanged;
			LayoutElement.IsActiveChanged += LayoutElement_IsActiveChanged;
			LayoutElement.PropertyChanged += LayoutElement_PropertyChanged;
			DataContext = this;
		}

		/// <summary>
		/// Detaches the handler.
		/// </summary>
		internal virtual void Detach()
		{
			LayoutElement.IsSelectedChanged -= LayoutElement_IsSelectedChanged;
			LayoutElement.IsActiveChanged -= LayoutElement_IsActiveChanged;
			LayoutElement.PropertyChanged -= LayoutElement_PropertyChanged;
			LayoutElement = null;
			Model = null;
		}

		/// <summary>
		/// Clear default bindings.
		/// </summary>
		internal void _ClearDefaultBindings() => ClearDefaultBindings();

		/// <summary>
		/// Set default bindings.
		/// </summary>
		internal void _SetDefaultBindings() => SetDefaultBindings();

		/// <summary>
		/// Is view exists.
		/// </summary>
		/// <returns>true if the instance is view exists; otherwise, false.</returns>
		internal bool IsViewExists() => _view != null;

		private void LayoutElement_IsActiveChanged(object sender, EventArgs e)
		{
			if (!_isActiveReentrantFlag.CanEnter) return;
			using (_isActiveReentrantFlag.Enter())
			{
				var bnd = BindingOperations.GetBinding(this, IsActiveProperty);
				IsActive = LayoutElement.IsActive;
				var bnd2 = BindingOperations.GetBinding(this, IsActiveProperty);
			}
		}

		private void LayoutElement_PropertyChanged(object sender, PropertyChangedEventArgs e)
		{
			if (e.PropertyName == nameof(LayoutContent.IsPinned) && LayoutElement != null)
				SetCurrentValue(IsPinnedProperty, LayoutElement.IsPinned);
			if (e.PropertyName == nameof(LayoutContent.IsPreview) && LayoutElement != null)
				SetCurrentValue(IsPreviewProperty, LayoutElement.IsPreview);
			if (e.PropertyName == nameof(LayoutContent.TabColor) && LayoutElement != null)
				SetCurrentValue(TabColorProperty, LayoutElement.TabColor);
			if (e.PropertyName == nameof(LayoutContent.TabGroup) && LayoutElement != null)
				SetCurrentValue(TabGroupProperty, LayoutElement.TabGroup);
		}

		private void LayoutElement_IsSelectedChanged(object sender, EventArgs e)
		{
			if (!_isSelectedReentrantFlag.CanEnter) return;
			using (_isSelectedReentrantFlag.Enter())
			{
				IsSelected = LayoutElement.IsSelected;
			}
		}

		private static void OnToolTipChanged(DependencyObject s, DependencyPropertyChangedEventArgs e) => ((LayoutItem)s).OnToolTipChanged();

		private void OnToolTipChanged()
		{
			if (LayoutElement != null) LayoutElement.ToolTip = ToolTip;
		}

		private static void OnVisibilityChanged(DependencyObject s, DependencyPropertyChangedEventArgs e) => ((LayoutItem)s).OnVisibilityChanged();
	}
}