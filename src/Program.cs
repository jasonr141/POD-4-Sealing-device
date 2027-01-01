using System.Diagnostics;
using System.Text.Json;
using System.Text;
using System.Text.RegularExpressions;

namespace Pod4;
static class Program
{
    [STAThread]
    static void Main(string[] args){
        ApplicationConfiguration.Initialize();
        if(args.SequenceEqual(new[]{"--self-test"})){Environment.ExitCode=Tests.Run();return;}
        Application.Run(new Dashboard());
    }
}

class Dashboard : Form
{
    readonly string home=Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
    static bool Custom(int i)=>Environment.GetEnvironmentVariable(i<2?"CODEX_HOME":"CLAUDE_CONFIG_DIR") is {Length:>0} && i!=3;
    readonly Policy policy;
    readonly CheckBox[] choices=new CheckBox[4];
    readonly Label[] flags=new Label[4];
    readonly Label status=new(){Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft};
    readonly TextBox review=new(){Dock=DockStyle.Fill,Multiline=true,ReadOnly=true,ScrollBars=ScrollBars.Both,WordWrap=false,BorderStyle=BorderStyle.None,BackColor=Color.White,Font=new Font("Consolas",10)};
    readonly Button seal=new(), undo=new(), scan=new(), export=new();
    readonly TabControl tabs=new(){Dock=DockStyle.Fill};
    static readonly Color Ink=Color.FromArgb(19,43,55), Teal=Color.FromArgb(0,103,90);
    static Label TextLine(string value,int size,Color color)=>new(){Text=value,Font=new Font("Segoe UI",size,FontStyle.Bold),ForeColor=color,Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft};
    public Dashboard(){
        policy=new(home,Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"POD4","Recovery"),
            ()=>Environment.GetEnvironmentVariable(Policy.Switch,EnvironmentVariableTarget.User),
            v=>Environment.SetEnvironmentVariable(Policy.Switch,v,EnvironmentVariableTarget.User));
        Text="POD 4- Sealing device";Font=new Font("Segoe UI",10);BackColor=Color.FromArgb(241,246,247);ForeColor=Ink;
        StartPosition=FormStartPosition.CenterScreen;ClientSize=new Size(815,595);MinimumSize=new Size(760,590);
        var main=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=5,Padding=new Padding(22)};
        Controls.Add(main);
        foreach(int h in new[]{50,38,0,62,54})main.RowStyles.Add(new RowStyle(h==0?SizeType.Percent:SizeType.Absolute,h==0?100:h));
        main.Controls.Add(TextLine(Text,21,Ink));
        main.Controls.Add(new Label{Text="WINDOWS    /    LOCAL PRIVACY REVIEW                                         PREVIEW    0.1.0",Dock=DockStyle.Fill,ForeColor=Teal});
        main.Controls.Add(tabs);
        var settings=new TabPage("  Protections  "){BackColor=Color.White,Padding=new Padding(14)};
        var activity=new TabPage("  Activity & access  "){BackColor=Color.White,Padding=new Padding(14)};
        tabs.TabPages.AddRange([settings,activity]);activity.Controls.Add(review);
        var table=new TableLayoutPanel{ColumnCount=2,RowCount=5,Dock=DockStyle.Fill};
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,72));table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,28));
        settings.Controls.Add(table);
        for(int i=0;i<4;i++){
            table.RowStyles.Add(new RowStyle(SizeType.Percent,20));
            choices[i]=new CheckBox{Text=Policy.Labels[i],Dock=DockStyle.Fill,AutoEllipsis=true};
            flags[i]=TextLine("",10,Teal);
            table.Controls.Add(choices[i],0,i);table.Controls.Add(flags[i],1,i);
        }
        table.RowStyles.Add(new RowStyle(SizeType.Percent,20));
        var help=new Label{Dock=DockStyle.Fill,Text="Select settings to switch off. Close the affected apps before sealing or restoring. One encrypted recovery point is kept until you unseal.",TextAlign=ContentAlignment.MiddleLeft};
        table.Controls.Add(help,0,4);table.SetColumnSpan(help,2);
        main.Controls.Add(status);
        var bar=new FlowLayoutPanel{Dock=DockStyle.Fill,WrapContents=false};
        main.Controls.Add(bar);
        void Add(Button b,string title,Color bg,Action click){
            b.Text=title;b.BackColor=bg;b.ForeColor=Color.White;b.FlatStyle=FlatStyle.Flat;b.FlatAppearance.BorderSize=0;
            b.Size=new Size(142,40);b.Click+=(_,_)=>click();bar.Controls.Add(b);
        }
        Add(scan,"Scan",Ink,Scan);Add(seal,"Seal selected",Teal,()=>Apply(false));Add(undo,"Unseal",Ink,()=>Apply(true));Add(export,"Save summary",Ink,Export);
        Shown+=(_,_)=>Scan();
    }
    string Summary()=>string.Join(Environment.NewLine,Policy.Labels.Select((name,i)=>name+" — "+flags[i].Text));
    void Export(){
        using var dialog=new SaveFileDialog{Filter="Text file|*.txt",FileName="POD4-review.txt",OverwritePrompt=true};
        if(dialog.ShowDialog()!=DialogResult.OK)return;
        try{File.WriteAllText(dialog.FileName,Text+"   "+DateTimeOffset.Now.ToString("u")+"\n"+Summary()+"\n"+review.Text.Split("TCP snapshot")[0]);status.Text="Saved a local summary without addresses, keys or file paths.";}
        catch{status.Text="Unable to save. Choose a writable folder.";}
    }
    bool busy;
    async void Scan(){
        if(busy)return;
        busy=true;scan.Enabled=seal.Enabled=undo.Enabled=export.Enabled=false;
        status.Text="Reading local settings and connection metadata…";
        bool locked=File.Exists(policy.Backup);
        for(int i=0;i<4;i++){
            var b=choices[i];b.Checked=b.Enabled=false;
            try{
                if(Custom(i)){flags[i].Text="Custom path skipped";continue;}
                bool needs=policy.Plan([i]).Length>0;
                flags[i].Text=needs?"Available":"Off in settings";b.Enabled=needs&&!locked;
                flags[i].ForeColor=needs?Ink:Teal;
            }catch(FileNotFoundException){flags[i].Text="No settings file";}
            catch{flags[i].Text="Needs review";}
        }
        review.Text=await Task.Run(Inspect);
        status.Text=locked?"Recovery point present. Unseal before applying a different selection.":"Settings only. ‘Available’ means an explicit opt-out can be added. Select Scan to refresh.";
        scan.Enabled=export.Enabled=true;seal.Enabled=!locked;undo.Enabled=locked;busy=false;
    }
    void Apply(bool restore){
        try{
            var indices=Enumerable.Range(0,4).Where(i=>choices[i].Checked).ToArray();
            if(indices.Any(Custom) && !restore)throw new InvalidOperationException();
            var plan=restore?Array.Empty<Change>():policy.Plan(indices);
            if(!restore&&plan.Length==0){status.Text="Choose at least one available setting first.";return;}
            var msg=restore?"Restore the previous settings and remove the recovery point?":
                "Switch off the following for your Windows account?\n\n"+string.Join("\n",indices.Select(i=>"• "+Policy.Labels[i]))+
                "\n\nPOD 4 will encrypt a backup for this account. Claude JSON formatting may change.";
            if(MessageBox.Show(this,msg+"\n\nClose affected apps first. Restart them afterwards.",Text,MessageBoxButtons.OKCancel,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.OK)return;
            if(restore)policy.Restore();else policy.Seal(plan);
            MessageBox.Show(this,"Saved and read back. Restart the affected apps, then scan again.",Text);
        }catch{MessageBox.Show(this,"Could not complete the change. Settings may be locked, unsupported or changed since backup. Review the scan. Keep any remaining recovery file.",Text);}
        Scan();
    }
    string Inspect(){
        var info=new StringBuilder();
        try{
            var present=Environment.GetEnvironmentVariable("OPENAI_API_KEY",EnvironmentVariableTarget.User)!=null;
            info.AppendLine("User-level OPENAI_API_KEY   "+(present?"Present — review scope":"Absent"));
            info.AppendLine("Custom CODEX_HOME           "+(Custom(0)?"Yes — skipped":"No"));
            var local=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            var files=new List<string>{Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),"Claude","claude_desktop_config.json")};
            var folder=Path.Combine(local,"Claude-Data");
            if(Directory.Exists(folder))files.AddRange(Directory.GetDirectories(folder,"claude_*").Select(x=>Path.Combine(x,"claude_desktop_config.json")));
            bool found=false,exists=false;
            foreach(var path in files.Where(File.Exists)){
                if(new FileInfo(path).Length>8000000)throw new IOException();
                using var doc=JsonDocument.Parse(File.ReadAllBytes(path));
                exists=true;found|=HasHome(doc.RootElement);
            }
            info.AppendLine("Claude Desktop profile path "+(!exists?"No configuration found":found?"Present — review folder grants":"No exact match"));
            info.AppendLine("A path match alone cannot establish permissions.");
        }catch{info.AppendLine("Some account settings could not be read.");}
        info.AppendLine("\r\nTCP snapshot • "+DateTime.Now.ToString("T")+" • local display only");
        info.AppendLine("Established connections at scan time. No traffic contents or history.");
        try{
            var ps=Path.Combine(Environment.SystemDirectory,@"WindowsPowerShell\v1.0\powershell.exe");
            var start=new ProcessStartInfo(ps){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true};
            foreach(string arg in new[]{"-NoProfile","-NonInteractive","-Command",
                """
                $ErrorActionPreference='Stop'
                $p=@{}
                Get-CimInstance Win32_Process | ForEach-Object {
                  if($_.Name -match '^(codex|claude|chatgpt|copilot)(-.*)?\.exe$'){ $p[$_.ProcessId]=$_.Name }
                  if($_.Name -match '^python(w)?\.exe$' -and $_.CommandLine -match '\s-m\s+(ngs_(app|workbench|compute)_mcp)\b'){ $p[$_.ProcessId]=$Matches[1] }
                }
                foreach($id in $p.Keys){"$id  $($p[$id])"}
                Get-NetTCPConnection | Where-Object {$_.State -eq 'Established' -and $p.ContainsKey([uint32]$_.OwningProcess)} | ForEach-Object {"$($_.OwningProcess)  $($_.RemoteAddress)  port $($_.RemotePort)"}
                """
            })start.ArgumentList.Add(arg);
            using var proc=Process.Start(start)!;
            var stdout=proc.StandardOutput.ReadToEndAsync();var stderr=proc.StandardError.ReadToEndAsync();
            if(!proc.WaitForExit(12000)){proc.Kill();throw new IOException();}
            if(proc.ExitCode!=0)throw new IOException();
            info.AppendLine(string.IsNullOrWhiteSpace(stdout.Result)?"No matching processes visible.":stdout.Result);
        }catch{info.AppendLine("Process or TCP inventory unavailable. No inference about traffic.");}
        return info.ToString();
    }
    bool HasHome(JsonElement x)=>x.ValueKind switch{
        JsonValueKind.Object=>x.EnumerateObject().Any(v=>Matches(v.Name)||HasHome(v.Value)),
        JsonValueKind.Array=>x.EnumerateArray().Any(HasHome),
        JsonValueKind.String=>Matches(x.GetString()!),
        _=>false
    };
    bool Matches(string path)=>path.Replace('/','\\').TrimEnd('\\').Equals(home,StringComparison.OrdinalIgnoreCase);
}
