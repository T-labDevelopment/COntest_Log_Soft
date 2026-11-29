using ContestLogger.Core;
using Microsoft.Data.Sqlite;
static void Check(bool b,string msg){if(!b)throw new Exception(msg);}
var dir=Path.Combine(Path.GetTempPath(),"ContestLogger-smoke-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(dir);
try{
    var file=Path.Combine(dir,"test.sqlite");var s=new LogStore(file);
    var q=LogStore.Normalize(new Qso(Guid.NewGuid().ToString("D"),"TEST",LogStore.Now()," ja1xxx ","7","CW","599","11M","599","12M","JA1YYY","OP1",""));
    s.Save(q);Check(new LogStore(file).List("TEST").Single()==q,"insert/reopen");
    var other=q with{Id=Guid.NewGuid().ToString("D")};Check(s.PossibleDuplicate(other),"dupe");s.Save(other);Check(s.List("TEST").Count==2,"dupe retained");
    var edit=q with{RxNr="13M"};s.Save(edit,q);
    bool stale=false;try{s.Save(q,q);}catch(InvalidOperationException){stale=true;}Check(stale,"stale edit");
    s.SetDeleted(edit,true);Check(s.List("TEST").Count==1,"delete");s.SetDeleted(s.List("TEST",true).Single(),false);
    Check(s.List("TEST").Count==2,"restore");Check(s.List("OTHER").Count==0,"session isolation");
    var backup=Path.Combine(dir,"backup.sqlite");s.Backup(backup);Check(new LogStore(backup).List("TEST").Count==2,"backup");
    using(var c=new SqliteConnection($"Data Source={file};Pooling=False")){c.Open();using var cmd=c.CreateCommand();cmd.CommandText="SELECT count(*) FROM history";Check(Convert.ToInt64(cmd.ExecuteScalar())==5,"history");}
    RuleSmoke.Run();
    Console.WriteLine("PASS CoreSmoke");
}finally{Directory.Delete(dir,true);}
