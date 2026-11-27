using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using Microsoft.Win32;
namespace DonationRoulette;

public sealed class FormDialog:Window
{
 public readonly StackPanel Fields=new(){Margin=new Thickness(16)};
 readonly Dictionary<string,TextBox> text=new();
 public FormDialog(string title,Window owner){Owner=owner;Title=title;Width=Math.Min(680,owner.Width-32);Height=Math.Min(760,owner.Height-40);MinWidth=480;MinHeight=440;OperatorTheme.Apply(this);WindowStartupLocation=WindowStartupLocation.CenterOwner;Content=new ScrollViewer{Content=Fields,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};}
 public TextBox Text(string key,string label,object? value){Fields.Children.Add(new TextBlock{Text=label,Margin=new Thickness(0,10,0,3)});var box=new TextBox{Text=Convert.ToString(value,CultureInfo.InvariantCulture)??""};text[key]=box;Fields.Children.Add(box);return box;}
 public string Value(string key)=>text[key].Text.Trim();
 public double Number(string key)=>double.Parse(Value(key),CultureInfo.InvariantCulture);
 public long Integer(string key)=>long.Parse(Value(key),CultureInfo.InvariantCulture);
 public CheckBox Check(string label,bool value){var check=new CheckBox{Content=label,IsChecked=value,Margin=new Thickness(0,10,0,5)};Fields.Children.Add(check);return check;}
 public ComboBox Choice(string label,string[] options,int selected){Fields.Children.Add(new TextBlock{Text=label,Margin=new Thickness(0,10,0,3)});var combo=new ComboBox{ItemsSource=options,SelectedIndex=selected};Fields.Children.Add(combo);return combo;}
 public Button Action(string title,Action action){var button=OperatorTheme.MakeButton(title);button.Width=double.NaN;button.HorizontalAlignment=HorizontalAlignment.Stretch;button.Margin=new Thickness(0,10,0,4);button.Click+=(_,_)=>{try{action();}catch(Exception e){SilentNotice.Show(this,e.Message,"입력 확인");}};Fields.Children.Add(button);return button;}
}

