using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace ContestLogger.Core;

public sealed record MultiRule(string Pattern,string Name,int? Points);
public sealed record ScoreLine(string Call,string Band,string Mode,string Nr,string Multi,int Points,string State);
public sealed record ScoreResult(long Points,int Multis,long Score,int Valid,int Dupes,int Review,List<ScoreLine> Lines);
public sealed class ContestRule
{
    public string Name {get;set;}="";
    public string Hash {get;set;}="";
    public bool SeparateMode {get;set;}
    public bool ExplicitPointsOnly {get;set;}
    public bool PhoneGroup {get;set;}=true;
    public bool Daily {get;set;}
    public bool MultiOnce {get;set;}
    public bool NoMulti {get;set;}
    public bool AllowUnlisted {get;set;}
    public bool UnknownAsMulti {get;set;}
    public bool StripLetter {get;set;}
    public int Cut {get;set;}
    public int Tail {get;set;}
    public int Factor {get;set;}=1;
    public int DefaultPoints {get;set;}=1;
    public int? UnlistedPoints {get;set;}
    public List<MultiRule> Multis {get;}=[];
    public Dictionary<string,int> Points {get;}=new(StringComparer.Ordinal);
    public Dictionary<string,int> Special {get;}=new(StringComparer.Ordinal);
    public List<string> Warnings {get;}=[];
    public bool CanPreview=>Warnings.Count==0;
    public string ModeKey(string mode)=>PhoneGroup&&(mode is "SSB" or "FM" or "AM")?"PHONE":mode;
    public string DupeKey(Qso q)=>q.Call.ToUpperInvariant()+"|"+q.Band+"|"+(SeparateMode?ModeKey(q.Mode):"")+"|"+(Daily?DateTimeOffset.Parse(q.Utc,CultureInfo.InvariantCulture).ToOffset(TimeSpan.FromHours(9)).ToString("yyyy-MM-dd",CultureInfo.InvariantCulture):"");
    public int? BasePoints(Qso q)=>Points.TryGetValue(q.Band+"|"+q.Mode,out var p)?p:DefaultPoints;
}
public static class ContestRules
{
    static readonly string[] Phone=["CW","SSB","FM","AM"];
    static readonly Dictionary<string,string> CfgBands=new(){{"1.9","1.8"},{"3.5","3.5"},{"7","7"},{"10","10"},{"14","14"},{"18","18"},{"21","21"},{"24","24"},{"28","28"},{"50","50"},{"144","144"},{"430","430"},{"120","1200"},{"240","2400"},{"560","5600"},{"10G","10000"}};
    static readonly Dictionary<string,string> MdBands=CfgBands.ToDictionary(x=>x.Key switch {"1.9"=>"1R9M","3.5"=>"3R5M","120"=>"1200M","240"=>"2400M","560"=>"5600M","10G"=>"10G",_=>x.Key+"M"},x=>x.Value);
    public static string Decode(byte[] data)
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        if(data.AsSpan().StartsWith(new byte[]{0xFF,0xFE}))return new UnicodeEncoding(false,true,true).GetString(data,2,data.Length-2);
        if(data.AsSpan().StartsWith(new byte[]{0xFE,0xFF}))return new UnicodeEncoding(true,true,true).GetString(data,2,data.Length-2);
        try{return new UTF8Encoding(false,true).GetString(data).TrimStart('\uFEFF');}
        catch(DecoderFallbackException){return Encoding.GetEncoding(932,EncoderFallback.ExceptionFallback,DecoderFallback.ExceptionFallback).GetString(data);}
    }
    static string Fingerprint(params byte[][] parts)
    {
        using var h=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        foreach(var p in parts){h.AppendData(Encoding.ASCII.GetBytes(p.Length.ToString(CultureInfo.InvariantCulture)+":"));h.AppendData(p);}
        return Convert.ToHexString(h.GetHashAndReset());
    }
    static int Num(string s)=>int.TryParse(s,NumberStyles.None,CultureInfo.InvariantCulture,out int n)&&n<=100000? n:throw new FormatException("Invalid numeric parameter: "+s);
    static bool On(string s)=>s=="ON"?true:s=="OFF"?false:throw new FormatException("Expected ON/OFF: "+s);
    static void Add(ContestRule r,string key,string name,int? points)
    {
        key=key.ToUpperInvariant();
        if(!Regex.IsMatch(key,@"^[A-Z0-9]+(?:\?+|\*|%)?$",RegexOptions.CultureInvariant))throw new FormatException("Unsupported multi pattern: "+key);
        if(r.Multis.Any(m=>m.Pattern==key))throw new FormatException("Duplicate multi definition: "+key);
        r.Multis.Add(new(key,name,points));
    }
    static void SetMdPoint(ContestRule r,string selector,int pts)
    {
        var suffix=selector.EndsWith("C")||selector.EndsWith("P")?selector[^1..]:"";
        var band=suffix==""?selector:selector[..^1];
        if(band!=""&&!MdBands.ContainsKey(band))throw new FormatException("Unsupported band: "+band);
        foreach(var b in band==""?LogStore.Bands:new[]{MdBands[band]})
        foreach(var m in Phone.Where(x=>suffix==""||(suffix=="C"?x=="CW":x!="CW")))r.Points[b+"|"+m]=pts;
    }
    static void MdSetting(ContestRule r,string k,int n,bool weighted)
    {
        switch(k){
            case "M": if(n>1)throw new FormatException("M must be 0 or 1");r.SeparateMode=n==1;break;
            case "D": if(n>1)throw new FormatException("D must be 0 or 1");r.Daily=n==1;break;
            case "K": r.Factor=checked(n+1);break;
            default: if(!weighted&&k.StartsWith("P"))SetMdPoint(r,k[1..],n);else throw new FormatException("Unsupported MD setting: "+k);break;
        }
    }
    public static ContestRule ReadMd(string name,byte[] data,bool weighted)
    {
        var r=new ContestRule{Name=name,Hash=Fingerprint(data)};
        var t=Decode(data).Split(new[]{' ','\t','\r','\n'},StringSplitOptions.RemoveEmptyEntries);
        int width=weighted?3:2;
        if(t.Length==0||t.Length%width!=0)throw new FormatException("MD token count; confirm ordinary/weighted format and heading syntax.");
        bool settings=false;
        for(int i=0;i<t.Length;i+=width){
            var key=t[i].ToUpperInvariant();var value=t[i+1];int? p=weighted?Num(t[i+2]):null;
            if(key=="|" ){continue;}
            if(weighted&&key=="%"){settings=true;MdSetting(r,value.ToUpperInvariant(),p!.Value,true);continue;}
            if(!weighted&&key.StartsWith("%")){settings=true;MdSetting(r,key[1..],Num(value),false);continue;}
            if(settings)throw new FormatException("Multi entries after settings");
            if(key=="*"&&value=="*"){r.AllowUnlisted=true;r.UnlistedPoints=p;continue;}
            if(weighted&&key=="$"){if(!r.Special.TryAdd(value.ToUpperInvariant(),p!.Value))throw new FormatException("Duplicate special call");continue;}
            Add(r,key,value,p);
        }
        if(r.Multis.Count==0&&!r.AllowUnlisted)throw new FormatException("No multipliers");
        return r;
    }
    public static ContestRule ReadCfg(string name,byte[] cfg,byte[]? dat,string? datName)
    {
        var r=new ContestRule{Name=name,Hash=dat is null?Fingerprint(cfg):Fingerprint(cfg,dat),ExplicitPointsOnly=true};
        var seen=new HashSet<string>();bool named=false;
        foreach(var raw in Decode(cfg).Split('\n')){
            string line=raw.Split(';')[0].Trim();if(line.Length==0)continue;
            var s=Regex.Split(line,@"\s+",RegexOptions.None,TimeSpan.FromSeconds(1));
            var k=s[0].ToUpperInvariant();var v=s.Length==2?s[1].ToUpperInvariant():"";
            if(!seen.Add(k))throw new FormatException("Repeated CFG command: "+k);
            if(k=="DAT"){
                named=true;
                var file=Path.GetFileNameWithoutExtension(v);
                if(s.Length!=2||dat is null||!string.Equals(file,Path.GetFileNameWithoutExtension(datName),StringComparison.OrdinalIgnoreCase))throw new FormatException("Select the DAT file named by CFG: "+v);
                continue;
            }
            if(s.Length==2){
                switch(k){
                    case "DEFAULTPT":r.DefaultPoints=Num(v);continue;
                    case "MODE":r.SeparateMode=On(v);continue;
                    case "ALLPHONE":r.PhoneGroup=On(v);continue;
                    case "COUNTMULTIONCE":r.MultiOnce=On(v);continue;
                    case "NOMULTI":r.NoMulti=On(v);continue;
                    case "UNDEFMULTI":r.UnknownAsMulti=On(v);continue;
                    case "UNLISTEDMULTI":r.AllowUnlisted=On(v);continue;
                    case "CUT":r.Cut=Num(v);continue;
                    case "TAIL":r.Tail=Num(v);continue;
                    case "JARL":case "CUTTAILABT":r.StripLetter=On(v);continue;
                    case "SERIAL":case "PXMULTI":case "USEPERIOD":case "COUNTHIGH":case "NRNUMCOMPARE":case "ALLOWDXNONR":case "WARC":if(v=="OFF")continue;break;
                }
                var m=Regex.Match(k,@"^(EXPT|XPT|PT)(.+)$");
                if(m.Success&&CfgBands.TryGetValue(m.Groups[2].Value,out var band)){
                    string[] modes=m.Groups[1].Value=="EXPT"?["CW","SSB","FM","AM","RTTY","FT4","FT8","DV","DIGITAL"]:["SSB","CW","FM","AM"];
                    var vals=m.Groups[1].Value=="EXPT"?v.Split(','):m.Groups[1].Value=="XPT"&&v.Length==8?Enumerable.Range(0,4).Select(i=>v.Substring(2*i,2)).ToArray():m.Groups[1].Value=="PT"&&v.Length==4?v.Select(c=>c.ToString()).ToArray():[];
                    if(vals.Length!=modes.Length)throw new FormatException("Invalid point table "+k);
                    for(int i=0;i<modes.Length;i++)if(!r.Points.TryAdd(band+"|"+modes[i],Num(vals[i])))throw new FormatException("Overlapping point tables");
                    continue;
                }
            }
            r.Warnings.Add("Unsupported/unconfirmed CFG command: "+k);
        }
        if(r.Cut>0&&r.Tail>0)r.Warnings.Add("Combined CUT/TAIL not verified");
        if(r.StripLetter&&r.Cut>0)r.Warnings.Add("Combined JARL/CUT not verified");
        if(dat is not null){
            if(!named)throw new FormatException("CFG has no DAT directive");
            foreach(var raw in Decode(dat).Split('\n')){
                var l=raw.Trim();if(l.Length==0)continue;
                var a=Regex.Split(l,@"\s+",RegexOptions.None,TimeSpan.FromSeconds(1));
                if(a.Length!=2||!Regex.IsMatch(a[0],@"^[A-Za-z0-9]+$"))throw new FormatException("Unsupported DAT row: "+l);
                Add(r,a[0],a[1],null);
            }
        }
        if(r.Multis.Count==0&&!r.NoMulti&&!r.UnknownAsMulti)r.Warnings.Add("No multiplier definitions");
        // A score table and explicit user confirmation are required; band eligibility/period/category are not inferred.
        if(r.Points.Count==0)r.Warnings.Add("No explicit band/mode point table");
        return r;
    }
    static string NormalizeNr(ContestRule r,string nr)
    {
        nr=nr.Trim().ToUpperInvariant();
        if(r.Cut>0)nr=nr.Length>=r.Cut?nr[..^r.Cut]:"";
        if(r.Tail>0)nr=nr.Length>=r.Tail?nr[^r.Tail..]:"";
        if(r.StripLetter&&nr.Length>0&&nr[^1] is >= 'A' and <= 'Z')nr=nr[..^1];
        return nr;
    }
    static string PatternRegex(string p)=>"^"+Regex.Escape(p).Replace(@"\?",".").Replace(@"\*",".*").Replace("%","[A-Z]*")+"$";
    public static ScoreResult Score(ContestRule r,IEnumerable<Qso> input)
    {
        if(!r.CanPreview)throw new InvalidOperationException("Unresolved rule commands; scoring blocked.");
        var seen=new HashSet<string>();var multis=new HashSet<string>();List<ScoreLine> lines=[];
        long points=0;int valid=0,dupes=0,review=0;
        var rows=input.Where(x=>!x.Deleted).OrderBy(x=>x.Utc,StringComparer.Ordinal).ThenBy(x=>x.Id,StringComparer.Ordinal).ToList();
        if(rows.Select(x=>x.Session).Distinct().Count()>1)throw new ArgumentException("Mixed sessions");
        foreach(var q in rows){
            var nr=NormalizeNr(r,q.RxNr);
            MultiRule[] matches=r.NoMulti?[]:r.Multis.Where(m=>Regex.IsMatch(nr,PatternRegex(m.Pattern),RegexOptions.CultureInvariant,TimeSpan.FromSeconds(1))).ToArray();
            int p=0;string multi="",state;
            if(q.Mode is not ("CW" or "SSB" or "FM" or "AM") && !r.Points.ContainsKey(q.Band+"|"+q.Mode)){state="要確認: mode";review++;}
            else if(r.ExplicitPointsOnly&&!r.Points.ContainsKey(q.Band+"|"+q.Mode)){state="要確認: no point table";review++;}
            else if(matches.Length>1){state="要確認: ambiguous multi";review++;}
            else if(!r.NoMulti&&matches.Length==0&&!r.AllowUnlisted&&!r.UnknownAsMulti){state="要確認: unknown multi";review++;}
            else if(!seen.Add(r.DupeKey(q))){state="DUPE";dupes++;}
            else{
                p=r.Special.TryGetValue(q.Call,out var sp)?sp:matches.Length==1?matches[0].Points??r.BasePoints(q)!.Value:r.UnlistedPoints??r.BasePoints(q)!.Value;
                if(!r.NoMulti)multi=matches.Length==1?matches[0].Pattern.TrimEnd('?','*','%'):r.UnknownAsMulti?nr:"";
                if(multi.Length>0)multis.Add((r.MultiOnce?"":q.Band+"|")+multi);
                points=checked(points+p);valid++;state="OK";
            }
            lines.Add(new(q.Call,q.Band,q.Mode,q.RxNr,multi,p,state));
        }
        return new(points,multis.Count,checked(points*(r.NoMulti?1:multis.Count)*r.Factor),valid,dupes,review,lines);
    }
}
