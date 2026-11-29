using Microsoft.Data.Sqlite;
using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
namespace ContestLogger.Core;

public sealed record Qso(string Id,string Session,string Utc,string Call,string Band,string Mode,string RxRst,string RxNr,string TxRst,string TxNr,string OwnCall,string Operator,string Note,bool Deleted=false)
{
    public string LocalTime => DateTimeOffset.Parse(Utc,CultureInfo.InvariantCulture).ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss");
}

public sealed class LogStore
{
    readonly string cs;
    readonly string path;
    public static readonly string[] Bands=["1.8","3.5","7","10","14","18","21","24","28","50","144","430","1200","2400","5600","10000"];
    public static readonly string[] Modes=["CW","SSB","FM","AM","RTTY","DIGITAL"];
    public LogStore(string filename)
    {
        path=Path.GetFullPath(filename);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        cs=new SqliteConnectionStringBuilder{DataSource=path,Pooling=false,DefaultTimeout=5}.ToString();
        using var c=Open();using var cmd=c.CreateCommand();
        cmd.CommandText="""
          PRAGMA journal_mode=WAL;
          CREATE TABLE IF NOT EXISTS qso(id TEXT PRIMARY KEY, session TEXT NOT NULL, utc TEXT NOT NULL, call TEXT NOT NULL, band TEXT NOT NULL, mode TEXT NOT NULL, deleted INTEGER NOT NULL, body TEXT NOT NULL);
          CREATE INDEX IF NOT EXISTS qso_index ON qso(session,deleted,utc);
          CREATE TABLE IF NOT EXISTS history(event_id TEXT PRIMARY KEY,qso_id TEXT NOT NULL,action TEXT NOT NULL,utc TEXT NOT NULL,before_json TEXT,after_json TEXT NOT NULL);
          """;
        cmd.ExecuteNonQuery();
    }
    SqliteConnection Open()
    {
        var c=new SqliteConnection(cs);
        try{c.Open();using var cmd=c.CreateCommand();cmd.CommandText="PRAGMA synchronous=FULL";cmd.ExecuteNonQuery();return c;}
        catch{c.Dispose();throw;}
    }
    public static string Now()=>DateTimeOffset.UtcNow.ToString("O",CultureInfo.InvariantCulture);
    public static Qso Normalize(Qso q)
    {
        q=q with{Call=q.Call.Trim().ToUpperInvariant(),Session=q.Session.Trim(),OwnCall=q.OwnCall.Trim().ToUpperInvariant(),Operator=q.Operator.Trim().ToUpperInvariant(),RxNr=q.RxNr.Trim().ToUpperInvariant(),TxNr=q.TxNr.Trim().ToUpperInvariant()};
        if(!Guid.TryParse(q.Id,out _)||q.Session.Length is <1 or >100||!Regex.IsMatch(q.Call,@"^[A-Z0-9/]{1,24}$")||!Bands.Contains(q.Band)||!Modes.Contains(q.Mode)||!DateTimeOffset.TryParseExact(q.Utc,"O",CultureInfo.InvariantCulture,DateTimeStyles.None,out var date)||date.Offset!=TimeSpan.Zero)
            throw new ArgumentException("コールサイン、セッション、バンド、モード、時刻を確認してください。");
        return q;
    }
    static Qso Decode(string s)=>JsonSerializer.Deserialize<Qso>(s)??throw new InvalidDataException("交信データ異常");
    public List<Qso> List(string session,bool deleted=false)
    {
        using var c=Open();using var cmd=c.CreateCommand();
        cmd.CommandText="SELECT body FROM qso WHERE session=$s AND deleted=$d ORDER BY utc DESC,id DESC";
        cmd.Parameters.AddWithValue("$s",session);cmd.Parameters.AddWithValue("$d",deleted?1:0);
        using var rd=cmd.ExecuteReader();List<Qso> rows=[];while(rd.Read())rows.Add(Decode(rd.GetString(0)));return rows;
    }
    public bool PossibleDuplicate(Qso q)=>List(q.Session).Any(x=>x.Id!=q.Id&&x.Call==q.Call&&x.Band==q.Band&&x.Mode==q.Mode);
    public void Save(Qso q,Qso? expected=null)
    {
        q=Normalize(q);
        if(q.Deleted||(expected is not null&&(expected.Id!=q.Id||expected.Deleted||expected.Session!=q.Session||expected.Utc!=q.Utc)))throw new InvalidOperationException("訂正条件が不正です。");
        Change(q,expected,expected is null?"create":"edit");
    }
    public void SetDeleted(Qso expected,bool deleted)
    {
        if(expected.Deleted==deleted)throw new InvalidOperationException("状態変更なし");
        Change(expected with{Deleted=deleted},expected,deleted?"delete":"restore");
    }
    void Change(Qso q,Qso? expected,string action)
    {
        using var c=Open();using var t=c.BeginTransaction();
        Qso? old;
        using(var cmd=c.CreateCommand()){
            cmd.Transaction=t;cmd.CommandText="SELECT body FROM qso WHERE id=$id";cmd.Parameters.AddWithValue("$id",q.Id);
            old=cmd.ExecuteScalar() is string body?Decode(body):null;
        }
        if(old!=expected)throw new InvalidOperationException("別の変更があります。再読み込みしてください。");
        var json=JsonSerializer.Serialize(q);
        using(var cmd=c.CreateCommand()){
            cmd.Transaction=t;cmd.CommandText="""
                INSERT INTO qso(id,session,utc,call,band,mode,deleted,body) VALUES($id,$s,$u,$c,$b,$m,$d,$j)
                ON CONFLICT(id) DO UPDATE SET call=excluded.call,band=excluded.band,mode=excluded.mode,deleted=excluded.deleted,body=excluded.body;
                """;
            foreach(var p in new (string,object)[]{("$id",q.Id),("$s",q.Session),("$u",q.Utc),("$c",q.Call),("$b",q.Band),("$m",q.Mode),("$d",q.Deleted?1:0),("$j",json)})cmd.Parameters.AddWithValue(p.Item1,p.Item2);
            cmd.ExecuteNonQuery();
        }
        using(var cmd=c.CreateCommand()){
            cmd.Transaction=t;cmd.CommandText="INSERT INTO history VALUES($e,$id,$a,$u,$before,$after)";
            cmd.Parameters.AddWithValue("$e",Guid.NewGuid().ToString("D"));cmd.Parameters.AddWithValue("$id",q.Id);cmd.Parameters.AddWithValue("$a",action);cmd.Parameters.AddWithValue("$u",Now());
            cmd.Parameters.AddWithValue("$before",old is null?(object)DBNull.Value:JsonSerializer.Serialize(old));cmd.Parameters.AddWithValue("$after",json);cmd.ExecuteNonQuery();
        }
        t.Commit();
    }
    public void Backup(string destination)
    {
        destination=Path.GetFullPath(destination);
        if(string.Equals(path,destination,StringComparison.OrdinalIgnoreCase)||File.Exists(destination))throw new IOException("既存ファイルには上書きしません。");
        using var c=Open();using var target=new SqliteConnection(new SqliteConnectionStringBuilder{DataSource=destination,Pooling=false}.ToString());
        target.Open();c.BackupDatabase(target);
    }
}
