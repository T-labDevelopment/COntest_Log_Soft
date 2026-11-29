using ContestLogger.Core;
using System.Text;

static class RuleSmoke
{
    static byte[] B(string s)=>Encoding.UTF8.GetBytes(s);
    static void Assert(bool ok,string msg){if(!ok)throw new Exception("Rules: "+msg);}
    static Qso Q(string call,string band,string mode,string nr,string utc="2026-11-01T00:00:00.0000000+00:00")=>new(Guid.NewGuid().ToString(),"R",utc,call,band,mode,"599",nr,"599","11M","JA1AAA","OP","");
    public static void Run(){
        var md=ContestRules.ReadMd("test",B("11? A 12? B %M 0 %PC 2 %PP 3"),false);
        var score=ContestRules.Score(md,[Q("JA1ABC","7","CW","11M"),Q("JA2ABC","7","CW","12P"),Q("JA3ABC","14","SSB","11H")]);
        Assert(score.Points==7&&score.Multis==3&&score.Score==21,"normal MD");
        var a=Q("JA1ABC","7","SSB","11M","2026-11-01T00:00:01.0000000+00:00");
        var d=ContestRules.Score(md,[Q("JA1ABC","7","CW","11M"),a]);Assert(d.Valid==1&&d.Dupes==1,"band dupe");
        var weighted=ContestRules.ReadMd("test",B("11? A 4 12? B 2 * * 1 % M 1 % K 1"),true);
        var w=ContestRules.Score(weighted,[Q("JA1ABC","7","CW","11M"),a,Q("JA2ABC","7","CW","99M")]);
        Assert(w.Valid==3&&w.Points==9&&w.Multis==1&&w.Score==18,"weighted MD");
        var cfg=ContestRules.ReadCfg("cfg",B("PT7\t1200;\nDAT\tm;\nJARL\tON;\nMODE\tOFF;"),B("11 A\n12 B"),"m.dat");
        var c=ContestRules.Score(cfg,[Q("JA1ABC","7","CW","11M"),Q("JA2ABC","14","CW","12M")]);
        Assert(c.Points==2&&c.Multis==1&&c.Score==2&&c.Review==1,"CFG DAT and unsupported band");
        var blocked=ContestRules.ReadCfg("cfg",B("CTY;\nPT7\t1111;"),null,null);Assert(!blocked.CanPreview,"unknown command");
        var amb=ContestRules.ReadMd("amb",B("11* A 110* B"),false);
        Assert(ContestRules.Score(amb,[Q("JA1ABC","7","CW","110M")]).Review==1,"ambiguous multi");
        var daily=ContestRules.ReadMd("daily",B("11? A %D 1"),false);
        var dd=ContestRules.Score(daily,[Q("JA1ABC","7","CW","11M","2026-11-01T14:59:00.0000000+00:00"),Q("JA1ABC","7","CW","11M","2026-11-01T15:00:00.0000000+00:00")]);
        Assert(dd.Valid==2&&dd.Multis==1,"JST day boundary");
        Console.WriteLine("PASS RuleSmoke");
    }
}
