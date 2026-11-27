using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Markup;

namespace DonationRoulette;

public static class OperatorTheme
{
 public static DataTemplate LabelTemplate {get;}=(DataTemplate)XamlReader.Parse("""<DataTemplate xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"><TextBlock Text="{Binding Label}" TextWrapping="Wrap" LineHeight="22"/></DataTemplate>""");
 public static SolidColorBrush Ink=new(Color.FromRgb(27,43,65)),Muted=new(Color.FromRgb(93,110,130)),Accent=new(Color.FromRgb(15,118,110));
 public static void Apply(Window window)
 {
  window.FontFamily=new FontFamily(new Uri("pack://application:,,,/"),"./Fonts/#Pretendard");window.FontSize=14;window.Foreground=Ink;window.Background=new SolidColorBrush(Color.FromRgb(242,245,249));window.UseLayoutRounding=true;window.SnapsToDevicePixels=true;
  var resources=(ResourceDictionary)XamlReader.Parse("""
<ResourceDictionary xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">
 <Style TargetType="Button">
  <Setter Property="MinHeight" Value="40"/><Setter Property="Padding" Value="12,7"/><Setter Property="Margin" Value="4"/>
  <Setter Property="Background" Value="#FFFFFF"/><Setter Property="Foreground" Value="#243952"/><Setter Property="BorderBrush" Value="#CBD5E1"/><Setter Property="BorderThickness" Value="1"/><Setter Property="Cursor" Value="Hand"/>
  <Setter Property="HorizontalContentAlignment" Value="Center"/><Setter Property="VerticalContentAlignment" Value="Center"/>
  <Setter Property="Template"><Setter.Value><ControlTemplate TargetType="Button">
   <Border x:Name="Surface" CornerRadius="7" Background="{TemplateBinding Background}" BorderBrush="{TemplateBinding BorderBrush}" BorderThickness="{TemplateBinding BorderThickness}" Padding="{TemplateBinding Padding}">
    <ContentPresenter HorizontalAlignment="{TemplateBinding HorizontalContentAlignment}" VerticalAlignment="{TemplateBinding VerticalContentAlignment}" RecognizesAccessKey="True"/>
   </Border>
   <ControlTemplate.Triggers><Trigger Property="IsMouseOver" Value="True"><Setter TargetName="Surface" Property="Opacity" Value="0.8"/><Setter TargetName="Surface" Property="BorderBrush" Value="#0F766E"/></Trigger><Trigger Property="IsKeyboardFocused" Value="True"><Setter TargetName="Surface" Property="BorderBrush" Value="#0F766E"/><Setter TargetName="Surface" Property="BorderThickness" Value="2"/></Trigger><Trigger Property="IsPressed" Value="True"><Setter TargetName="Surface" Property="Opacity" Value="0.65"/></Trigger><Trigger Property="IsEnabled" Value="False"><Setter Property="Opacity" Value="0.4"/></Trigger></ControlTemplate.Triggers>
  </ControlTemplate></Setter.Value></Setter>
 </Style>
 <Style TargetType="TextBox"><Setter Property="Padding" Value="9,7"/><Setter Property="MinHeight" Value="36"/><Setter Property="BorderBrush" Value="#CBD5E1"/><Setter Property="Background" Value="White"/><Setter Property="VerticalContentAlignment" Value="Center"/><Setter Property="SelectionBrush" Value="#99D5CF"/></Style>
 <Style TargetType="ComboBox"><Setter Property="MinHeight" Value="36"/><Setter Property="Padding" Value="8,5"/><Setter Property="VerticalContentAlignment" Value="Center"/><Setter Property="Margin" Value="0,3,0,7"/></Style>
 <Style TargetType="ListBox"><Setter Property="BorderBrush" Value="#E0E7EF"/><Setter Property="Background" Value="White"/><Setter Property="ScrollViewer.HorizontalScrollBarVisibility" Value="Disabled"/><Setter Property="ScrollViewer.VerticalScrollBarVisibility" Value="Auto"/><Setter Property="HorizontalContentAlignment" Value="Stretch"/><Setter Property="Template"><Setter.Value><ControlTemplate TargetType="ListBox"><Border BorderBrush="{TemplateBinding BorderBrush}" BorderThickness="1" Background="{TemplateBinding Background}" CornerRadius="7"><Grid><ScrollViewer Focusable="False" CanContentScroll="True" HorizontalScrollBarVisibility="Disabled" VerticalScrollBarVisibility="Auto"><ItemsPresenter/></ScrollViewer><TextBlock x:Name="Empty" Text="표시할 항목이 없습니다" Foreground="#64748B" HorizontalAlignment="Center" VerticalAlignment="Center" Visibility="Collapsed"/></Grid></Border><ControlTemplate.Triggers><Trigger Property="HasItems" Value="False"><Setter TargetName="Empty" Property="Visibility" Value="Visible"/></Trigger></ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter></Style>
 <Style TargetType="ListBoxItem"><Setter Property="Padding" Value="10"/><Setter Property="Margin" Value="3"/><Setter Property="HorizontalContentAlignment" Value="Stretch"/><Setter Property="Template"><Setter.Value><ControlTemplate TargetType="ListBoxItem"><Border x:Name="Row" Background="#F5F8FC" CornerRadius="6" BorderBrush="Transparent" BorderThickness="1" Padding="{TemplateBinding Padding}"><ContentPresenter/></Border><ControlTemplate.Triggers><Trigger Property="IsSelected" Value="True"><Setter TargetName="Row" Property="Background" Value="#E3F4F0"/><Setter TargetName="Row" Property="BorderBrush" Value="#0F766E"/></Trigger><Trigger Property="IsMouseOver" Value="True"><Setter TargetName="Row" Property="BorderBrush" Value="#7C9EAA"/></Trigger></ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter></Style>
 <Style TargetType="TabControl"><Setter Property="Background" Value="White"/><Setter Property="BorderThickness" Value="0"/><Setter Property="Padding" Value="8"/></Style>
 <Style TargetType="TabItem"><Setter Property="Padding" Value="12,10"/><Setter Property="Margin" Value="2"/><Setter Property="Foreground" Value="#52647A"/><Setter Property="Template"><Setter.Value><ControlTemplate TargetType="TabItem"><Border x:Name="Tab" Background="Transparent" CornerRadius="6" Padding="{TemplateBinding Padding}"><ContentPresenter x:Name="TabLabel" ContentSource="Header" VerticalAlignment="Center" HorizontalAlignment="Left"/></Border><ControlTemplate.Triggers><Trigger Property="IsSelected" Value="True"><Setter TargetName="Tab" Property="Background" Value="#E3F4F0"/><Setter TargetName="TabLabel" Property="TextElement.Foreground" Value="#0F766E"/><Setter TargetName="TabLabel" Property="TextElement.FontWeight" Value="SemiBold"/></Trigger><Trigger Property="IsMouseOver" Value="True"><Setter TargetName="Tab" Property="Background" Value="#EDF2F7"/></Trigger></ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter></Style>
 <Style TargetType="Expander"><Setter Property="Margin" Value="0,6,0,6"/><Setter Property="Padding" Value="6"/></Style>
 <Style TargetType="CheckBox"><Setter Property="Margin" Value="0,8,0,8"/></Style>
</ResourceDictionary>
""");
  window.Resources.MergedDictionaries.Add(resources);
 }
 public static Button MakeButton(string label)
 {
  var button=new Button{Width=140,Height=52,MinHeight=36,Padding=new Thickness(10,5,10,5),HorizontalAlignment=HorizontalAlignment.Left,ToolTip=label,Content=new TextBlock{Text=label,TextWrapping=TextWrapping.Wrap,TextAlignment=TextAlignment.Center}};
  System.Windows.Automation.AutomationProperties.SetName(button,label);
  if(label.Contains("\uC0AD\uC81C")||label.Contains("\uC791\uC5C5 \uCDE8\uC18C")){button.Foreground=Brushes.Firebrick;button.BorderBrush=new SolidColorBrush(Color.FromRgb(239,182,191));}
  if(label is "\uADDC\uCE59 \uCD94\uAC00" or "\uC74C\uC545 \uB4F1\uB85D" or "\uBA85\uB839 \uB4F1\uB85D" or "\uBC29\uC1A1 \uC804 \uC810\uAC80 \uC2E4\uD589" or "\uAC80\uC99D \uD6C4 \uC800\uC7A5 \u00B7 \uC810\uAC80")Primary(button);
  return button;
 }
 public static void Primary(Button button,bool danger=false)
 {
  button.Background=danger?new SolidColorBrush(Color.FromRgb(185,28,48)):Accent;button.Foreground=Brushes.White;button.BorderBrush=button.Background;button.FontWeight=FontWeights.SemiBold;
 }
 public static Border Card(UIElement content)=>new(){Child=content,Background=Brushes.White,BorderBrush=new SolidColorBrush(Color.FromRgb(224,231,239)),BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(9),Padding=new Thickness(12),Margin=new Thickness(0,0,0,8)};
}
