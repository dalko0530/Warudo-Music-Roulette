using System.IO;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using NAudio.Wave;
namespace DonationRoulette;
public sealed partial class OperatorWindow
{
 readonly ListBox ruleList=new(){ItemTemplate=OperatorTheme.LabelTemplate,MinHeight=220};
 readonly Dictionary<string,ListBox> libraries=new();
 readonly TextBox preflight=new(){IsReadOnly=true,AcceptsReturn=true,VerticalContentAlignment=VerticalAlignment.Top,TextWrapping=TextWrapping.Wrap,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
 sealed record RuleRow(Rule Rule,string Label);
 sealed record ItemRow(LibraryItem Item,string Label);
 Profile Current=>runtime.Config.Profiles.Single(p=>p.Id==runtime.Config.ActiveProfile);
 void Apply(Configuration config)
 {
  config=ConfigurationFile.Parse(System.Text.Json.JsonSerializer.Serialize(config));
  config=config with{Profiles=config.Profiles.Select(p=>p with{Rules=p.Rules.Select(r=>{
   var old=runtime.Config.Profiles.FirstOrDefault(x=>x.Id==p.Id)?.Rules.FirstOrDefault(x=>x.Id==r.Id);
   return old!=null&&System.Text.Json.JsonSerializer.Serialize(old)!=System.Text.Json.JsonSerializer.Serialize(r)&&r.Version<=old.Version?r with{Version=old.Version+1}:r;
  }).ToArray()}).ToArray()};
  if(config.ActiveProfile!=runtime.Config.ActiveProfile&&workflow.OutstandingCount>0)throw new InvalidOperationException("미처리 작업이 있어 프로필 전환 불가");
  runtime.ApplyConfiguration(config,settings.Save);workflow.Note("","configuration-saved",config.ActiveProfile);UpdateEditor();RefreshManagement();RefreshAudio(false);
 }
 void ApplyProfile(Profile profile)=>Apply(runtime.Config with{Profiles=runtime.Config.Profiles.Select(p=>p.Id==profile.Id?profile:p).ToArray()});
 Rule PickRule()=>(ruleList.SelectedItem as RuleRow)?.Rule??throw new InvalidOperationException("규칙 선택 필요");
 void BuildManagement(TabControl tabs)
 {
  var rulePanel=new DockPanel();var controls=new WrapPanel();DockPanel.SetDock(controls,Dock.Top);rulePanel.Children.Add(controls);rulePanel.Children.Add(ruleList);tabs.Items.Insert(1,new TabItem{Header="후원 규칙 · 룰렛",Content=rulePanel});
  Button(controls,"규칙 추가",()=>{var r=Editors.Rule(this,Current);if(r!=null)ApplyProfile(ProfileOperations.SaveRule(Current,r));});
  Button(controls,"선택 규칙 편집",()=>{var r=Editors.Rule(this,Current,PickRule());if(r!=null)ApplyProfile(ProfileOperations.SaveRule(Current,r));});
  Button(controls,"일반 룰렛 돌리기",()=>runtime.RunRoulette(PickRule()));
  Button(controls,"음원 폴더로 후보 교체",()=>{
   var rule=PickRule();if(rule.Kind!="music")throw new InvalidOperationException("음악 규칙을 선택하세요");
   var picker=new OpenFolderDialog();if(picker.ShowDialog()!=true)return;
   var files=Directory.EnumerateFiles(picker.FolderName).Where(f=>Path.GetExtension(f).ToLowerInvariant() is ".mp3" or ".wav").OrderBy(f=>f,StringComparer.OrdinalIgnoreCase).ToArray();
   if(files.Length==0)throw new InvalidOperationException("선택 폴더에 MP3/WAV 파일이 없습니다");
   var songs=files.Select(f=>{
    using var reader=new AudioFileReader(f);
    var old=(Current.Music??[]).FirstOrDefault(i=>string.Equals(i.Target.Reference,f,StringComparison.OrdinalIgnoreCase));
    var song=new Candidate(old?.Target.Id??Guid.NewGuid().ToString(),Path.GetFileNameWithoutExtension(f),1,Path.GetFullPath(f),Volume:old?.Target.Volume??.7);
    AudioEngine.ValidateSegment(song,reader.TotalTime.TotalSeconds);return song;
   }).ToArray();
   if(SilentNotice.Show(this,$"선택 규칙의 후보를 {songs.Length}곡으로 교체합니다. 모두 동일 가중치로 파일 전체를 재생합니다.\n새 후원부터 적용되며, 이미 접수된 후원은 기존 곡을 유지합니다. 기존 음원은 대기열 처리 후 이동·삭제하세요.","음원 후보 교체",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
   ApplyProfile(ProfileOperations.ReplaceMusicCandidates(Current,rule.Id,songs));
  });
  Button(controls,"활성 전환",()=>{var r=PickRule();ApplyProfile(ProfileOperations.SaveRule(Current,r with{Enabled=!r.Enabled}));});
  Button(controls,"규칙 삭제",()=>{var r=PickRule();if(SilentNotice.Show(this,"선택 규칙을 삭제할까요? 이미 접수된 작업은 보존합니다.","규칙 삭제",MessageBoxButton.YesNo)==MessageBoxResult.Yes)ApplyProfile(Current with{Rules=Current.Rules.Where(x=>x.Id!=r.Id).ToArray()});});
  Button(controls,"우선순위 위로",()=>MoveRule(-1));Button(controls,"우선순위 아래로",()=>MoveRule(1));
  Button(controls,"조건 테스트",()=>{
   var rule=PickRule();var d=new FormDialog("규칙 매칭 테스트",this);d.Text("amount","후원 수량 / 금액",rule.Minimum);
   d.Action("일치 규칙 확인 (실행 없음)",()=>{var donation=new Donation(rule.Platform,Guid.NewGuid().ToString(),"규칙 검사",d.Integer("amount"),rule.Unit,true);var match=Rules.Match(Current.Rules,donation);SilentNotice.Show(d,match==null?"일치 규칙 없음":$"적용: {match.Name} / 우선순위 {match.Priority}");});
   d.Action("테스트 후원 접수 (실행 대기열에 등록)",()=>{runtime.Receive(new(rule.Platform,Guid.NewGuid().ToString(),"규칙 테스트",d.Integer("amount"),rule.Unit,true,EventIdSource:"test-generated"));d.DialogResult=true;});d.ShowDialog();
  });
  foreach(var kind in new[]{"music","outfit"})BuildLibrary(tabs,kind);
  var profilePanel=new StackPanel{Margin=new Thickness(12)};tabs.Items.Add(new TabItem{Header="프로필 관리",Content=profilePanel});
  var profiles=new ComboBox{DisplayMemberPath="Name",SelectedValuePath="Id"};
  void ProfileOptions(){profiles.ItemsSource=runtime.Config.Profiles;profiles.SelectedValue=runtime.Config.ActiveProfile;}
  ProfileOptions();profilePanel.Children.Add(profiles);
  Button(profilePanel,"선택 프로필 전환",()=>{if(profiles.SelectedItem is Profile p){Apply(runtime.Config with{ActiveProfile=p.Id});ProfileOptions();}});
  Button(profilePanel,"프로필 추가",()=>{var d=new FormDialog("프로필 추가",this);d.Text("name","방송 / 스트리머 이름","");d.Action("추가",()=>{var name=d.Value("name");if(name.Length==0)throw new ArgumentException("이름 필요");Apply(runtime.Config with{Profiles=[..runtime.Config.Profiles,new(Guid.NewGuid().ToString(),name,[])]});ProfileOptions();d.DialogResult=true;});d.ShowDialog();});
  Button(profilePanel,"선택 프로필 이름 변경",()=>{if(profiles.SelectedItem is not Profile p)return;var d=new FormDialog("프로필 이름 변경",this);d.Text("name","이름",p.Name);d.Action("저장",()=>{ApplyProfile(p with{Name=d.Value("name")});ProfileOptions();d.DialogResult=true;});d.ShowDialog();});
  profilePanel.Children.Add(new TextBlock{Text="백업은 설정 · 백업 메뉴에서 제공합니다. 음원 파일 자체와 인증 키는 포함하지 않습니다.",TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,12,0,0)});
  var checkPanel=new DockPanel();var actions=new StackPanel();DockPanel.SetDock(actions,Dock.Top);checkPanel.Children.Add(actions);checkPanel.Children.Add(preflight);tabs.Items.Add(new TabItem{Header="방송 전 점검",Content=checkPanel});
  AsyncButton(actions,"방송 전 점검 실행",CheckPreparation);
  actions.Children.Add(new TextBlock{Text="실행 테스트는 음악·의상 라이브러리 또는 출력 장치 탭에서 직접 눌러 실행합니다.",Margin=new Thickness(8),TextWrapping=TextWrapping.Wrap});
  RefreshManagement();
 }
 void MoveRule(int delta)
 {
  var selected=PickRule();var rules=Current.Rules.OrderByDescending(r=>r.Priority).ToList();var old=rules.FindIndex(r=>r.Id==selected.Id);var target=Math.Clamp(old+delta,0,rules.Count-1);if(old==target)return;
  (rules[old],rules[target])=(rules[target],rules[old]);ApplyProfile(Current with{Rules=rules.Select((r,i)=>r with{Priority=rules.Count-i,Version=r.Version+1}).ToArray()});workflow.Note("","rule-priority",selected.Id+":"+old+" -> "+target);
 }
 void BuildLibrary(TabControl tabs,string kind)
 {
  var panel=new DockPanel();var controls=new WrapPanel();DockPanel.SetDock(controls,Dock.Top);panel.Children.Add(controls);var list=new ListBox{ItemTemplate=OperatorTheme.LabelTemplate};libraries[kind]=list;panel.Children.Add(list);tabs.Items.Add(new TabItem{Header=kind=="music"?"음악 라이브러리":"의상 명령",Content=panel});
  Button(controls,kind=="music"?"음악 등록":"명령 등록",()=>{var item=Editors.Item(this,kind);if(item!=null)ApplyProfile(ProfileOperations.SaveItem(Current,kind,item));});
  Button(controls,"항목·그룹 편집",()=>{var selected=(list.SelectedItem as ItemRow)?.Item??throw new InvalidOperationException("항목 선택 필요");var item=Editors.Item(this,kind,selected);if(item!=null)ApplyProfile(ProfileOperations.SaveItem(Current,kind,item));});
  Button(controls,"선택 항목 삭제",()=>{
   var item=(list.SelectedItem as ItemRow)?.Item??throw new InvalidOperationException("항목 선택 필요");
   if(Current.Rules.Any(r=>r.Kind==kind&&r.Candidates.Any(c=>c.Id==item.Target.Id)))throw new InvalidOperationException("규칙에서 후보 연결을 제거한 뒤 삭제하세요. 접수된 작업의 참조는 보존됩니다.");
   var items=((kind=="music"?Current.Music:Current.Outfits)??[]).Where(i=>i.Target.Id!=item.Target.Id).ToArray();ApplyProfile(kind=="music"?Current with{Music=items}:Current with{Outfits=items});
  });
  Button(controls,kind=="music"?"수동 음악 실행":"수동 명령 전송",()=>{var item=(list.SelectedItem as ItemRow)?.Item??throw new InvalidOperationException("항목 선택 필요");runtime.Manual(item.Target,kind,item.Group);});
  if(kind=="music")
  {
   AsyncButton(controls,"선택 곡 미리듣기",async()=>{var item=(list.SelectedItem as ItemRow)?.Item??throw new InvalidOperationException("항목 선택 필요");await runtime.Preview(item.Target);});
   Button(controls,"파일 추가",()=>{var picker=new OpenFileDialog{Multiselect=true,Filter="음원|*.mp3;*.wav"};if(picker.ShowDialog()==true)AddMusic(picker.FileNames);});
  }
  else Button(controls,"옷장 연결 안내",()=>SilentNotice.Show(this,"Warudo 내장 On WebSocket Action 노드의 Action을 명령 ID와 맞추고 Exit를 기존 옷장의 특정 의상 설정 흐름에 연결하세요. 송신 완료는 실제 적용 확인을 뜻하지 않습니다. 자동 복구 의상은 없습니다.","Blueprint 연결"));
 }
 void RefreshManagement()
 {
  var selected=(ruleList.SelectedItem as RuleRow)?.Rule.Id;ruleList.ItemsSource=Current.Rules.OrderByDescending(r=>r.Priority).Select(r=>new RuleRow(r,$"{r.Priority}. {(r.Enabled?"[활성]":"[비활성]")} {r.Name} | {r.Platform} {r.Minimum}~{r.Maximum} {r.Unit} | {r.Kind} {(r.Random?"랜덤":"지정")} | v{r.Version}")).ToArray();ruleList.SelectedItem=ruleList.Items.Cast<RuleRow>().FirstOrDefault(r=>r.Rule.Id==selected);
  foreach(var (kind,list) in libraries){var id=(list.SelectedItem as ItemRow)?.Item.Target.Id;list.ItemsSource=((kind=="music"?Current.Music:Current.Outfits)??[]).Select(i=>new ItemRow(i,$"[{i.Group}] {i.Target.Name} | {i.Target.Reference}")).ToArray();list.SelectedItem=list.Items.Cast<ItemRow>().FirstOrDefault(r=>r.Item.Target.Id==id);}
 }
 void AsyncButton(Panel panel,string title,Func<Task> action)
 {
  var button=OperatorTheme.MakeButton(title);button.Click+=async(_,_)=>{button.IsEnabled=false;try{await action();}catch(OperationCanceledException){}catch(Exception e){SilentNotice.Show(this,e.Message,"처리 실패");}finally{button.IsEnabled=true;Refresh();}};panel.Children.Add(button);
 }
 async Task CheckPreparation()
 {
  preflight.Text="점검 중…";var config=runtime.Config;
  var report=await Task.Run(async()=>{
   var lines=new List<string>{"[연결 검사 — 소리·의상 실행 없음]",$"현재 프로필: {config.ActiveProfile}",$"플랫폼: {string.Join(", ",Current.Rules.Where(r=>r.Enabled).Select(r=>r.Platform).Distinct())} / 로그인·연결은 Warudo 플러그인에서 확인",$"수신 브리지: {(runtime.BridgeConnected?"통신 확인":"미연결")}",$"룰렛 브라우저: {(runtime.ScreenConnected?"통신 확인 (최종 방송 노출 미확인)":"미연결")}"};
   lines.Add("Warudo 명령 경로: "+await runtime.CheckCommandPath());
   AudioDevice[] devices=[];try{devices=AudioEngine.Devices();}catch(Exception e){lines.Add("장치 열거 오류: "+e.Message);}
   foreach(var (name,id) in new[]{("음악",config.MusicDevice),("효과음",config.EffectDevice)})lines.Add(name+" 출력: "+(devices.FirstOrDefault(d=>d.Id==id)?.Name??"미선택 또는 장치 없음"));
   try{ConfigurationFile.Parse(System.Text.Json.JsonSerializer.Serialize(config));lines.Add("규칙 구조: 정상");}catch(Exception e){lines.Add("규칙 오류: "+e.Message);}
   foreach(var rule in config.Profiles.Single(p=>p.Id==config.ActiveProfile).Rules){lines.Add($"{rule.Name}: 후보 {rule.Candidates.Length} / 양수 가중치 {rule.Candidates.Count(c=>c.Weight>0)} / 합계 {rule.Candidates.Sum(c=>c.Weight)}");if(rule.Random&&rule.Candidates.All(c=>c.Weight==0))lines.Add("  보류 예상: 모든 가중치가 0");}
   var targets=config.Profiles.Single(p=>p.Id==config.ActiveProfile).Rules.Where(r=>r.Kind=="music").SelectMany(r=>r.Candidates).Concat((config.Profiles.Single(p=>p.Id==config.ActiveProfile).Music??[]).Select(i=>i.Target)).DistinctBy(c=>c.Id);
   foreach(var song in targets){try{using var reader=new AudioFileReader(song.Reference);AudioEngine.ValidateSegment(song.FullSong(),reader.TotalTime.TotalSeconds);lines.Add("음원 정상 (전체 재생): "+song.Name);}catch(Exception e){lines.Add("음원 오류: "+song.Name+" / "+e.Message);}}
   lines.Add("물리 오디오 및 최종 렌더 화면은 현장 확인 필요");return lines;
  });preflight.Text=string.Join(Environment.NewLine,report);
 }
}
