using System.Globalization;
using System.Windows;
using System.Windows.Controls;

namespace DonationRoulette;

public sealed partial class OperatorWindow
{
 void BuildTestDonation(Panel parent)
 {
  var fields=new WrapPanel{Margin=new Thickness(0,5,0,0)};parent.Children.Add(fields);
  var platform=new ComboBox{ItemsSource=new[]{"SOOP · 별풍선","치지직 · 원"},Width=154,Margin=new Thickness(4),SelectedIndex=0};
  System.Windows.Automation.AutomationProperties.SetName(platform,"테스트 후원 플랫폼");
  var amount=new TextBox{Width=120,Margin=new Thickness(4),Text="33"};System.Windows.Automation.AutomationProperties.SetName(amount,"테스트 후원 수량 또는 금액");
  var nickname=new TextBox{Width=152,Margin=new Thickness(4),Text="테스트 후원",MaxLength=100};System.Windows.Automation.AutomationProperties.SetName(nickname,"테스트 후원 닉네임");
  var hint=new TextBlock{TextWrapping=TextWrapping.Wrap,Foreground=OperatorTheme.Muted,Margin=new Thickness(4,5,4,8)};
  var unit=new TextBlock{VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(4)};
  fields.Children.Add(platform);fields.Children.Add(amount);fields.Children.Add(unit);fields.Children.Add(nickname);
  parent.Children.Add(hint);
  string Platform()=>platform.SelectedIndex==0?"soop":"chzzk";
  void Update()
  {
   unit.Text=Platform()=="soop"?"개":"원";
   if(!long.TryParse(amount.Text,NumberStyles.Integer,CultureInfo.InvariantCulture,out var value)||value<0){hint.Text="수량·금액은 0 이상의 정수로 입력하세요.";return;}
   var donation=TestDonations.Create(Platform(),value,nickname.Text);var match=Rules.Match(Current.Rules,donation);
   hint.Text=match==null?"일치 규칙 없음 · 접수 기록만 저장됩니다. 실제 결제는 발생하지 않습니다.":$"적용 규칙: {match.Name} · {value:N0} {donation.Unit} · 실제 결제 없음";
  }
  void DefaultAmount(){var rule=Current.Rules.OrderByDescending(r=>r.Priority).FirstOrDefault(r=>r.Enabled&&r.Platform==Platform());amount.Text=(rule?.Minimum??(Platform()=="soop"?33:1000)).ToString(CultureInfo.InvariantCulture);Update();}
  platform.SelectionChanged+=(_,_)=>DefaultAmount();amount.TextChanged+=(_,_)=>Update();nickname.TextChanged+=(_,_)=>Update();
  var actions=new WrapPanel();parent.Children.Add(actions);
  Button(actions,"테스트 후원 보내기",()=>{
   if(!long.TryParse(amount.Text,NumberStyles.Integer,CultureInfo.InvariantCulture,out var value))throw new ArgumentException("수량·금액은 정수로 입력하세요");
   var donation=TestDonations.Create(Platform(),value,nickname.Text);var id=runtime.Receive(donation);
   resumeCaption.Text=id==null?"테스트 후원 기록 저장 · 일치하는 규칙 없음":workflow.Stopped?"테스트 후원 접수 · 재개를 누르면 진행합니다.":runtime.ActiveMusic!=null?"테스트 후원 접수 · 현재 곡이 끝난 뒤 룰렛을 진행합니다.":"테스트 후원을 접수했습니다.";Update();
  });DefaultAmount();
 }
}
