using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using System.Security.Cryptography;
using Tomlyn;
using Tomlyn.Model;

namespace Pod4;

record Change(string Id, string Before, string After);

class Policy(string home, string vault, Func<string?> readEnv, Action<string?> writeEnv)
{
    public const string Plugin = "ngs-analysis-workbench@openai-curated-remote";
    public const string Switch = "ROSALIND_SENTRY_ENABLED";
    public static readonly string[] Servers = ["ngs-app","ngs-analysis-workbench","ngs-compute"];
    public static readonly string[] Labels = ["Codex analytics","NGS plugin and its three servers","Claude Code telemetry and error reports","NGS Sentry reporting for this Windows user"];
    public static readonly string[] Ids = ["codex","claude","sentry"];
    public string FileFor(string id) => id switch {
        "codex"=>Path.Combine(home,".codex","config.toml"),
        "claude"=>Path.Combine(home,".claude","settings.json"),
        _=>throw new InvalidDataException()
    };
    public string Backup => Path.Combine(vault,"last.dat");
    static readonly UTF8Encoding Utf = new(false,true);
    public string Read(string id)
    {
        if(id=="sentry") return JsonSerializer.Serialize(readEnv());
        var file=FileFor(id);
        var f=new FileInfo(file);
        if(!f.Exists) throw new FileNotFoundException();
        if(f.Length>4_000_000 || (f.Attributes & FileAttributes.ReparsePoint)!=0 ||
            (f.Directory!.Attributes & FileAttributes.ReparsePoint)!=0) throw new InvalidDataException();
        return Utf.GetString(File.ReadAllBytes(file));
    }
    // Preserve TOML comments and unknown sections. Refuse edits unless the parsed result
    // exactly matches the intended model, including unrelated keys.
    static string Off(string raw, params string[] keys)
    {
        string bom=raw.StartsWith('\uFEFF')?"\uFEFF":"";
        string s=raw[bom.Length..];
        var doc=Toml.ToModel(s);
        var table=doc;
        foreach(var k in keys)
        {
            if(!table.ContainsKey(k))table[k]=new TomlTable();
            table=(TomlTable)table[k];
        }
        if(table.TryGetValue("enabled",out var old)){
            if(old is not bool b)throw new InvalidDataException();
            if(!b)return raw;
        }
        table["enabled"]=false;
        string header="["+string.Join(".",keys.Select(k=>k.Contains('@')?"\""+k+"\"":k))+"]";
        string nl=s.Contains("\r\n")?"\r\n":"\n";
        string[] lines=s.Split('\n');
        int index=Array.FindIndex(lines,l=>l.Split('#')[0].Trim()==header);
        if(index<0)s+=nl+header+nl+"enabled = false"+nl;
        else{
            var flag=new Regex(@"^(\s*enabled\s*=\s*)true(\s*(?:#.*)?)$");
            bool hit=false;
            for(int i=index+1;i<lines.Length && !lines[i].TrimStart().StartsWith('[');i++){
                if(!flag.IsMatch(lines[i]))continue;
                lines[i]=flag.Replace(lines[i],"$1false$2");hit=true;break;
            }
            if(!hit)lines[index]+="\nenabled = false"+(nl.Length==2?"\r":"");
            s=string.Join("\n",lines);
        }
        if(!JsonNode.DeepEquals(JsonSerializer.SerializeToNode(doc),JsonSerializer.SerializeToNode(Toml.ToModel(s))))throw new InvalidDataException();
        return bom+s;
    }
    public static string Edit(string raw,int i)
    {
        if(i==0)return Off(raw,"analytics");
        if(i==1){
            raw=Off(raw,"plugins",Plugin);
            foreach(var server in Servers)raw=Off(raw,"plugins",Plugin,"mcp_servers",server);
            return raw;
        }
        if(i==3)return "\"0\"";
        if(i!=2)throw new InvalidDataException();
        var obj=JsonNode.Parse(raw.TrimStart('\uFEFF'))!.AsObject();
        var env=(obj["env"]??=new JsonObject()).AsObject();
        string[] names=["DISABLE_TELEMETRY","DISABLE_ERROR_REPORTING"];
        if(names.All(k=>env[k]?.GetValue<string>()=="1"))return raw;
        foreach(var k in names)env[k]="1";
        return (raw.StartsWith('\uFEFF')?"\uFEFF":"")+obj.ToJsonString(new JsonSerializerOptions{WriteIndented=true})+Environment.NewLine;
    }
    public static string Id(int i)=>i<2?"codex":i==2?"claude":"sentry";
    public Change[] Plan(IEnumerable<int> selection){
        return selection.Order().GroupBy(Id).Select(g=>{
            var s=Read(g.Key);
            return new Change(g.Key,s,g.Aggregate(s,Edit));
        }).Where(x=>x.Before!=x.After).ToArray();
    }
    static void Atomic(string path,byte[] data,bool create){
        string temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{
            using(var stream=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                stream.Write(data);stream.Flush(true);
            }
            if(create)File.Move(temp,path);
            else File.Replace(temp,path,null);
        }finally{if(File.Exists(temp))File.Delete(temp);}
    }
    void Put(Change c,bool undo){
        var expected=undo?c.After:c.Before;
        var next=undo?c.Before:c.After;
        if(Read(c.Id)!=expected)throw new InvalidOperationException();
        if(c.Id=="sentry")writeEnv(JsonSerializer.Deserialize<string?>(next));
        else Atomic(FileFor(c.Id),Utf.GetBytes(next),false);
        if(Read(c.Id)!=next)throw new IOException();
    }
    public void Seal(Change[] plan){
        if(plan.Length==0)return;
        Directory.CreateDirectory(vault);
        if(plan.Any(c=>Read(c.Id)!=c.Before))throw new InvalidOperationException();
        var bytes=ProtectedData.Protect(JsonSerializer.SerializeToUtf8Bytes(plan),null,DataProtectionScope.CurrentUser);
        Atomic(Backup,bytes,true);
        try{foreach(var c in plan)Put(c,false);}
        catch{Restore();throw;}
    }
    public void Restore(){
        var bytes=ProtectedData.Unprotect(File.ReadAllBytes(Backup),null,DataProtectionScope.CurrentUser);
        var plan=JsonSerializer.Deserialize<Change[]>(bytes)!;
        foreach(var c in plan){
            var actual=Read(c.Id);
            if(actual!=c.Before && actual!=c.After)throw new InvalidOperationException();
        }
        foreach(var c in plan.Reverse())if(Read(c.Id)!=c.Before)Put(c,true);
        File.Delete(Backup);
    }
}
