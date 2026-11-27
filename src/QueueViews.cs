using System.Windows;
using System.Windows.Controls;

namespace DonationRoulette;

public sealed partial class OperatorWindow
{
    readonly TabControl queueTabs=new();
    readonly Dictionary<string,ListBox> queueLists=new();
    readonly Dictionary<string,int> queuePages=new();
    readonly Dictionary<string,int> renderedPages=new();
    readonly TextBlock pageLabel=new(){Margin=new Thickness(8)};
    static bool WaitingDisplay(Job job)=>job.Rule.Roulette&&job.State is "pending" or "held" or "display-pending" or "display-held" or "displaying";
    static bool Outstanding(Job job)=>job.State is not ("completed" or "cancelled");
    static string StateLabel(string state)=>state switch{
        "pending"=>"추첨 대기","held"=>"추첨 보류","display-pending"=>"결과 공개 대기","display-held"=>"화면 보류 · 수동 재개 필요","displaying"=>"룰렛 표시 중",
        "ready"=>"실행 대기","starting"=>"음원 준비 중","playing"=>"음악 재생 중","sending"=>"명령 전송 중","uncertain"=>"전송 여부 불확실",
        "interrupted"=>"음악 중단 · 확인 필요","error"=>"오류 보류","cancelled"=>"취소 / 건너뜀","completed"=>"완료",_=>state};
    void BuildQueues(DockPanel dashboard)
    {
        var heading=SectionTitle("작업 대기열");DockPanel.SetDock(heading,Dock.Top);dashboard.Children.Add(heading);DockPanel.SetDock(queueCaption,Dock.Top);dashboard.Children.Add(queueCaption);
        var manage=new StackPanel();
        var actions=new WrapPanel{Margin=new Thickness(-4,4,-4,0)};manage.Children.Add(actions);
        Button(actions,"같은 결과 재시도",RetrySelected);Button(actions,"재전송 없이 완료",CompleteSelected);Button(actions,"선택 작업 취소",CancelSelected);Button(actions,"순서 위로 ↑",()=>ReorderSelected(-1));Button(actions,"순서 아래로 ↓",()=>ReorderSelected(1));
        var manager=new Expander{Header="선택 작업 · 오류 복구",Content=new ScrollViewer{Content=manage,MaxHeight=128,VerticalScrollBarVisibility=ScrollBarVisibility.Auto}};DockPanel.SetDock(manager,Dock.Bottom);dashboard.Children.Add(manager);
        var paging=new WrapPanel{Margin=new Thickness(-4,0,-4,0)};DockPanel.SetDock(paging,Dock.Bottom);dashboard.Children.Add(paging);
        var prev=Button(paging,"이전",()=>ChangePage(-1));prev.Width=88;prev.Height=36;var next=Button(paging,"다음",()=>ChangePage(1));next.Width=88;next.Height=36;pageLabel.TextWrapping=TextWrapping.Wrap;paging.Children.Add(pageLabel);
        foreach(var (key,name) in new[]{("display","슬롯"),("music","음악"),("outfit","의상"),("all","전체")})
        {
            var list=key=="all"?jobs:new ListBox{ItemTemplate=OperatorTheme.LabelTemplate};queueLists[key]=list;queuePages[key]=0;
            queueTabs.Items.Add(new TabItem{Header=name,Tag=key,Content=list});
        }
        dashboard.Children.Add(queueTabs);
    }
    void ChangePage(int offset){var key=(queueTabs.SelectedItem as TabItem)?.Tag as string??"display";queuePages[key]=Math.Max(0,queuePages[key]+offset);Refresh();}
    void RefreshQueues()
    {
        foreach(var (key,view) in queueLists)
        {
            var selected=(view.SelectedItem as Row)?.Job.Id;
            var page=workflow.Page(key,queuePages[key]);queuePages[key]=page.Index;
            var rows=page.Rows.Select(j=>new Row(j,$"{(j.Donation.IsTest?"[테스트]":"[실제]")} {j.Rule.Name}  ·  {StateLabel(j.State)}\n{j.Donation.Nickname}  →  {(j.Winner==null?"결과 미확정":j.Rule.Candidates.FirstOrDefault(c=>c.Id==j.Winner)?.Name)}"+(string.IsNullOrEmpty(j.Error)?"":"\n"+j.Error))).ToArray();
            if(!renderedPages.TryGetValue(key,out var previousPage)||previousPage!=page.Index||
               view.ItemsSource is not Row[] previous||!previous.Select(r=>(r.Job.Id,r.Label,r.Job.State,r.Job.Attempt)).SequenceEqual(rows.Select(r=>(r.Job.Id,r.Label,r.Job.State,r.Job.Attempt))))
            {
                renderedPages[key]=page.Index;
                view.ItemsSource=rows;
                view.SelectedItem=rows.FirstOrDefault(r=>r.Job.Id==selected);
            }
            if((queueTabs.SelectedItem as TabItem)?.Tag as string==key)pageLabel.Text=$"{page.Index+1}쪽 · {page.Total}건";
        }
    }
    string QueueSummary(QueueTotals totals)
    {
        return $"대기열: 룰렛 {totals.Display} / 음악 {totals.Music} / 의상 {totals.Outfit}"+(totals.Outstanding>runtime.Config.QueueWarning?" — 대기 건수 경고 (자동 삭제 없음)":"")+$"\n음악 예상 구간 합계: {TimeSpan.FromSeconds(totals.KnownMusicSeconds):g}"+(totals.KnownMusicCount<totals.Music?" + 길이 미확정 작업 있음":" (대기·오류 복구 시간 제외)")+(runtime.Draining?"\n남은 작업 처리 후 종료 대기 중 — 이후 접수 후원은 보관":"")+(runtime.Config.Port!=runtime.ServerPort?$"\n설정 포트 {runtime.Config.Port}: 앱 다음 실행에 적용 / 현재 포트 {runtime.ServerPort}":"");
    }
    string ConnectionSummary()=>"수신 브리지: "+(runtime.BridgeConnected?"응답 중 (플랫폼 로그인 미확인)":"응답 없음")+" / Warudo 경로: "+runtime.CommandPathReport;
    void RefreshStatus(QueueTotals totals)
    {
        var flags=workflow.Flags.Select(f=>f switch{"emergency"=>"긴급 정지","restart"=>"재시작 확인 대기","manual"=>"전체 수동 정지","shutdown"=>"종료 보관","display"=>"룰렛 표시 보류","music"=>"음악 대기열 정지","outfit"=>"의상 대기열 정지",_=>f});
        var music=runtime.ActiveMusic is string id?workflow.FindJob(id):null;
        profileCaption.Text="프로필  ·  "+Current.Name;stateBadge.Text=workflow.Flags.Contains("emergency")?"긴급 정지":workflow.Stopped?"일시정지":workflow.Flags.Any(f=>f is "music" or "outfit" or "display")?"일부 대기":"운영 중";stateBadge.Foreground=workflow.Flags.Contains("emergency")?new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(255,155,163)):OperatorTheme.Accent;
        connectionCaption.Text=$"슬롯 화면  {(runtime.ScreenConnected?"응답 중":"미연결")}    ·    후원 브리지  {(runtime.BridgeConnected?"응답 중":"미연결")}";
        musicCaption.Text=music==null?(workflow.HasState("error","music")?"음악 오류 · 해당 항목을 재시도하세요":workflow.LaneStopped("music")?"음악 정지 · 위의 재개를 누르세요":"음악 대기 중"):$"{music.Rule.Candidates.FirstOrDefault(c=>c.Id==music.Winner)?.Name}  ·  {runtime.Music.Position:mm\\:ss}";
        outfitCaption.Text="마지막 전송 의상  ·  "+(string.IsNullOrWhiteSpace(runtime.LastCommand)?"아직 없음":runtime.LastCommand);
        queueCaption.Text=$"슬롯 {totals.Display}건   /   음악 {totals.Music}건   /   의상 {totals.Outfit}건"+(totals.Outstanding>runtime.Config.QueueWarning?"\n대기 건수 경고 · 자동 삭제하지 않습니다":"");
        status.Text=$"프로필: {runtime.Config.ActiveProfile} / 정지 사유: {string.Join(", ",flags)}\n룰렛 화면: {(runtime.ScreenConnected?"브라우저 응답 중 (방송 노출 미확인)":"미연결")} / 현재 음악: {(music==null?"없음":music.Rule.Candidates.FirstOrDefault(c=>c.Id==music.Winner)?.Name)} {runtime.Music.Position:mm\\:ss}\n마지막 의상 명령: {runtime.LastCommand}\n플랫폼 로그인·연결: Warudo 플러그인에서 관리, 앱에서는 미확인\n"+QueueSummary(totals)+"\n"+ConnectionSummary();
    }
    void ReorderSelected(int offset){var lane=(queueTabs.SelectedItem as TabItem)?.Tag as string;if(lane=="all")throw new InvalidOperationException("순서 변경은 해당 실행 대기열 탭에서 선택하세요");workflow.Reorder(Selected().Id,offset,lane);}
}
