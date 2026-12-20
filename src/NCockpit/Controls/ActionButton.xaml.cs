using System.Windows.Input;
using Microsoft.Maui.Controls;

namespace NCockpit.Controls;

/// <summary>
/// Filled navy button with an optional FontAwesome glyph or image icon and a
/// bold text label. Shows a lighter hover state and a dimmed disabled state,
/// matching the design of the <see cref="QuickAction"/> and <see cref="GlyphButton"/>
/// controls.
/// </summary>
public partial class ActionButton : ContentView
{
    public ActionButton()
    {
        InitializeComponent();
    }

    public static readonly BindableProperty TextProperty = BindableProperty.Create(
        nameof(Text), typeof(string), typeof(ActionButton), default(string));

    public string Text
    {
        get => (string)GetValue(TextProperty);
        set => SetValue(TextProperty, value);
    }

    public static readonly BindableProperty GlyphProperty = BindableProperty.Create(
        nameof(Glyph), typeof(string), typeof(ActionButton), default(string),
        propertyChanged: OnGlyphChanged);

    public string Glyph
    {
        get => (string)GetValue(GlyphProperty);
        set => SetValue(GlyphProperty, value);
    }

    public static readonly BindableProperty ImageSourceProperty = BindableProperty.Create(
        nameof(ImageSource), typeof(ImageSource), typeof(ActionButton), null,
        propertyChanged: OnImageSourceChanged);

    public ImageSource ImageSource
    {
        get => (ImageSource)GetValue(ImageSourceProperty);
        set => SetValue(ImageSourceProperty, value);
    }

    public static readonly BindableProperty IconSizeProperty = BindableProperty.Create(
        nameof(IconSize), typeof(double), typeof(ActionButton), 13.0,
        propertyChanged: OnIconSizeChanged);

    public double IconSize
    {
        get => (double)GetValue(IconSizeProperty);
        set => SetValue(IconSizeProperty, value);
    }

    public static readonly BindableProperty CommandProperty = BindableProperty.Create(
        nameof(Command), typeof(ICommand), typeof(ActionButton), null);

    public ICommand Command
    {
        get => (ICommand)GetValue(CommandProperty);
        set => SetValue(CommandProperty, value);
    }

    public static readonly BindableProperty CommandParameterProperty = BindableProperty.Create(
        nameof(CommandParameter), typeof(object), typeof(ActionButton), null);

    public object CommandParameter
    {
        get => GetValue(CommandParameterProperty);
        set => SetValue(CommandParameterProperty, value);
    }

    public static readonly BindableProperty CanExecuteProperty = BindableProperty.Create(
        nameof(CanExecute), typeof(bool), typeof(ActionButton), true,
        propertyChanged: OnCanExecuteChanged);

    /// <summary>
    /// Whether the button is enabled. When false the background turns grey and
    /// hover feedback is suppressed.
    /// </summary>
    public bool CanExecute
    {
        get => (bool)GetValue(CanExecuteProperty);
        set => SetValue(CanExecuteProperty, value);
    }

    private static void OnGlyphChanged(BindableObject sender, object oldValue, object newValue)
    {
        ((ActionButton)sender).UpdateIconVisibility();
    }

    private static void OnImageSourceChanged(BindableObject sender, object oldValue, object newValue)
    {
        ((ActionButton)sender).UpdateIconVisibility();
    }

    private static void OnIconSizeChanged(BindableObject sender, object oldValue, object newValue)
    {
        ((ActionButton)sender).ApplyIconSize();
    }

    private static void OnCanExecuteChanged(BindableObject sender, object oldValue, object newValue)
    {
        ((ActionButton)sender).ApplyEnabledState();
    }

    private void UpdateIconVisibility()
    {
        if (!string.IsNullOrEmpty(Glyph))
        {
            GlyphLabel.Text = Glyph;
            GlyphLabel.IsVisible = true;
            ImageIcon.IsVisible = false;
        }
        else if (ImageSource is not null)
        {
            ImageIcon.Source = ImageSource;
            ImageIcon.IsVisible = true;
            GlyphLabel.IsVisible = false;
        }
        else
        {
            GlyphLabel.IsVisible = false;
            ImageIcon.IsVisible = false;
        }
    }

    private void ApplyIconSize()
    {
        GlyphLabel.FontSize = IconSize;
        ImageIcon.WidthRequest = IconSize;
        ImageIcon.HeightRequest = IconSize;
    }

    private void OnPointerEntered(object? sender, PointerEventArgs e)
    {
        if (!CanExecute)
        {
            return;
        }

        Border.Background = (Color)Application.Current!.Resources["NavyHover"];
    }

    private void OnPointerExited(object? sender, PointerEventArgs e)
    {
        ApplyEnabledState();
    }

    private void ApplyEnabledState()
    {
        var resources = Application.Current!.Resources;
        Border.Background = CanExecute
            ? (Color)resources["Navy"]
            : (Color)resources["TextMuted"];
    }

    protected override void OnHandlerChanged()
    {
        base.OnHandlerChanged();
        UpdateIconVisibility();
        ApplyIconSize();
        ApplyEnabledState();
    }
}