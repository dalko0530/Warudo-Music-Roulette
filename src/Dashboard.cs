using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

namespace DonationRoulette;

public sealed partial class OperatorWindow
{
 internal TabControl Navigation {get;private set;}=null!;
 readonly TextBlock stateBadge=new(){FontWeight=FontWeights.SemiBold,VerticalAlignment=VerticalAlignment.Center};
 readonly TextBlock profileCaption=new(){Foreground=OperatorTheme.Muted,Margin=new Thickness(0,4,0,0)};
 readonly TextBlock connectionCaption=new(){TextWrapping=TextWrapping.Wrap,Foreground=OperatorTheme.Muted};
 readonly TextBlock musicCaption=new(){TextWrapping=TextWrapping.Wrap,FontSize=16,FontWeight=FontWeights.SemiBold};
 readonly TextBlock outfitCaption=new(){TextWrapping=TextWrapping.Wrap,Foreground=OperatorTheme.Muted,Margin=new Thickness(0,6,0,0)};
 readonly TextBlock queueCaption=new(){TextWrapping=TextWrapping.Wrap,Foreground=OperatorTheme.Muted,Margin=new Thickness(4,2,4,8)};
 readonly TextBlock resumeCaption=new(){TextWrapping=TextWrapping.Wrap,Foreground=OperatorTheme.Muted,Margin=new Thickness(0,4,0,0)};
 void BuildShell(TabControl tabs)
 {
  var root=new DockPanel{Margin=new Thickness(14),Background=Background};Content=new Border{Background=Background,Child=root};
  var header=new Grid{Margin=new Thickness(4,0,4,14)};header.ColumnDefinitions.Add(new());header.ColumnDefinitions.Add(new(){Width=GridLength.Auto});
  var brand=new StackPanel();brand.Children.Add(new TextBlock{Text="WARUDO  /  후원 슬롯",FontSize=22,FontWeight=FontWeights.Bold});brand.Children.Add(profileCaption);header.Children.Add(brand);
  var badge=new Border{Child=stateBadge,Background=new SolidColorBrush(Color.FromRgb(36,41,51)),CornerRadius=new CornerRadius(7),Padding=new Thickness(14,8,14,8),VerticalAlignment=VerticalAlignment.Center};Grid.SetColumn(badge,1);header.Children.Add(badge);DockPanel.SetDock(header,Dock.Top);root.Children.Add(header);
  var footer=new TextBlock{Text="로컬 운영 콘솔  ·  연결 복구 후에는 대기열을 확인하고 수동 재개하세요.",Foreground=OperatorTheme.Muted,FontSize=11,Margin=new Thickness(4,10,4,0),TextWrapping=TextWrapping.Wrap};DockPanel.SetDock(footer,Dock.Bottom);root.Children.Add(footer);root.Children.Add(tabs);
 }
 void FinishNavigation()
 {
  string[] order=["운영 대시보드","후원 규칙 · 룰렛","음악 라이브러리","의상 명령","음원 · 출력 장치","방송 전 점검","후원 · 실행 기록","프로필 관리","고급 설정 · 백업"];
  var items=Navigation.Items.Cast<TabItem>().OrderBy(t=>Array.IndexOf(order,t.Header.ToString())).ToArray();Navigation.Items.Clear();
  foreach(var item in items){item.Header=(Convert.ToString(item.Header)??"") switch{"후원 규칙 · 룰렛"=>"후원 규칙","음원 · 출력 장치"=>"출력 장치","후원 · 실행 기록"=>"실행 기록","프로필 관리"=>"프로필","고급 설정 · 백업"=>"설정 · 백업",var label=>label};Navigation.Items.Add(item);}
  Navigation.SelectedIndex=0;
 }
 static TextBlock SectionTitle(string text)=>new(){Text=text,FontSize=14,FontWeight=FontWeights.SemiBold,Margin=new Thickness(0,0,0,8)};
 Button StretchButton(Panel panel,string label,Action action,bool primary=false,bool danger=false)
 {
  var button=Button(panel,label,action);button.Width=double.NaN;button.HorizontalAlignment=HorizontalAlignment.Stretch;if(primary||danger)OperatorTheme.Primary(button,danger);return button;
 }
 void BuildDashboard(TabControl tabs,LocalSecrets secrets)
 {
  var dashboard=new Grid();
  dashboard.ColumnDefinitions.Add(new(){Width=new GridLength(2,GridUnitType.Star)});
  dashboard.ColumnDefinitions.Add(new(){Width=new GridLength(3,GridUnitType.Star)});
  tabs.Items.Add(new TabItem{Header="운영 대시보드",Content=dashboard});
  var top=new StackPanel();
  dashboard.Children.Add(new ScrollViewer{Content=top,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
  var queue=new DockPanel{Margin=new Thickness(12,0,0,0)};
  Grid.SetColumn(queue,1);dashboard.Children.Add(queue);
  var mainActions=new UniformGrid{Columns=3,Margin=new Thickness(-4,0,-4,8)};
  StretchButton(mainActions,"일시정지",()=>{runtime.PauseDisplay();resumeCaption.Text="일시정지 중 · 재개하면 이어서 진행합니다.";});StretchButton(mainActions,"재개",()=>resumeCaption.Text=runtime.ResumeAll(),primary:true);StretchButton(mainActions,"긴급 정지",()=>{runtime.Emergency();resumeCaption.Text="긴급 정지 중 · 재개하면 정상 대기열부터 진행합니다.";},danger:true);top.Children.Add(mainActions);
  var summary=new StackPanel();summary.Children.Add(connectionCaption);summary.Children.Add(resumeCaption);
  var details=new Expander{Header="연결 상태 · 정지 사유 자세히",Content=new ScrollViewer{Content=status,MaxHeight=150,VerticalScrollBarVisibility=ScrollBarVisibility.Auto}};summary.Children.Add(details);top.Children.Add(OperatorTheme.Card(summary));
  var playback=new StackPanel();playback.Children.Add(musicCaption);playback.Children.Add(outfitCaption);
  var transport=new WrapPanel{Margin=new Thickness(-4,4,-4,-4)};Button(transport,"음악 중지",()=>{runtime.StopCurrentMusic();resumeCaption.Text="현재 곡 중지 · 재개하면 다음 대기곡부터 진행합니다.";});Button(transport,"음악 건너뛰기",()=>runtime.Skip());foreach(Button button in transport.Children)button.Height=36;playback.Children.Add(transport);top.Children.Add(OperatorTheme.Card(playback));
  var auxiliaryContent=new StackPanel();BuildTestDonation(auxiliaryContent);var tools=new WrapPanel();auxiliaryContent.Children.Add(tools);
  Button(tools,"방송 주소 복사",()=>Clipboard.SetText($"http://127.0.0.1:{runtime.ServerPort}/roulette?v={RoulettePage.CacheVersion}#{secrets.Screen}"));
  Button(tools,"미리보기 주소",()=>Clipboard.SetText($"http://127.0.0.1:{runtime.ServerPort}/roulette?v={RoulettePage.CacheVersion}&preview=1#{secrets.Screen}"));
  Button(tools,"브리지 주소 복사",()=>Clipboard.SetText($"http://127.0.0.1:{runtime.ServerPort}/bridge?v={RoulettePage.CacheVersion}#{secrets.Bridge}"));
  Button(tools,"종료 대기 취소",()=>runtime.CancelDrain());
  top.Children.Add(new Expander{Header="테스트 후원 · 화면 주소",Content=auxiliaryContent});
  BuildQueues(queue);
 }
 void RetrySelected()
 {
  var job=Selected();if(job.State=="display-held"){runtime.ReplayDisplay(job.Id);return;}
  if(job.State is not ("held" or "error" or "interrupted" or "uncertain"))throw new InvalidOperationException("재시도 가능한 상태가 아닙니다");
  workflow.Transition(job.Id,job.State,job.Winner==null?"pending":"ready","운영자 같은 결과 재시도");
  if(!workflow.Stopped&&!workflow.HasState("error",job.Rule.Kind)&&!workflow.HasState("uncertain",job.Rule.Kind))runtime.ResumeLane(job.Rule.Kind);
 }
 void CompleteSelected()
 {
  var job=Selected();if(job.State!="uncertain")throw new InvalidOperationException("전송 불확실 작업만 가능");workflow.Transition(job.Id,job.State,"completed","운영자 수동 완료: 재전송 없음");if(!workflow.Stopped&&!workflow.HasState("error","outfit")&&!workflow.HasState("uncertain","outfit"))runtime.ResumeLane("outfit");
 }
 void CancelSelected()
 {
  var job=Selected();if(job.State is "playing" or "starting" or "sending" or "displaying" or "uncertain" or "completed" or "cancelled")throw new InvalidOperationException("진행 중 작업은 먼저 중지하세요");workflow.Transition(job.Id,job.State,"cancelled","운영자 취소 — 후원 보존");
 }
}
