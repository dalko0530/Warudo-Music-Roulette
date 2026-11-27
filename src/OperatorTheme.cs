using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Markup;

namespace DonationRoulette;

public static class OperatorTheme
{
 public static DataTemplate LabelTemplate {get;}=(DataTemplate)XamlReader.Parse("""<DataTemplate xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"><TextBlock Text="{Binding Label}" TextWrapping="Wrap" LineHeight="22" Foreground="#E8EBF0"/></DataTemplate>""");
 public static SolidColorBrush Ink=new(Color.FromRgb(232,235,240)),Muted=new(Color.FromRgb(173,182,196)),Accent=new(Color.FromRgb(97,217,187));
 public static void Apply(Window window)
 {
  #pragma warning disable WPF0001
  window.ThemeMode=ThemeMode.Dark;
  #pragma warning restore WPF0001
  window.FontFamily=new FontFamily(new Uri("pack://application:,,,/"),"./Fonts/#Pretendard");window.FontSize=14;window.Foreground=Ink;window.Background=new SolidColorBrush(Color.FromRgb(15,17,21));window.UseLayoutRounding=true;window.SnapsToDevicePixels=true;
  var resources=(ResourceDictionary)XamlReader.Parse("""
<ResourceDictionary xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">
 <Style TargetType="TextBlock"><Setter Property="Foreground" Value="#E8EBF0"/></Style>
 <Style TargetType="DataGrid"><Setter Property="Foreground" Value="#E8EBF0"/><Setter Property="Background" Value="#191C23"/><Setter Property="RowBackground" Value="#242832"/><Setter Property="HorizontalGridLinesBrush" Value="#444C5D"/><Setter Property="VerticalGridLinesBrush" Value="#444C5D"/></Style>
 <Style TargetType="DataGridColumnHeader"><Setter Property="Foreground" Value="#E8EBF0"/><Setter Property="Background" Value="#303743"/><Setter Property="Padding" Value="8"/></Style>
 <Style TargetType="ComboBoxItem"><Setter Property="Foreground" Value="#E8EBF0"/><Setter Property="Background" Value="#242832"/><Style.Triggers><Trigger Property="IsHighlighted" Value="True"><Setter Property="Background" Value="#36554F"/></Trigger></Style.Triggers></Style>
 <Style TargetType="Button">
  <Setter Property="MinHeight" Value="40"/><Setter Property="Padding" Value="12,7"/><Setter Property="Margin" Value="4"/>
  <Setter Property="Background" Value="#242832"/><Setter Property="Foreground" Value="#E8EBF0"/><Setter Property="BorderBrush" Value="#444C5D"/><Setter Property="BorderThickness" Value="1"/><Setter Property="Cursor" Value="Hand"/>
  <Setter Property="HorizontalContentAlignment" Value="Center"/><Setter Property="VerticalContentAlignment" Value="Center"/>
  <Setter Property="Template"><Setter.Value><ControlTemplate TargetType="Button">
   <Border x:Name="Surface" CornerRadius="7" Background="{TemplateBinding Background}" BorderBrush="{TemplateBinding BorderBrush}" BorderThickness="{TemplateBinding BorderThickness}" Padding="{TemplateBinding Padding}">
    <ContentPresenter HorizontalAlignment="{TemplateBinding HorizontalContentAlignment}" VerticalAlignment="{TemplateBinding VerticalContentAlignment}" RecognizesAccessKey="True"/>
   </Border>
   <ControlTemplate.Triggers><Trigger Property="IsMouseOver" Value="True"><Setter TargetName="Surface" Property="Opacity" Value="0.8"/><Setter TargetName="Surface" Property="BorderBrush" Value="#61D9BB"/></Trigger><Trigger Property="IsKeyboardFocused" Value="True"><Setter TargetName="Surface" Property="BorderBrush" Value="#61D9BB"/><Setter TargetName="Surface" Property="BorderThickness" Value="2"/></Trigger><Trigger Property="IsPressed" Value="True"><Setter TargetName="Surface" Property="Opacity" Value="0.65"/></Trigger><Trigger Property="IsEnabled" Value="False"><Setter Property="Opacity" Value="0.4"/></Trigger></ControlTemplate.Triggers>
  </ControlTemplate></Setter.Value></Setter>
 </Style>
 <Style TargetType="TextBox"><Setter Property="Foreground" Value="#E8EBF0"/><Setter Property="CaretBrush" Value="#E8EBF0"/><Setter Property="Padding" Value="9,7"/><Setter Property="MinHeight" Value="36"/><Setter Property="BorderBrush" Value="#444C5D"/><Setter Property="Background" Value="#191C23"/><Setter Property="VerticalContentAlignment" Value="Center"/><Setter Property="SelectionBrush" Value="#367363"/></Style>
 <Style TargetType="ComboBox"><Setter Property="Foreground" Value="#E8EBF0"/><Setter Property="MinHeight" Value="36"/><Setter Property="VerticalContentAlignment" Value="Center"/><Setter Property="Margin" Value="0,3,0,7"/>
  <Setter Property="Template"><Setter.Value><ControlTemplate TargetType="ComboBox"><Grid>
   <ToggleButton HorizontalAlignment="Stretch" VerticalAlignment="Stretch" Focusable="False" ClickMode="Press" IsChecked="{Binding IsDropDownOpen,RelativeSource={RelativeSource TemplatedParent},Mode=TwoWay}">
    <ToggleButton.Template><ControlTemplate TargetType="ToggleButton"><Border Background="#242832" BorderBrush="#444C5D" BorderThickness="1" CornerRadius="5"><TextBlock Text="▾" Foreground="#E8EBF0" HorizontalAlignment="Right" VerticalAlignment="Center" Margin="0,0,9,0"/></Border></ControlTemplate></ToggleButton.Template>
   </ToggleButton>
   <ContentPresenter IsHitTestVisible="False" VerticalAlignment="Center" Margin="9,0,25,0" Content="{TemplateBinding SelectionBoxItem}" ContentTemplate="{TemplateBinding SelectionBoxItemTemplate}" ContentTemplateSelector="{TemplateBinding ItemTemplateSelector}"/>
   <Popup x:Name="PART_Popup" Placement="Bottom" AllowsTransparency="True" IsOpen="{TemplateBinding IsDropDownOpen}">
    <Border Background="#242832" BorderBrush="#444C5D" BorderThickness="1" MinWidth="{Binding ActualWidth,RelativeSource={RelativeSource TemplatedParent}}">
     <ScrollViewer MaxHeight="{TemplateBinding MaxDropDownHeight}"><ItemsPresenter/></ScrollViewer>
    </Border>
   </Popup>
  </Grid></ControlTemplate></Setter.Value></Setter>
 </Style>
 <Style TargetType="ListBox"><Setter Property="BorderBrush" Value="#373E4B"/><Setter Property="Background" Value="#191C23"/><Setter Property="ScrollViewer.HorizontalScrollBarVisibility" Value="Disabled"/><Setter Property="ScrollViewer.VerticalScrollBarVisibility" Value="Auto"/><Setter Property="HorizontalContentAlignment" Value="Stretch"/><Setter Property="Template"><Setter.Value><ControlTemplate TargetType="ListBox"><Border BorderBrush="{TemplateBinding BorderBrush}" BorderThickness="1" Background="{TemplateBinding Background}" CornerRadius="7"><Grid><ScrollViewer Focusable="False" CanContentScroll="True" HorizontalScrollBarVisibility="Disabled" VerticalScrollBarVisibility="Auto"><ItemsPresenter/></ScrollViewer><TextBlock x:Name="Empty" Text="표시할 항목이 없습니다" Foreground="#A6B0C0" HorizontalAlignment="Center" VerticalAlignment="Center" Visibility="Collapsed"/></Grid></Border><ControlTemplate.Triggers><Trigger Property="HasItems" Value="False"><Setter TargetName="Empty" Property="Visibility" Value="Visible"/></Trigger></ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter></Style>
 <Style TargetType="ListBoxItem"><Setter Property="Padding" Value="10"/><Setter Property="Margin" Value="3"/><Setter Property="HorizontalContentAlignment" Value="Stretch"/><Setter Property="Template"><Setter.Value><ControlTemplate TargetType="ListBoxItem"><Border x:Name="Row" Background="#222630" CornerRadius="6" BorderBrush="Transparent" BorderThickness="1" Padding="{TemplateBinding Padding}"><ContentPresenter/></Border><ControlTemplate.Triggers><Trigger Property="IsSelected" Value="True"><Setter TargetName="Row" Property="Background" Value="#253E3A"/><Setter TargetName="Row" Property="BorderBrush" Value="#61D9BB"/></Trigger><Trigger Property="IsMouseOver" Value="True"><Setter TargetName="Row" Property="BorderBrush" Value="#8EA6B8"/></Trigger></ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter></Style>
 <Style TargetType="TabControl"><Setter Property="Background" Value="#191C23"/><Setter Property="BorderThickness" Value="0"/><Setter Property="Padding" Value="8"/></Style>
 <Style TargetType="TabItem"><Setter Property="Padding" Value="12,10"/><Setter Property="Margin" Value="2"/><Setter Property="Foreground" Value="#B5BFCD"/><Setter Property="Template"><Setter.Value><ControlTemplate TargetType="TabItem"><Border x:Name="Tab" Background="Transparent" CornerRadius="6" Padding="{TemplateBinding Padding}"><ContentPresenter x:Name="TabLabel" ContentSource="Header" VerticalAlignment="Center" HorizontalAlignment="Left"/></Border><ControlTemplate.Triggers><Trigger Property="IsSelected" Value="True"><Setter TargetName="Tab" Property="Background" Value="#253E3A"/><Setter TargetName="TabLabel" Property="TextElement.Foreground" Value="#61D9BB"/><Setter TargetName="TabLabel" Property="TextElement.FontWeight" Value="SemiBold"/></Trigger><Trigger Property="IsMouseOver" Value="True"><Setter TargetName="Tab" Property="Background" Value="#303743"/></Trigger></ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter></Style>
 <Style TargetType="Expander"><Setter Property="Foreground" Value="#E8EBF0"/><Setter Property="Margin" Value="0,6,0,6"/><Setter Property="Padding" Value="6"/></Style>
 <Style TargetType="CheckBox"><Setter Property="Foreground" Value="#E8EBF0"/><Setter Property="Margin" Value="0,8,0,8"/></Style>
</ResourceDictionary>
""");
  window.Resources.MergedDictionaries.Add(resources);
 }
 public static Button MakeButton(string label)
 {
  var button=new Button{Width=140,Height=52,MinHeight=36,Padding=new Thickness(10,5,10,5),HorizontalAlignment=HorizontalAlignment.Left,ToolTip=label,Content=new TextBlock{Text=label,TextWrapping=TextWrapping.Wrap,TextAlignment=TextAlignment.Center}};
  System.Windows.Automation.AutomationProperties.SetName(button,label);
  if(label.Contains("\uC0AD\uC81C")||label.Contains("\uC791\uC5C5 \uCDE8\uC18C")){button.Foreground=new SolidColorBrush(Color.FromRgb(255,155,163));button.BorderBrush=new SolidColorBrush(Color.FromRgb(122,62,74));}
  if(label is "\uADDC\uCE59 \uCD94\uAC00" or "\uC74C\uC545 \uB4F1\uB85D" or "\uBA85\uB839 \uB4F1\uB85D" or "\uBC29\uC1A1 \uC804 \uC810\uAC80 \uC2E4\uD589" or "\uAC80\uC99D \uD6C4 \uC800\uC7A5 \u00B7 \uC810\uAC80")Primary(button);
  return button;
 }
 public static void Primary(Button button,bool danger=false)
 {
  button.Background=danger?new SolidColorBrush(Color.FromRgb(185,28,48)):new SolidColorBrush(Color.FromRgb(20,108,93));button.Foreground=Brushes.White;button.BorderBrush=button.Background;button.FontWeight=FontWeights.SemiBold;
 }
 public static Border Card(UIElement content)=>new(){Child=content,Background=new SolidColorBrush(Color.FromRgb(27,30,38)),BorderBrush=new SolidColorBrush(Color.FromRgb(55,62,75)),BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(9),Padding=new Thickness(12),Margin=new Thickness(0,0,0,8)};
}
