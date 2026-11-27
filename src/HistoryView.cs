using System.Windows;
using System.Windows.Controls;

namespace DonationRoulette;

public sealed partial class OperatorWindow
{
    int historyPage;
    readonly ComboBox historyFilter=new(){ItemsSource=new[]{"전체","실제 후원·실행","테스트·수동 실행","운영 설정·상태"},SelectedIndex=0,MinWidth=160};
    readonly TextBox historySearch=new(){MinWidth=200,Margin=new Thickness(5)};
    readonly TextBlock historyLabel=new(){Margin=new Thickness(8)};
    TabItem? historyTab;
    void BuildHistory(TabControl tabs)
    {
        var panel=new DockPanel();var controls=new WrapPanel();DockPanel.SetDock(controls,Dock.Top);panel.Children.Add(controls);panel.Children.Add(logs);
        controls.Children.Add(historyFilter);controls.Children.Add(new TextBlock{Text="이벤트·작업 ID / 기록 검색",VerticalAlignment=VerticalAlignment.Center});controls.Children.Add(historySearch);
        Button(controls,"검색 · 새로고침",()=>{historyPage=0;RefreshHistory();});Button(controls,"이전 100건",()=>{historyPage=Math.Max(0,historyPage-1);RefreshHistory();});Button(controls,"다음 100건",()=>{historyPage++;RefreshHistory();});controls.Children.Add(historyLabel);
        historyFilter.SelectionChanged+=(_,_)=>{historyPage=0;RefreshHistory();};historyTab=new TabItem{Header="후원 · 실행 기록",Content=panel};tabs.Items.Add(historyTab);
        tabs.SelectionChanged+=(_,e)=>{if(ReferenceEquals(e.OriginalSource,tabs)&&historyTab.IsSelected)RefreshHistory();};
    }
    void RefreshHistory()
    {
        var filter=historyFilter.SelectedIndex switch{1=>"actual",2=>"test",3=>"operation",_=>"all"};var page=workflow.History(historyPage,filter,historySearch.Text.Trim());historyPage=page.Index;
        historyLabel.Text=$"{page.Index+1}쪽 / 전체 {page.Total}건 (UTC, 원본 기록 보존)";
        logs.Text=string.Join(Environment.NewLine+Environment.NewLine,page.Rows.Select(r=>$"{r.Id} | {r.Time} | {(r.IsTest==true?"테스트":r.IsTest==false?"실제":"운영")} | {r.Kind}\n후원: {r.EventId??"-"} / 작업: {r.JobId} / 프로필: {r.Profile??"-"}\n{r.Detail}"));
    }
}
