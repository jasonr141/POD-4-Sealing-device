namespace Pod4;
static class Tests
{
    public static int Run(){
        var home=Directory.CreateTempSubdirectory("pod4-").FullName;
        try{
            string? value=null;
            var p=new Policy(home,Path.Combine(home,"recovery"),()=>value,v=>value=v);
            Directory.CreateDirectory(Path.Combine(home,".codex"));
            Directory.CreateDirectory(Path.Combine(home,".claude"));
            var a=p.FileFor("codex");var b=p.FileFor("claude");
            string original="# keep me\r\n[analytics]\r\nenabled = true # retain\r\n[other]\r\nnumber = 5\r\n";
            var js="{\"env\":{\"FIXTURE\":\"private\"},\"keep\":true}";
            File.WriteAllText(a,original);File.WriteAllText(b,js);
            int[] all=[0,1,2,3];
            void Assert(bool ok,string message){if(!ok)throw new Exception(message);}
            void Denied(Action f){try{f();}catch{return;}throw new Exception("Expected refusal");}
            Denied(()=>Policy.Edit("[incomplete",0));
            Denied(()=>Policy.Edit("invalid",2));
            Denied(()=>Policy.Edit("[analytics]\nenabled='true'",0));
            Assert(Policy.Edit("",0).Contains("enabled = false"),"missing section");
            var plan=p.Plan(all);
            File.AppendAllText(a,"# drift");Denied(()=>p.Seal(plan));File.WriteAllText(a,original);
            p.Seal(plan);
            Assert(value=="0"&&p.Plan(all).Length==0,"idempotence");
            Assert(File.ReadAllText(a).Contains("false # retain")&&File.ReadAllText(a).Contains("number = 5"),"preserve");
            Assert(File.ReadAllText(b).Contains("private"),"JSON preserved");
            Assert(!System.Text.Encoding.UTF8.GetString(File.ReadAllBytes(p.Backup)).Contains("private"),"encrypted");
            var sealedFile=File.ReadAllText(a);
            File.AppendAllText(a,"# edited");Denied(p.Restore);
            File.WriteAllText(a,sealedFile);p.Restore();
            Assert(value==null && File.ReadAllText(a)==original && File.ReadAllText(b)==js,"rollback");
            var fail=new Policy(home,Path.Combine(home,"failure"),()=>null,v=>throw new IOException());
            Denied(()=>fail.Seal(fail.Plan(all)));
            Assert(File.ReadAllText(a)==original&&!File.Exists(fail.Backup),"partial rollback");
            using var form=new Dashboard();
            return 0;
        }catch(Exception e){Console.Error.WriteLine(e);return 1;}
        finally{Directory.Delete(home,true);}
    }
}
