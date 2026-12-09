using System;
using System.Globalization;
using System.Windows.Data;
using System.Windows.Markup;
using System.Windows.Media;

namespace AvalonDock.Converters
{
	/// <summary>
	/// Converts the color text of <see cref="Core.ITabColored.TabColor"/>, such as <c>"#4682B4"</c> or
	/// <c>"SteelBlue"</c>, into the brush of <see cref="Layout.LayoutContent.TabColor"/>.
	/// <see langword="null"/>, empty or text that is not a color becomes <see langword="null"/>.
	/// </summary>
	public class TabColorTextToBrushConverter : MarkupExtension, IValueConverter
	{
		/// <summary>
		/// Converts color text into a frozen brush.
		/// </summary>
		/// <param name="text">The color text.</param>
		/// <returns>The brush, or <see langword="null"/> when the text is empty or not a color.</returns>
		public static Brush ToBrush(string text)
		{
			if (string.IsNullOrWhiteSpace(text))
				return null;

			try
			{
				var brush = new BrushConverter().ConvertFromInvariantString(text.Trim()) as Brush;
				if (brush != null && brush.CanFreeze)
					brush.Freeze();
				return brush;
			}
			catch (Exception ex) when (ex is FormatException || ex is NotSupportedException || ex is ArgumentException)
			{
				return null;
			}
		}

		/// <inheritdoc/>
		public object Convert(object value, Type targetType, object parameter, CultureInfo culture) => ToBrush(value as string);

		/// <inheritdoc/>
		public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
		{
			throw new NotSupportedException();
		}

		/// <inheritdoc/>
		public override object ProvideValue(IServiceProvider serviceProvider)
		{
			return ConverterCreater.Get<TabColorTextToBrushConverter>();
		}
	}
}