public static class Editors
{
 public static LibraryItem? Item(Window owner,string kind,LibraryItem? item=null,string? path=null)
 {
  var old=item?.Target;var dialog=new FormDialog(kind=="music"?"음악 편집":"의상 명령 편집",owner);LibraryItem? result=null;
  dialog.Text("name","표시 이름",old?.Name??(path!=null?System.IO.Path.GetFileNameWithoutExtension(path):"새 의상"));
  dialog.Text("group","그룹 이름",item?.Group??"기본 그룹");
  var reference=dialog.Text("reference",kind=="music"?"음원 파일 경로":"명령 ID (Warudo Action과 일치)",old?.Reference??path??"outfit_default");
  if(kind=="music"){
   dialog.Action("음원 파일 선택",()=>{var picker=new OpenFileDialog{Filter="음원|*.mp3;*.wav"};if(picker.ShowDialog(dialog)==true)reference.Text=picker.FileName;});
   dialog.Fields.Children.Add(new TextBlock{Text="음악은 처음부터 파일 끝까지 전체 재생합니다.",Margin=new Thickness(8)});
   dialog.Text("volume","곡 볼륨 (0~1)",old?.Volume??1);
  }
  dialog.Action("검증 후 저장",()=>{
   var target=new Candidate(old?.Id??Guid.NewGuid().ToString(),dialog.Value("name"),old?.Weight??1,dialog.Value("reference"),Volume:kind=="music"?dialog.Number("volume"):1);
   Rules.Validate(new("validation",1,"검증",false,"mock","test",0,0,0,kind,false,dialog.Value("group"),[target],false));
   result=new(target,dialog.Value("group"));dialog.DialogResult=true;
  });dialog.ShowDialog();return result;
 }
 public sealed class WeightedRow
 {
  public Candidate Target {get;set;}=null!;
  public string Name=>Target.Name;
  public string Reference=>Target.Reference;
  public decimal Weight {get;set;}
 }
 public static Rule? Rule(Window owner,Profile profile,Rule? old=null)
 {
  var dialog=new FormDialog("후원 규칙 · 룰렛 편집",owner);Rule? result=null;
  dialog.Text("name","규칙 이름",old?.Name??"새 규칙");var enabled=dialog.Check("활성화",old?.Enabled??false);
  var platform=dialog.Choice("플랫폼 및 실제 수신 단위",["치지직 (원)","SOOP (별풍선)","Mock (test)"],old?.Platform=="chzzk"?0:old?.Platform=="soop"?1:2);
  var condition=dialog.Choice("후원 조건",["정확히 일치","범위 일치 (양 끝 포함)"],old==null||old.Minimum==old.Maximum?0:1);
  dialog.Text("min","수량 또는 금액 / 범위 최솟값",old?.Minimum??100);dialog.Text("max","범위 최댓값",old?.Maximum??100);
  dialog.Text("priority","우선순위 (큰 수부터 적용)",old?.Priority??(profile.Rules.Select(r=>r.Priority).DefaultIfEmpty(0).Max()+1));
  var kind=dialog.Choice("동작 종류",["음악","의상","일반 룰렛 (결과만 표시)"],old?.Kind=="roulette"?2:old?.Kind=="outfit"?1:0);
  string Kind()=>kind.SelectedIndex switch{0=>"music",1=>"outfit",_=>"roulette"};
  var selection=dialog.Choice("선택 방식",["지정","랜덤"],old?.Random==true?1:0);var roulette=dialog.Check("결과 공개 화면 사용 (지정곡 후원은 항상 슬롯 연출)",old?.Roulette??true);
  var group=dialog.Text("group","후보 그룹 / 이력 구분 이름",old?.Group??"기본 그룹");
  var previous=dialog.Check("해당 그룹 직전 랜덤 결과 제외",old?.ExcludePrevious??false);dialog.Text("recent","실제 시작된 최근 음악 N곡 제외",old?.RecentMusic??0);
  var rows=new System.Collections.ObjectModel.ObservableCollection<WeightedRow>((old?.Candidates??[]).Select(c=>new WeightedRow{Target=c,Weight=c.Weight}));
  var grid=new DataGrid{ItemsSource=rows,AutoGenerateColumns=false,CanUserAddRows=false,Height=200,Margin=new Thickness(0,10,0,0),SelectionMode=DataGridSelectionMode.Single};
  grid.Columns.Add(new DataGridTextColumn{Header="후보",Binding=new Binding("Name"),IsReadOnly=true});grid.Columns.Add(new DataGridTextColumn{Header="파일 / 명령",Binding=new Binding("Reference"),IsReadOnly=true});grid.Columns.Add(new DataGridTextColumn{Header="상대 가중치",Binding=new Binding("Weight")});dialog.Fields.Children.Add(grid);
  var library=new ComboBox{DisplayMemberPath="Target.Name",Margin=new Thickness(0,8,0,0)};dialog.Fields.Children.Add(library);
  void Library(){var items=(Kind()=="music"?profile.Music:Kind()=="outfit"?profile.Outfits:[])??[];if(items.Length==0)items=profile.Rules.Where(r=>r.Kind==Kind()).SelectMany(r=>r.Candidates.Select(c=>new LibraryItem(c,r.Group))).DistinctBy(i=>i.Target.Id).ToArray();library.ItemsSource=items;library.SelectedIndex=items.Length>0?0:-1;}
  Library();kind.SelectionChanged+=(_,_)=>{rows.Clear();Library();if(Kind()=="roulette"){selection.SelectedIndex=1;roulette.IsChecked=true;}};
  var itemName=dialog.Text("rouletteItem","일반 룰렛 항목 이름","");
  dialog.Action("일반 룰렛 항목 추가",()=>{
   if(Kind()!="roulette")throw new InvalidOperationException("동작 종류에서 일반 룰렛을 선택하세요");
   var name=itemName.Text.Trim();if(name.Length==0)throw new ArgumentException("항목 이름을 입력하세요");
   rows.Add(new(){Target=new(Guid.NewGuid().ToString(),name,1,""),Weight=1});itemName.Clear();
  });
  dialog.Action("선택 항목 이름 변경",()=>{
   if(Kind()!="roulette"||grid.SelectedItem is not WeightedRow row)throw new InvalidOperationException("일반 룰렛 항목을 선택하세요");
   var name=itemName.Text.Trim();if(name.Length==0)throw new ArgumentException("새 항목 이름을 입력하세요");
   row.Target=row.Target with{Name=name};grid.Items.Refresh();
  });
  dialog.Action("선택 라이브러리 항목 추가",()=>{if(library.SelectedItem is LibraryItem item&&!rows.Any(r=>r.Target.Id==item.Target.Id))rows.Add(new(){Target=item.Target,Weight=1});});
  dialog.Action("선택 그룹 전체 추가",()=>{if(library.SelectedItem is LibraryItem selected){group.Text=selected.Group;foreach(var item in library.Items.Cast<LibraryItem>().Where(i=>i.Group==selected.Group))if(!rows.Any(r=>r.Target.Id==item.Target.Id))rows.Add(new(){Target=item.Target,Weight=1});}});
  dialog.Action("선택 후보 제거",()=>{if(grid.SelectedItem is WeightedRow row)rows.Remove(row);});
  dialog.Action("현재 가중치 확률 확인 (중복 제외 적용 전)",()=>{
   if(!grid.CommitEdit(DataGridEditingUnit.Cell,true)||!grid.CommitEdit(DataGridEditingUnit.Row,true))throw new ArgumentException("가중치 입력 오류");
   if(rows.Any(r=>r.Weight<0))throw new ArgumentException("가중치는 0 이상이어야 합니다");var sum=rows.Sum(r=>r.Weight);
   SilentNotice.Show(dialog,sum<=0?"유효 가중치 합계 0: 추첨 보류":string.Join(Environment.NewLine,rows.Select(r=>$"{r.Name}: {r.Weight/sum:P2}"))+"\n실제 추첨 시 중복 제외 후 확률을 다시 계산합니다.");
  });
  var design=old?.Design??new();dialog.Fields.Children.Add(new TextBlock{Text="룰렛 디자인: 18번 프리즘 홀로 (고정)",Margin=new Thickness(0,16,0,8),FontWeight=FontWeights.SemiBold});dialog.Text("spin","회전 시간 (초)",design.SpinSeconds);dialog.Text("result","결과 표시 시간 (초)",design.ResultSeconds);dialog.Text("nickname","닉네임 최대 글자 수",design.NicknameLimit);var sound=dialog.Text("sound","룰렛 효과음 파일 (선택)",design.Sound);
  dialog.Action("효과음 파일 선택",()=>{var picker=new OpenFileDialog{Filter="음원|*.mp3;*.wav"};if(picker.ShowDialog(dialog)==true)sound.Text=picker.FileName;});
  dialog.Action("검증 후 저장",()=>{
   if(!grid.CommitEdit(DataGridEditingUnit.Cell,true)||!grid.CommitEdit(DataGridEditingUnit.Row,true))throw new ArgumentException("가중치 입력 오류");
   var (p,u)=platform.SelectedIndex switch{0=>("chzzk","원"),1=>("soop","별풍선"),_=>("mock","test")};
   var candidate= new Rule(old?.Id??Guid.NewGuid().ToString(),old?.Version??1,dialog.Value("name"),enabled.IsChecked==true,p,u,dialog.Integer("min"),condition.SelectedIndex==0?dialog.Integer("min"):dialog.Integer("max"),checked((int)dialog.Integer("priority")),Kind(),selection.SelectedIndex==1,dialog.Value("group"),rows.Select(r=>r.Target with{Weight=r.Weight}).ToArray(),Kind()=="roulette"||roulette.IsChecked==true,previous.IsChecked==true,checked((int)dialog.Integer("recent")),new(SpinSeconds:dialog.Number("spin"),ResultSeconds:dialog.Number("result"),Sound:string.IsNullOrWhiteSpace(sound.Text)?null:sound.Text.Trim(),NicknameLimit:checked((int)dialog.Integer("nickname"))));
   Rules.Validate(candidate);result=candidate;dialog.DialogResult=true;
  });dialog.ShowDialog();return result;
 }
}
