using System.Security.Cryptography;

namespace DonationRoulette;

public record Donation(string Platform, string EventId, string Nickname, long Amount, string Unit, bool IsTest, string? DonorId = null, DateTimeOffset? OccurredAt = null, string EventIdSource = "platform", string? RawPayload = null, DateTimeOffset? ReceivedAt = null, string? ProfileAtReceipt = null)
{
    public string? PlatformEventId=>EventIdSource=="platform"?EventId:null;
}
public record Candidate(string Id, string Name, decimal Weight, string Reference, double Start = 0, double? End = null, double FadeIn = 0, double FadeOut = 0, double Volume = 1)
{
    public Candidate FullSong()=>this with{Start=0,End=null,FadeIn=0,FadeOut=0};
}
// Legacy appearance fields remain readable in existing snapshots/backups; rendering is fixed to concept 18.
public record Design(string Background = "transparent", string Color = "#d8b5fc", string Font = "Pretendard", int FontSize = 43, double SpinSeconds = 5, double ResultSeconds = 3, string? Sound = null, int NicknameLimit = 24, int ResultSize = 28, string ResultColor = "#000000", bool ShowCandidates = false);
public record Rule(string Id, int Version, string Name, bool Enabled, string Platform, string Unit, long Minimum, long Maximum, int Priority, string Kind, bool Random, string Group, Candidate[] Candidates, bool Roulette, bool ExcludePrevious = false, int RecentMusic = 0, Design? Design = null);
public record DrawResult(Candidate Winner, IReadOnlyDictionary<string, decimal> EffectiveWeights);

public static class TestDonations
{
    public static Donation Create(string platform,long amount,string nickname="테스트 후원")
    {
        var unit=platform switch{"soop"=>"별풍선","chzzk"=>"원",_=>throw new ArgumentException("SOOP 또는 치지직을 선택하세요")};
        if(amount<0)throw new ArgumentException("수량·금액은 0 이상의 정수로 입력하세요");
        return new(platform,"test:"+Guid.NewGuid(),string.IsNullOrWhiteSpace(nickname)?"테스트 후원":nickname,amount,unit,true,EventIdSource:"test-generated");
    }
}

public static class Rules
{
    public static Rule? Match(IEnumerable<Rule> rules, Donation donation) => rules
        .Where(r => r.Enabled && r.Platform == donation.Platform && r.Unit == donation.Unit && donation.Amount >= r.Minimum && donation.Amount <= r.Maximum)
        .OrderByDescending(r => r.Priority).ThenBy(r => r.Id, StringComparer.Ordinal).FirstOrDefault();

    public static void Validate(Rule rule)
    {
        ArgumentNullException.ThrowIfNull(rule);
        if (string.IsNullOrWhiteSpace(rule.Id)||string.IsNullOrWhiteSpace(rule.Name)||string.IsNullOrWhiteSpace(rule.Group) || rule.Version < 1 || rule.Minimum < 0 || rule.Maximum < rule.Minimum || rule.RecentMusic < 0)
            throw new ArgumentException("규칙 조건 오류");
        if((rule.Platform,rule.Unit) is not (("mock","test") or ("soop","별풍선") or ("chzzk","원") or ("manual","manual")))throw new ArgumentException("지원 플랫폼과 후원 단위가 일치하지 않습니다");
        if (rule.Kind is not ("music" or "outfit" or "roulette") || rule.Candidates==null||rule.Candidates.Any(c=>c==null)||rule.Candidates.Length == 0 || (!rule.Random && rule.Candidates.Length != 1))
            throw new ArgumentException("동작 종류 또는 후보 수 오류");
        if(rule.Kind=="roulette"&&!rule.Roulette)throw new ArgumentException("일반 룰렛은 결과 공개 화면을 사용해야 합니다");
        if (rule.Candidates.Select(c => c.Id).Distinct().Count() != rule.Candidates.Length) throw new ArgumentException("중복 후보 ID");
        var design=rule.Design ?? new();
        bool Color(string? value)=>value!=null&&System.Text.RegularExpressions.Regex.IsMatch(value,@"\A(?:#(?:[0-9a-fA-F]{3}|[0-9a-fA-F]{4}|[0-9a-fA-F]{6}|[0-9a-fA-F]{8})|[a-zA-Z]{1,20})\z");
        if(!Color(design.Background)||!Color(design.Color)||!Color(design.ResultColor)||string.IsNullOrWhiteSpace(design.Font)||design.Font.Length>100)throw new ArgumentException("색상은 HEX 또는 CSS 색상 이름, 글꼴은 100자 이내로 설정하세요");
        if(design.ResultSize<8||design.ResultSize>200)throw new ArgumentException("결과 글자 크기 오류");
        if(design.SpinSeconds<.5||design.SpinSeconds>120||design.ResultSeconds<0||design.ResultSeconds>120||!double.IsFinite(design.SpinSeconds)||!double.IsFinite(design.ResultSeconds)||design.NicknameLimit<1||design.NicknameLimit>100||design.FontSize<8||design.FontSize>200)throw new ArgumentException("룰렛 디자인 시간·크기 오류");
        foreach (var c in rule.Candidates)
            if (string.IsNullOrWhiteSpace(c.Id)||string.IsNullOrWhiteSpace(c.Name) || (rule.Kind!="roulette"&&string.IsNullOrWhiteSpace(c.Reference)) || c.Weight < 0 || !double.IsFinite(c.Start)||!double.IsFinite(c.FadeIn)||!double.IsFinite(c.FadeOut)||!double.IsFinite(c.Volume)||(c.End.HasValue&&!double.IsFinite(c.End.Value))||c.Start < 0 || c.End <= c.Start || c.FadeIn < 0 || c.FadeOut < 0 || c.Volume < 0 || c.Volume > 1 || (c.End.HasValue && c.FadeIn + c.FadeOut > c.End - c.Start))
                throw new ArgumentException("후보·재생 구간 설정 오류");
        try{_=rule.Candidates.Sum(c=>c.Weight);}catch(OverflowException e){throw new ArgumentException("가중치 합계가 너무 큽니다",e);}
    }

    public static DrawResult Draw(Rule rule, string? previous, IEnumerable<string> recentMusic, Func<double>? random = null)
    {
        Validate(rule);
        var excluded = rule.Kind == "music" ? recentMusic.Take(rule.RecentMusic).ToHashSet() : [];
        if (rule.ExcludePrevious && previous != null) excluded.Add(previous);
        var valid = rule.Candidates.Where(c => c.Weight > 0 && !excluded.Contains(c.Id)).ToArray();
        decimal total = valid.Sum(c => c.Weight);
        if (total <= 0) throw new InvalidOperationException("중복 제외 후 유효 후보가 없습니다. 설정을 확인하세요.");
        var sample = (random ?? (() => RandomNumberGenerator.GetInt32(int.MaxValue) / (double)int.MaxValue))();
        if (sample < 0 || sample >= 1 || double.IsNaN(sample)) throw new ArgumentOutOfRangeException(nameof(random));
        var point = (decimal)sample * total;
        var winner = valid[^1];
        foreach (var c in valid) { point -= c.Weight; if (point < 0) { winner = c; break; } }
        return new(winner, valid.ToDictionary(c => c.Id, c => c.Weight));
    }
}
