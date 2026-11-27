using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Microsoft.Win32;
namespace DonationRoulette;
public sealed partial class OperatorWindow:Window
{
 readonly Runtime runtime;readonly Workflow workflow;readonly ConfigurationFile settings;
 readonly TextBlock status=new(){TextWrapping=TextWrapping.Wrap,Margin=new Thickness(8)};
 readonly ListBox jobs=new(){ItemTemplate=OperatorTheme.LabelTemplate};
 readonly TextBox editor=new(){AcceptsReturn=true,AcceptsTab=true,VerticalContentAlignment=VerticalAlignment.Top,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Auto};
 readonly TextBox logs=new(){IsReadOnly=true,AcceptsReturn=true,VerticalContentAlignment=VerticalAlignment.Top,TextWrapping=TextWrapping.Wrap,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
 bool allowClose;
 readonly DispatcherTimer timer=new(){Interval=TimeSpan.FromSeconds(1)};
 sealed record Row(Job Job,string Label);
 public OperatorWindow(Runtime runtime,Workflow workflow,ConfigurationFile settings,LocalSecrets secrets)
 {
  this.runtime=runtime;this.workflow=workflow;this.settings=settings;Title="Warudo 후원 슬롯 — 운영 콘솔";MinWidth=768;MinHeight=540;Width=Math.Clamp(SystemParameters.WorkArea.Width*.78,768,1400);Height=Math.Min(980,SystemParameters.WorkArea.Height-40);
  OperatorTheme.Apply(this);
  var tabs=new TabControl{TabStripPlacement=Dock.Top};Navigation=tabs;
  BuildShell(tabs);BuildDashboard(tabs,secrets);
  var configuration=new DockPanel();tabs.Items.Add(new TabItem{Header="고급 설정 · 백업",Content=configuration});var controls=new WrapPanel();DockPanel.SetDock(controls,Dock.Top);configuration.Children.Add(controls);
  AsyncButton(controls,"검증 후 저장 · 점검",async()=>{SaveEditor();await CheckPreparation();});
  AsyncButton(controls,"백업",async()=>{var d=new SaveFileDialog{Filter="설정|*.json"};if(d.ShowDialog()==true)await File.WriteAllTextAsync(d.FileName,JsonSerializer.Serialize(runtime.Config,ConfigurationFile.Json));});
  AsyncButton(controls,"가져오기 · 검증 · 복원",async()=>{var d=new OpenFileDialog{Filter="설정|*.json"};if(d.ShowDialog()==true){var imported=ConfigurationFile.ResolvePaths(ConfigurationFile.Parse(await File.ReadAllTextAsync(d.FileName)),Path.GetDirectoryName(d.FileName)!);Apply(imported);runtime.Music.Volume=imported.MusicVolume;runtime.Effects.Volume=imported.EffectVolume;workflow.Note("","configuration-import",Path.GetFileName(d.FileName));await CheckPreparation();SilentNotice.Show(this,"복원 후 점검 결과는 방송 전 점검 탭에서 확인하세요. 음원 자체와 인증 키는 백업에 포함되지 않습니다.","복원 점검");}});
  configuration.Children.Add(editor);UpdateEditor();BuildManagement(tabs);
  var audio=new StackPanel{Margin=new Thickness(12)};tabs.Items.Add(new TabItem{Header="음원 · 출력 장치",Content=new ScrollViewer{Content=audio,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled}});Device(audio,"음악 장치",true);Device(audio,"효과음 장치",false);
  foreach(var effect in new[]{false,true})AsyncButton(audio,effect?"효과음 테스트":"음악 출력 테스트",async()=>{var path=await Task.Run(()=>TestTone.Write(Path.Combine(Path.GetTempPath(),"WarudoRouletteOutputTest",Guid.NewGuid().ToString())));try{await runtime.Preview(new("output-test","출력 검사",1,path),effect);}finally{File.Delete(path);Directory.Delete(Path.GetDirectoryName(path)!);}});
  Button(audio,"MP3/WAV 추가",()=>{var d=new OpenFileDialog{Filter="음원|*.mp3;*.wav",Multiselect=true};if(d.ShowDialog()==true)AddMusic(d.FileNames);});
  Button(audio,"폴더 추가",()=>{var d=new OpenFolderDialog();if(d.ShowDialog()==true)AddMusic(Directory.EnumerateFiles(d.FolderName).Where(f=>Path.GetExtension(f).ToLowerInvariant() is ".mp3" or ".wav").ToArray());});
  BuildHistory(tabs);FinishNavigation();timer.Tick+=(_,_)=>Refresh();timer.Start();Refresh();
  Closing+=(_,e)=>{
   if(!allowClose&&workflow.OutstandingCount>0)
   {
    e.Cancel=true;var dialog=new FormDialog("미처리 작업이 남아 있습니다",this);
    dialog.Fields.Children.Add(new TextBlock{Text="종료 시작 시점의 미처리 작업만 처리합니다. 그 뒤 새로 들어오는 후원은 저장하고 보관합니다.",TextWrapping=TextWrapping.Wrap});
    dialog.Action("남은 작업 처리 후 종료",()=>{runtime.BeginDrain();dialog.DialogResult=true;});
    dialog.Action("보관 후 종료",()=>{allowClose=true;dialog.DialogResult=true;Dispatcher.BeginInvoke(()=>Close());});
    dialog.Action("종료 취소",()=>{if(runtime.Draining)runtime.CancelDrain();dialog.DialogResult=false;});dialog.ShowDialog();return;
   }
   workflow.SetFlag("shutdown",true);workflow.HoldDisplays();runtime.Music.Stop();runtime.Effects.Stop();timer.Stop();
  };
 }
 Job Selected()=>(((queueTabs.SelectedItem as TabItem)?.Content as ListBox)?.SelectedItem as Row)?.Job??throw new InvalidOperationException("작업 선택 필요");
 Button Button(Panel panel,string text,Action action){var b=OperatorTheme.MakeButton(text);b.Click+=(_,_)=>{try{action();Refresh();}catch(Exception e){SilentNotice.Show(e.Message,"처리 불가");}};panel.Children.Add(b);return b;}
 void UpdateEditor()=>editor.Text=JsonSerializer.Serialize(runtime.Config,ConfigurationFile.Json);
 void SaveEditor(){var c=ConfigurationFile.Parse(editor.Text);if(c.ActiveProfile!=runtime.Config.ActiveProfile&&workflow.OutstandingCount>0)throw new InvalidOperationException("미처리 작업이 있어 프로필 변경 불가");Apply(c);runtime.Music.Volume=c.MusicVolume;runtime.Effects.Volume=c.EffectVolume;}
 void AddMusic(string[] paths)
 {
  if(paths.Length==0)throw new InvalidOperationException("음원 파일 없음");var profile=Current;
  foreach(var file in paths){var full=Path.GetFullPath(file);var old=(profile.Music??[]).FirstOrDefault(i=>i.Target.Reference.Equals(full,StringComparison.OrdinalIgnoreCase));if(old!=null)continue;profile=ProfileOperations.SaveItem(profile,"music",new(new(Guid.NewGuid().ToString(),Path.GetFileNameWithoutExtension(full),1,full),"기본 그룹"));}
  ApplyProfile(profile);
 }

 void Refresh()
 {
  var totals=workflow.Totals();
  RefreshStatus(totals);RefreshQueues();if(historyTab?.IsSelected==true)RefreshHistory();
  if(runtime.DrainComplete&&!allowClose){allowClose=true;Dispatcher.BeginInvoke(()=>Close());}
 }
}
