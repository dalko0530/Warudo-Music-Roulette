using System.IO;
using System.Text.Json;

namespace DonationRoulette;

public record LibraryItem(Candidate Target,string Group);
public record Profile(string Id,string Name,Rule[] Rules,LibraryItem[]? Music = null,LibraryItem[]? Outfits = null);
public record Configuration(int FormatVersion,string ActiveProfile,Profile[] Profiles,string? MusicDevice = null,string? EffectDevice = null,float MusicVolume = .7f,float EffectVolume = .5f,int Port = 18765,int QueueWarning = 20);
public sealed class ConfigurationFile(string path)
{
    public static readonly JsonSerializerOptions Json=new(){WriteIndented=true,PropertyNameCaseInsensitive=true};
    public Configuration Load()
    {
        if(!File.Exists(path))return new(1,"default",[new("default","기본 방송",[])]);
        return ResolvePaths(Parse(File.ReadAllText(path)),Path.GetDirectoryName(Path.GetFullPath(path))!);
    }
    public static Configuration Parse(string json)
    {
        Configuration config;
        try{config=JsonSerializer.Deserialize<Configuration>(json,Json) ?? throw new ArgumentException("설정 파일이 비어 있습니다");}catch(JsonException e){throw new ArgumentException("올바른 설정 JSON이 아닙니다",e);}
        if(config.FormatVersion!=1||config.Port<1024||config.Port>65535||config.QueueWarning<1||config.Profiles==null||config.Profiles.Length==0||config.Profiles.Any(p=>p==null||p.Rules==null||p.Rules.Any(r=>r==null))||config.Profiles.Select(p=>p.Id).Distinct().Count()!=config.Profiles.Length||!config.Profiles.Any(p=>p.Id==config.ActiveProfile)||!float.IsFinite(config.MusicVolume)||!float.IsFinite(config.EffectVolume)||config.MusicVolume<0||config.MusicVolume>1||config.EffectVolume<0||config.EffectVolume>1)throw new ArgumentException("설정 형식·버전·프로필·볼륨 오류");
        foreach(var profile in config.Profiles)
        {
            if(string.IsNullOrWhiteSpace(profile.Id)||string.IsNullOrWhiteSpace(profile.Name)||profile.Rules.Select(r=>r.Id).Distinct().Count()!=profile.Rules.Length||profile.Rules.Select(r=>r.Priority).Distinct().Count()!=profile.Rules.Length)throw new ArgumentException("프로필 ID·이름·규칙 ID·우선순위 오류");
            foreach(var rule in profile.Rules)Rules.Validate(rule);
            foreach(var (kind,items) in new[]{("music",profile.Music??[]),("outfit",profile.Outfits??[])})
            {
                if(items.Any(i=>i==null||i.Target==null)||items.Select(i=>i.Target.Id).Distinct().Count()!=items.Length)throw new ArgumentException("라이브러리 ID 중복 또는 빈 항목");
                foreach(var item in items)Rules.Validate(new("validation",1,"검증",false,"mock","test",0,0,0,kind,false,item.Group,[item.Target],false));
            }
        }
        return config with{Profiles=config.Profiles.Select(p=>p with{
            Music=p.Music??p.Rules.Where(r=>r.Kind=="music").SelectMany(r=>r.Candidates.Select(c=>new LibraryItem(c,r.Group))).DistinctBy(i=>i.Target.Id).ToArray(),
            Outfits=p.Outfits??p.Rules.Where(r=>r.Kind=="outfit").SelectMany(r=>r.Candidates.Select(c=>new LibraryItem(c,r.Group))).DistinctBy(i=>i.Target.Id).ToArray()
        }).ToArray()};
    }
    public void Save(Configuration config)
    {
        var json=JsonSerializer.Serialize(config,Json);Parse(json);
        var temporary=path+".tmp";
        using(var stream=new FileStream(temporary,FileMode.Create,FileAccess.Write,FileShare.None)){var bytes=System.Text.Encoding.UTF8.GetBytes(json);stream.Write(bytes);stream.Flush(true);}
        File.Move(temporary,path,true);
    }
    public static Configuration ResolvePaths(Configuration config,string directory)
    {
        directory=Path.GetFullPath(directory);
        string FileReference(string value)=>Path.IsPathFullyQualified(value)?value:Path.GetFullPath(value,directory);
        Candidate Music(Candidate value)=>value with{Reference=FileReference(value.Reference)};
        return config with{Profiles=config.Profiles.Select(p=>p with{
            Music=p.Music?.Select(i=>i with{Target=Music(i.Target)}).ToArray(),
            Rules=p.Rules.Select(r=>r with{
                Candidates=r.Kind=="music"?r.Candidates.Select(Music).ToArray():r.Candidates,
                Design=r.Design is Design d&&!string.IsNullOrWhiteSpace(d.Sound)?d with{Sound=FileReference(d.Sound)}:r.Design
            }).ToArray()
        }).ToArray()};
    }
}

public static class ProfileOperations
{
    public static Profile ReplaceMusicCandidates(Profile profile,string ruleId,Candidate[] songs)
    {
        var rule=profile.Rules.Single(r=>r.Id==ruleId);
        if(rule.Kind!="music"||songs.Length==0)throw new ArgumentException("음악 규칙과 한 곡 이상의 음원이 필요합니다");
        var replacement=rule with{Candidates=songs,Version=rule.Version+1};
        Rules.Validate(replacement);
        var items=(profile.Music??[]).Where(i=>!songs.Any(s=>s.Id==i.Target.Id)).Concat(songs.Select(s=>new LibraryItem(s,rule.Group))).ToArray();
        return profile with{Music=items,Rules=profile.Rules.Select(r=>r.Id==ruleId?replacement:r).ToArray()};
    }
    public static Profile SaveRule(Profile profile,Rule rule)
    {
        var old=profile.Rules.FirstOrDefault(r=>r.Id==rule.Id);
        rule=rule with{Version=old==null?1:old.Version+1};Rules.Validate(rule);
        var ordered=profile.Rules.Where(r=>r.Id!=rule.Id).Append(rule).OrderByDescending(r=>r.Priority).ThenBy(r=>r.Id).ToArray();
        return profile with{Rules=ordered.Select((r,i)=>r with{Priority=ordered.Length-i,Version=r.Id!=rule.Id&&r.Priority!=ordered.Length-i?r.Version+1:r.Version}).ToArray()};
    }
    public static Profile SaveItem(Profile profile,string kind,LibraryItem item)
    {
        var items=(kind=="music"?profile.Music:profile.Outfits)??[];
        var updated=items.Where(x=>x.Target.Id!=item.Target.Id).Append(item).ToArray();
        // Only future admissions see edits. Persisted jobs hold their own serialized snapshot.
        var rules=profile.Rules.Select(r=>r.Kind==kind&&r.Candidates.Any(c=>c.Id==item.Target.Id)?r with{Version=r.Version+1,Candidates=r.Candidates.Select(c=>c.Id==item.Target.Id?item.Target with{Weight=c.Weight}:c).ToArray()}:r).ToArray();
        return kind=="music"?profile with{Music=updated,Rules=rules}:profile with{Outfits=updated,Rules=rules};
    }
}
