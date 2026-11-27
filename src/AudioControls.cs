using System.Windows;
using System.Windows.Controls;

namespace DonationRoulette;

public sealed partial class OperatorWindow
{
    readonly Dictionary<bool,ComboBox> audioCombos=new();
    readonly Dictionary<bool,Slider> audioVolumes=new();
    readonly Dictionary<bool,TextBlock> audioStatuses=new();
    bool updatingAudio;
    void Device(Panel panel,string label,bool music)
    {
        panel.Children.Add(new TextBlock{Text=label+" (장치 변경은 다음 재생부터)",Margin=new Thickness(0,10,0,0)});
        var combo=new ComboBox{DisplayMemberPath="Name",SelectedValuePath="Id"};audioCombos[music]=combo;panel.Children.Add(combo);
        var volume=new Slider{Minimum=0,Maximum=1,Margin=new Thickness(4)};audioVolumes[music]=volume;panel.Children.Add(volume);
        var status=new TextBlock{TextWrapping=TextWrapping.Wrap};audioStatuses[music]=status;panel.Children.Add(status);
        Button(panel,label+" 갱신",()=>RefreshAudio(true));
        combo.SelectionChanged+=(_,_)=>{
            if(updatingAudio||combo.SelectedItem is not AudioDevice device)return;
            var config=music?runtime.Config with{MusicDevice=device.Id}:runtime.Config with{EffectDevice=device.Id};
            try{runtime.ApplyConfiguration(config,settings.Save);UpdateEditor();}catch(Exception e){SilentNotice.Show(this,e.Message,"출력 설정 저장 오류");}RefreshAudio(false);
        };
        volume.ValueChanged+=(_,_)=>{
            if(updatingAudio)return;
            runtime.Config=music?runtime.Config with{MusicVolume=(float)volume.Value}:runtime.Config with{EffectVolume=(float)volume.Value};
            if(music)runtime.Music.Volume=(float)volume.Value;else runtime.Effects.Volume=(float)volume.Value;
            RefreshAudio(false);
        };
        void Persist(){if(updatingAudio)return;try{settings.Save(runtime.Config);UpdateEditor();}catch(Exception e){SilentNotice.Show(this,e.Message,"출력 설정 저장 오류");}}
        volume.LostMouseCapture+=(_,_)=>Persist();volume.LostKeyboardFocus+=(_,_)=>Persist();
        RefreshAudio(true);
    }
    void RefreshAudio(bool enumerate)
    {
        updatingAudio=true;
        try
        {
            AudioDevice[]? devices=null;
            try{if(enumerate)devices=AudioEngine.Devices();}catch(Exception e){foreach(var status in audioStatuses.Values)status.Text="장치 열거 오류: "+e.Message;return;}
            foreach(var (music,combo) in audioCombos)
            {
                if(devices!=null)combo.ItemsSource=devices;
                combo.SelectedValue=music?runtime.Config.MusicDevice:runtime.Config.EffectDevice;
                audioVolumes[music].Value=music?runtime.Config.MusicVolume:runtime.Config.EffectVolume;
                audioStatuses[music].Text=(combo.SelectedItem is AudioDevice device?"선택: "+device.Name:"장치를 선택하거나 목록을 갱신하세요")+$"  ·  볼륨 {audioVolumes[music].Value:P0}";
            }
        }
        finally{updatingAudio=false;}
    }
}
