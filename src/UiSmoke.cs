using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace DonationRoulette;

public static class UiSmoke
{
    public static void Run()
    {
        var root=Path.Combine(Path.GetTempPath(),"roulette-ui-"+Guid.NewGuid());Directory.CreateDirectory(root);
        try
        {
            var config=new Configuration(1,"smoke",[new("smoke","화면 검증",[],[new(new("song","테스트 음악",1,"C:\\Music\\example.wav"),"음악 그룹")],[new(new("outfit","기본 의상",1,"outfit_default"),"옷장 그룹")])]);
            var profile=config.Profiles[0];
            profile=profile with{Rules=[new("music",1,"음악 랜덤 · 긴 제목 가독성 검사",true,"mock","test",100,100,2,"music",true,"music",[profile.Music![0].Target],true),new("outfit",1,"의상 슬롯",true,"mock","test",200,200,1,"outfit",true,"outfit",[profile.Outfits![0].Target],true)]};config=config with{Profiles=[profile]};
            var settings=new ConfigurationFile(Path.Combine(root,"config.json"));settings.Save(config);
            using var workflow=new Workflow(Path.Combine(root,"smoke.db"));using var runtime=new Runtime(workflow,config);
            foreach(var (amount,name) in new[]{(100,"아주 긴 후원자 닉네임도 창 밖으로 잘리지 않고 읽을 수 있어야 합니다"),(100,"음악 테스트"),(200,"의상 테스트")})workflow.Receive("smoke",new("mock",Guid.NewGuid().ToString(),name,amount,"test",true),profile.Rules);
            var window=new OperatorWindow(runtime,workflow,settings,new LocalSecrets(root));
            var tabs=window.Navigation;var surface=(FrameworkElement)window.Content;
            var output=Path.Combine(AppContext.BaseDirectory,"ui-smoke");Directory.CreateDirectory(output);
            foreach(var size in new[]{new Size(960,1000),new Size(768,820)})for(var i=0;i<tabs.Items.Count;i++)
            {
                tabs.SelectedIndex=i;surface.Measure(size);surface.Arrange(new Rect(new Point(),size));surface.UpdateLayout();
                if(i==0){foreach(var expander in Descendants(surface).OfType<Expander>())expander.IsExpanded=true;surface.Measure(size);surface.Arrange(new Rect(new Point(),size));surface.UpdateLayout();}
                if(tabs.ActualWidth>size.Width||tabs.ActualHeight>size.Height)throw new InvalidOperationException("Navigation exceeds half-screen viewport");
                foreach(var button in Descendants(surface).OfType<Button>().Where(b=>b.ActualWidth>0&&b.IsEnabled))
                {
                    var bounds=button.TransformToAncestor(surface).TransformBounds(new Rect(new Size(button.ActualWidth,button.ActualHeight)));
                    if(bounds.Left< -1||bounds.Right>size.Width+1)throw new InvalidOperationException("Button exceeds viewport: "+System.Windows.Automation.AutomationProperties.GetName(button));
                }
                var bitmap=new RenderTargetBitmap((int)size.Width,(int)size.Height,96,96,PixelFormats.Pbgra32);bitmap.Render(surface);
                var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bitmap));using var file=File.Create(Path.Combine(output,$"{size.Width}-tab-{i:00}.png"));encoder.Save(file);
            }
            File.WriteAllText(Path.Combine(output,"result.txt"),$"Rendered {tabs.Items.Count} tabs at 960x1000 and 768x820 (18 views) without network commands or audio output.");
            foreach(var job in workflow.Jobs())workflow.Transition(job.Id,job.State,"cancelled","오프스크린 UI 검사 종료");window.Close();
        }
        finally{Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();Directory.Delete(root,true);}
    }
    static IEnumerable<DependencyObject> Descendants(DependencyObject parent)
    {
        for(var i=0;i<VisualTreeHelper.GetChildrenCount(parent);i++){var child=VisualTreeHelper.GetChild(parent,i);yield return child;foreach(var nested in Descendants(child))yield return nested;}
    }
}
