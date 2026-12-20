using System.Windows;
using System.Windows.Markup;
using System.Windows.Media;

namespace TimeLock.App;

/// <summary>מראה אחיד: צבעים, כפתורים מעוגלים, שדות טקסט וכרטיסי חסימה.</summary>
static class Theme
{
    public static readonly Brush Bg = Hex("#F3F5F9");
    public static readonly Brush Card = Brushes.White;
    public static readonly Brush Line = Hex("#E2E8F0");
    public static readonly Brush Text = Hex("#1E293B");
    public static readonly Brush Muted = Hex("#64748B");
    public static readonly Brush Accent = Hex("#2563EB");
    public static readonly Brush Navy = Hex("#16264C");
    public static readonly Brush GoodBg = Hex("#DCFCE7");
    public static readonly Brush GoodFg = Hex("#166534");
    public static readonly Brush BadBg = Hex("#FEE2E2");
    public static readonly Brush BadFg = Hex("#991B1B");

    static Brush Hex(string hex) { var b = (SolidColorBrush)new BrushConverter().ConvertFromString(hex)!; b.Freeze(); return b; }

    /// <summary>רקע וגופן לחלון.</summary>
    public static void Style(Window w)
    {
        w.Background = Bg; w.Foreground = Text; w.FontFamily = new FontFamily("Segoe UI");
    }

    public static void Apply(Application app)
    {
        try
        {
            var dict = (ResourceDictionary)XamlReader.Parse(Xaml);
            app.Resources.MergedDictionaries.Add(dict);
        }
        catch (Exception)
        {
            // אם העיצוב נכשל מסיבה כלשהי, התוכנה ממשיכה עם המראה הרגיל של Windows
        }
    }

    const string Xaml = """
<ResourceDictionary xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
                    xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">
  <Style TargetType="Button">
    <Setter Property="Background" Value="White"/>
    <Setter Property="Foreground" Value="#1E293B"/>
    <Setter Property="BorderBrush" Value="#CBD5E1"/>
    <Setter Property="BorderThickness" Value="1"/>
    <Setter Property="Padding" Value="14,6,14,6"/>
    <Setter Property="Cursor" Value="Hand"/>
    <Setter Property="Template">
      <Setter.Value>
        <ControlTemplate TargetType="Button">
          <Border x:Name="bd" Background="{TemplateBinding Background}" BorderBrush="{TemplateBinding BorderBrush}"
                  BorderThickness="{TemplateBinding BorderThickness}" CornerRadius="8" Padding="{TemplateBinding Padding}">
            <ContentPresenter HorizontalAlignment="Center" VerticalAlignment="Center"/>
          </Border>
          <ControlTemplate.Triggers>
            <Trigger Property="IsMouseOver" Value="True">
              <Setter TargetName="bd" Property="Background" Value="#EEF2FF"/>
              <Setter TargetName="bd" Property="BorderBrush" Value="#2563EB"/>
            </Trigger>
            <Trigger Property="IsPressed" Value="True">
              <Setter TargetName="bd" Property="Background" Value="#DBE4FF"/>
            </Trigger>
            <Trigger Property="IsDefault" Value="True">
              <Setter TargetName="bd" Property="Background" Value="#2563EB"/>
              <Setter TargetName="bd" Property="BorderBrush" Value="#2563EB"/>
              <Setter Property="Foreground" Value="White"/>
            </Trigger>
            <Trigger Property="Tag" Value="primary">
              <Setter TargetName="bd" Property="Background" Value="#2563EB"/>
              <Setter TargetName="bd" Property="BorderBrush" Value="#2563EB"/>
              <Setter Property="Foreground" Value="White"/>
            </Trigger>
            <Trigger Property="Tag" Value="danger">
              <Setter Property="Foreground" Value="#B91C1C"/>
            </Trigger>
            <MultiTrigger>
              <MultiTrigger.Conditions>
                <Condition Property="IsMouseOver" Value="True"/>
                <Condition Property="Tag" Value="primary"/>
              </MultiTrigger.Conditions>
              <Setter TargetName="bd" Property="Background" Value="#1D4ED8"/>
            </MultiTrigger>
            <MultiTrigger>
              <MultiTrigger.Conditions>
                <Condition Property="IsMouseOver" Value="True"/>
                <Condition Property="IsDefault" Value="True"/>
              </MultiTrigger.Conditions>
              <Setter TargetName="bd" Property="Background" Value="#1D4ED8"/>
            </MultiTrigger>
            <Trigger Property="IsEnabled" Value="False">
              <Setter Property="Opacity" Value="0.5"/>
            </Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>

  <Style TargetType="TextBox">
    <Setter Property="BorderBrush" Value="#CBD5E1"/>
    <Setter Property="Padding" Value="6,5,6,5"/>
    <Setter Property="Template">
      <Setter.Value>
        <ControlTemplate TargetType="TextBox">
          <Border x:Name="bd" Background="White" BorderBrush="{TemplateBinding BorderBrush}" BorderThickness="1" CornerRadius="6">
            <ScrollViewer x:Name="PART_ContentHost" Margin="{TemplateBinding Padding}"/>
          </Border>
          <ControlTemplate.Triggers>
            <Trigger Property="IsKeyboardFocusWithin" Value="True">
              <Setter TargetName="bd" Property="BorderBrush" Value="#2563EB"/>
            </Trigger>
            <Trigger Property="IsReadOnly" Value="True">
              <Setter TargetName="bd" Property="Background" Value="#F8FAFC"/>
            </Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>

  <Style TargetType="PasswordBox">
    <Setter Property="BorderBrush" Value="#CBD5E1"/>
    <Setter Property="Padding" Value="6,5,6,5"/>
    <Setter Property="Template">
      <Setter.Value>
        <ControlTemplate TargetType="PasswordBox">
          <Border x:Name="bd" Background="White" BorderBrush="{TemplateBinding BorderBrush}" BorderThickness="1" CornerRadius="6">
            <ScrollViewer x:Name="PART_ContentHost" Margin="{TemplateBinding Padding}"/>
          </Border>
          <ControlTemplate.Triggers>
            <Trigger Property="IsKeyboardFocusWithin" Value="True">
              <Setter TargetName="bd" Property="BorderBrush" Value="#2563EB"/>
            </Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>

  <Style x:Key="RuleCard" TargetType="ListBoxItem">
    <Setter Property="Margin" Value="0,0,0,8"/>
    <Setter Property="Padding" Value="14,10,14,10"/>
    <Setter Property="HorizontalContentAlignment" Value="Stretch"/>
    <Setter Property="Template">
      <Setter.Value>
        <ControlTemplate TargetType="ListBoxItem">
          <Border x:Name="bd" Background="White" BorderBrush="#E2E8F0" BorderThickness="1" CornerRadius="10" Padding="{TemplateBinding Padding}">
            <ContentPresenter/>
          </Border>
          <ControlTemplate.Triggers>
            <Trigger Property="IsMouseOver" Value="True">
              <Setter TargetName="bd" Property="BorderBrush" Value="#93B4F5"/>
            </Trigger>
            <Trigger Property="IsSelected" Value="True">
              <Setter TargetName="bd" Property="Background" Value="#EFF6FF"/>
              <Setter TargetName="bd" Property="BorderBrush" Value="#2563EB"/>
            </Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>
</ResourceDictionary>
""";
}
