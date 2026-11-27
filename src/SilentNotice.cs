using System.Windows;
using System.Windows.Controls;

namespace DonationRoulette;

// WPF-only notices: never call the native MessageBox API or play system sounds.
public static class SilentNotice
{
 public static MessageBoxResult Show(string message,string title="안내")=>Show(null,message,title);
 public static MessageBoxResult Show(Window? owner,string message,string title="안내",MessageBoxButton buttons=MessageBoxButton.OK)
 {
  var window=new Window{Title=title,Width=520,SizeToContent=SizeToContent.Height,MaxHeight=650,ResizeMode=ResizeMode.NoResize,ShowInTaskbar=owner==null,WindowStartupLocation=owner==null?WindowStartupLocation.CenterScreen:WindowStartupLocation.CenterOwner};
  if(owner!=null)window.Owner=owner;OperatorTheme.Apply(window);
  var panel=new StackPanel{Margin=new Thickness(20)};
  panel.Children.Add(new ScrollViewer{MaxHeight=480,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Content=new TextBlock{Text=message,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,0,0,16)}});
  var actions=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right};panel.Children.Add(actions);
  var result=buttons==MessageBoxButton.YesNo?MessageBoxResult.No:MessageBoxResult.OK;
  void Add(string label,MessageBoxResult value){var button=OperatorTheme.MakeButton(label);button.Click+=(_,_)=>{result=value;window.Close();};actions.Children.Add(button);}
  if(buttons==MessageBoxButton.YesNo){Add("취소",MessageBoxResult.No);Add("확인",MessageBoxResult.Yes);}else Add("확인",MessageBoxResult.OK);
  window.Content=panel;window.ShowDialog();return result;
 }
}
