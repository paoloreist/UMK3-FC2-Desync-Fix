using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using System.Web.Script.Serialization;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using System.Drawing;
using System.Windows.Forms;
using System.Runtime.InteropServices;

public sealed class WatchState {
    public string Status,PatchCode,Message;
    public bool Healthy,NeedsAttention,RepairAvailable,StopObserving;
    public string[] Components;
}
public sealed class PatchMonitor {
    readonly string root;
    readonly Func<DateTime> clock;
    readonly object sync=new object();
    string fingerprint,candidate;
    bool dirty;
    DateTime lastChange,dirtySince,lastCheck;
    int generation;
    public WatchState Current {get;private set;}
    public static string[] Files(string root){return new[]{Engine.Exe(root),Engine.RomPath(root),Path.Combine(root,"Fightcade2.exe"),Path.Combine(root,"fc2-electron","fc2-electron.exe"),Path.Combine(root,"fc2-electron","resources","app","lib","main.js")};}
    public PatchMonitor(string value,Func<DateTime> time=null){
        if(!VerifiedAccess.CanObserve(value))throw new InvalidOperationException("Elegí una instalación física independiente. No se vigila una copia de GenZero.");
        root=Engine.Inspect(value).Root;clock=time??(()=>DateTime.UtcNow);fingerprint=Fingerprint();lastCheck=clock();Current=Evaluate();
    }
    string Fingerprint(){return String.Join("|",Files(root).Select(file=>{try{var f=new FileInfo(file);return f.Exists?f.Length+":"+f.LastWriteTimeUtc.Ticks+":"+f.CreationTimeUtc.Ticks:"missing";}catch{return "unreadable";}}));}
    public void MarkDirty(){lock(sync){DateTime now=clock();if(!dirty)dirtySince=now;dirty=true;lastChange=now;generation++;}}
    WatchState Pending(){return new WatchState {Status="checking_changes",PatchCode=Current.PatchCode,Message="Comprobando un cambio de archivos. La vigilancia no interrumpe la partida.",Components=new string[0]};}
    WatchState Evaluate(){
        var c=VerifiedAccess.Check(root);string component=c.Status.StartsWith("rom_")?"rom":c.Status=="launcher_changed"?"launcher":c.Status=="ready"?null:"emulator";
        bool repair=new[]{"patch_inactive","previous_patch","rom_incorrect"}.Contains(c.Status)&&Engine.Inspect(root).CanApply;
        return new WatchState {Status=c.Status,PatchCode=c.PatchCode,Message=c.Message,Healthy=c.Ready,NeedsAttention=!c.Ready,RepairAvailable=repair,StopObserving=c.Status=="genzero_protected"||c.Status=="linked_path",Components=component==null?new string[0]:new[]{component}};
    }
    public WatchState Poll(bool force=false){
        if(Current.StopObserving)return Current;
        if(Engine.GenZeroOwner(root)!=null){Current=new WatchState {Status="genzero_protected",PatchCode="GENZERO-PROTEGIDO",Message="Se detectó una copia de GenZero. La vigilancia de esta carpeta se detuvo sin modificarla.",StopObserving=true,NeedsAttention=true,Components=new string[0]};return Current;}
        string stamp=Fingerprint();if(stamp!=fingerprint){fingerprint=stamp;MarkDirty();}
        DateTime now=clock(),changed,since;bool needs;int revision;
        lock(sync){changed=lastChange;since=dirtySince;needs=dirty;revision=generation;}
        if(!force&&needs&&(now-changed).TotalSeconds<2&&(now-since).TotalSeconds<30)return Pending();
        if(!force&&!needs&&(now-lastCheck).TotalSeconds<120)return Current;
        WatchState next=Evaluate();
        lock(sync){if(revision!=generation)return Pending();}
        if(!force&&!next.Healthy&&!next.StopObserving&&next.Status!=Current.Status&&candidate!=next.Status){candidate=next.Status;return Pending();}
        candidate=null;lastCheck=now;Current=next;lock(sync){dirty=false;}return Current;
    }
}
public sealed class WatchEvent {public string status,utc;public string[] components;}
public static class WatchHistory {
    static readonly HashSet<string> States=new HashSet<string>(new[]{"ready","checking_changes","genzero_protected","missing","linked_path","launcher_changed","patch_inactive","previous_patch","emulator_changed","rom_incorrect","rom_unreadable","not_verified","monitor_error"});
    static readonly HashSet<string> Components=new HashSet<string>(new[]{"emulator","rom","launcher"});
    public static string Key(string root){using(var h=SHA256.Create())return BitConverter.ToString(h.ComputeHash(Encoding.UTF8.GetBytes(Path.GetFullPath(root).TrimEnd('\\','/').ToUpperInvariant()))).Replace("-","").Substring(0,32);}
    public static string DefaultFolder(){return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"UMK3-Fightcade","Verificador","Estado");}
    static string FileName(string root,string folder){return Path.Combine(folder??DefaultFolder(),"monitor-"+Key(root)+".json");}
    static bool Safe(string path){try{if((File.Exists(path)||Directory.Exists(path))&&(File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)return false;for(var d=new DirectoryInfo(Path.GetDirectoryName(path));d!=null;d=d.Parent)if(d.Exists&&(d.Attributes&FileAttributes.ReparsePoint)!=0)return false;return Engine.GenZeroOwner(path)==null;}catch{return false;}}
    public static WatchEvent[] Load(string root,string folder=null){
        if(Engine.GenZeroOwner(root)!=null)return new WatchEvent[0];
        try{
            string file=FileName(root,folder);if(!Safe(file)||!File.Exists(file)||new FileInfo(file).Length>65536)return new WatchEvent[0];
            var rows=new JavaScriptSerializer().Deserialize<WatchEvent[]>(File.ReadAllText(file));
            return (rows??new WatchEvent[0]).Where(r=>r!=null&&States.Contains(r.status)&&ValidDate(r.utc)).Select(r=>new WatchEvent {status=r.status,utc=DateTime.Parse(r.utc,null,System.Globalization.DateTimeStyles.RoundtripKind).ToUniversalTime().ToString("o"),components=(r.components??new string[0]).Where(Components.Contains).Distinct().Take(3).ToArray()}).Reverse().Take(20).Reverse().ToArray();
        }catch{return new WatchEvent[0];}
    }
    static bool ValidDate(string text){DateTime date;return text!=null&&text.Length<=40&&DateTime.TryParseExact(text,"o",System.Globalization.CultureInfo.InvariantCulture,System.Globalization.DateTimeStyles.RoundtripKind,out date);}
    public static void Record(string root,WatchState state,string folder=null){
        if(Engine.GenZeroOwner(root)!=null||!States.Contains(state.Status))return;
        string file=FileName(root,folder);if(!Safe(file))return;
        var rows=Load(root,folder).ToList();if(rows.Count>0&&rows.Last().status==state.Status)return;
        rows.Add(new WatchEvent {status=state.Status,utc=DateTime.UtcNow.ToString("o"),components=(state.Components??new string[0]).Where(Components.Contains).Take(3).ToArray()});
        string temp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{Directory.CreateDirectory(Path.GetDirectoryName(file));if(!Safe(file))return;File.WriteAllText(temp,new JavaScriptSerializer().Serialize(rows.Skip(Math.Max(0,rows.Count-20)).ToArray()),new UTF8Encoding(false));if(File.Exists(file))File.Replace(temp,file,null);else File.Move(temp,file);}
        catch{}finally{try{File.Delete(temp);}catch{}}
    }
}
public static class MonitorActivity {
    public static int Inspect(string root){
        string[] expected={Engine.Exe(root),Path.Combine(root,"Fightcade2.exe"),Path.Combine(root,"fc2-electron","fc2-electron.exe")};
        bool unknown=false;
        foreach(string name in new[]{"Fightcade2","fc2-electron","fcadefbneo"})foreach(var p in Process.GetProcessesByName(name))using(p){try{if(expected.Contains(p.MainModule.FileName,StringComparer.OrdinalIgnoreCase))return 1;}catch{unknown=true;}}
        return unknown?-1:0;
    }
}
public sealed class WatchPanel:Form {
    readonly string root;
    readonly Label status,details;
    readonly Button repair;
    protected override bool ShowWithoutActivation {get{return true;}}
    public WatchPanel(string root,Action check,Action stop){
        this.root=root;Text="UMK3 · Estado de vigilancia";ClientSize=new Size(790,370);StartPosition=FormStartPosition.CenterScreen;Font=new Font("Segoe UI",10);BackColor=Color.FromArgb(24,27,33);ForeColor=Color.White;
        status=new Label{Bounds=new Rectangle(22,18,746,42),Font=new Font("Segoe UI",13,FontStyle.Bold)};
        details=new Label{Bounds=new Rectangle(22,68,746,188)};Controls.Add(status);Controls.Add(details);
        var checkButton=new Button {Text="Comprobar de nuevo",Bounds=new Rectangle(22,272,180,34)};checkButton.Click+=(s,e)=>check();Controls.Add(checkButton);
        repair=new Button {Text="Abrir reparación",Bounds=new Rectangle(214,272,166,34)};repair.Click+=(s,e)=>{var form=new MainForm(this.root);form.Show();};Controls.Add(repair);
        var diagnostic=new Button {Text="Ver diagnóstico",Bounds=new Rectangle(392,272,160,34)};diagnostic.Click+=(s,e)=>{var form=new MainForm(this.root);form.Show();};Controls.Add(diagnostic);
        var close=new Button {Text="Cerrar verificador",Bounds=new Rectangle(564,272,182,34)};close.Click+=(s,e)=>stop();Controls.Add(close);
        Controls.Add(new Label {Text="No cierra juegos ni reinstala automáticamente.",Bounds=new Rectangle(22,326,746,24),ForeColor=Color.Silver});
        FormClosing+=(s,e)=>{if(e.CloseReason==CloseReason.UserClosing){e.Cancel=true;Hide();}};
    }
    public void Display(WatchState state){
        status.Text=state.Healthy?"Parche correcto · vigilancia activa":state.Status=="checking_changes"?"Comprobando un cambio…":"Los archivos del parche necesitan atención";
        status.ForeColor=state.Healthy?Color.LightGreen:Color.Gold;
        string help=state.Healthy?"Los archivos verificados siguen correctos. Podés cerrar este panel y continuar.":state.Status=="checking_changes"?"Se espera a que terminen los cambios antes de mostrar un resultado.":state.StopObserving?"No se modifica esta carpeta. Abrí GenZero desde su propio acceso.":state.RepairAvailable?"Para aplicar la reparación, cerrá primero FBNeo de esta instalación. Conserva controles y ajustes; tu ROM no se sobrescribe. Si falta, elegí tu archivo .bin de Genesis USA.":"Abrí el diagnóstico para revisar la combinación detectada. No se reinstala una versión desconocida a ciegas.";
        details.Text=state.Message+"\r\n\r\n"+help+"\r\n\r\nEsto informa los archivos en disco; no confirma qué versión tiene cargada la partida actual.";
        repair.Enabled=state.RepairAvailable;
    }
}
public sealed class WatchContext:ApplicationContext {
    readonly string root;
    readonly string historyFolder;
    readonly PatchMonitor monitor;
    readonly NotifyIcon tray;
    readonly System.Windows.Forms.Timer timer;
    readonly WatchPanel panel;
    readonly List<FileSystemWatcher> watchers=new List<FileSystemWatcher>();
    bool polling,closing,wasActive;
    DateTime started=DateTime.UtcNow,lastActive=DateTime.UtcNow;
    string lastStatus,lastAttentionStatus;
    public WatchContext(string value,string historyFolder=null){
        this.historyFolder=historyFolder;root=Engine.Inspect(value).Root;monitor=new PatchMonitor(root);
        panel=new WatchPanel(root,()=>{monitor.MarkDirty();Tick(true);},()=>ExitThread());
        tray=new NotifyIcon {Icon=SystemIcons.Information,Visible=true,Text="UMK3 · vigilancia activa"};
        var menu=new ContextMenuStrip();menu.Items.Add("Ver estado",null,(s,e)=>{panel.Display(monitor.Current);panel.Show();});menu.Items.Add("Comprobar ahora",null,(s,e)=>Tick(true));menu.Items.Add("Cerrar verificador",null,(s,e)=>ExitThread());tray.ContextMenuStrip=menu;tray.DoubleClick+=(s,e)=>{panel.Display(monitor.Current);panel.Show();};
        foreach(string folder in PatchMonitor.Files(root).Select(Path.GetDirectoryName).Distinct(StringComparer.OrdinalIgnoreCase))try{if(!Directory.Exists(folder))continue;var watcher=new FileSystemWatcher(folder){IncludeSubdirectories=false,NotifyFilter=NotifyFilters.FileName|NotifyFilters.LastWrite|NotifyFilters.Size|NotifyFilters.CreationTime};watcher.Changed+=Changed;watcher.Created+=Changed;watcher.Deleted+=Changed;watcher.Renamed+=(s,e)=>{if(Critical(e.FullPath)||Critical(e.OldFullPath))monitor.MarkDirty();};watcher.Error+=(s,e)=>monitor.MarkDirty();watcher.EnableRaisingEvents=true;watchers.Add(watcher);}catch{}
        timer=new System.Windows.Forms.Timer {Interval=2000};timer.Tick+=(s,e)=>Tick(false);timer.Start();WatchHistory.Record(root,monitor.Current,historyFolder);lastStatus=monitor.Current.Status;
        panel.Display(monitor.Current);if(monitor.Current.NeedsAttention){lastAttentionStatus=monitor.Current.Status;panel.Show();Flash(panel.Handle);}
    }
    bool Critical(string path){return PatchMonitor.Files(root).Contains(path,StringComparer.OrdinalIgnoreCase);}
    void Changed(object sender,FileSystemEventArgs e){if(Critical(e.FullPath))monitor.MarkDirty();}
    async void Tick(bool force){
        if(polling||closing)return;polling=true;
        try{
            WatchState state=await Task.Run(()=>monitor.Poll(force));if(closing)return;
            tray.Text=state.Healthy?"UMK3 · vigilancia activa":state.NeedsAttention?"UMK3 · archivos cambiados; comprobar":"UMK3 · comprobando cambios";
            panel.Display(state);
            if(state.Status!=lastStatus){lastStatus=state.Status;WatchHistory.Record(root,state,historyFolder);}
            if(state.Healthy)lastAttentionStatus=null;
            else if(state.NeedsAttention&&state.Status!=lastAttentionStatus){lastAttentionStatus=state.Status;panel.Show();Flash(panel.Handle);}
            if(state.StopObserving){foreach(var watcher in watchers)watcher.Dispose();watchers.Clear();timer.Stop();return;}
            int activity=MonitorActivity.Inspect(root);
            if(activity>0){wasActive=true;lastActive=DateTime.UtcNow;}
            else if(activity<0&&state.Healthy)tray.Text="UMK3 · vigilancia activa; cierre manual";
            else if(activity==0&&state.Healthy&&!panel.Visible&&((wasActive&&(DateTime.UtcNow-lastActive).TotalSeconds>20)||(!wasActive&&(DateTime.UtcNow-started).TotalSeconds>90)))ExitThread();
        }catch{if(!closing){tray.Text="UMK3 · vigilancia no disponible";panel.Display(new WatchState {Status="monitor_error",NeedsAttention=true,Message="No se pudo continuar la comprobación. Abrí el aplicador para revisar el diagnóstico.",Components=new string[0]});panel.Show();timer.Stop();}}
        finally{polling=false;}
    }
    [StructLayout(LayoutKind.Sequential)]struct FlashInfo {public uint size;public IntPtr hwnd;public uint flags,count,timeout;}
    [DllImport("user32.dll")]static extern bool FlashWindowEx(ref FlashInfo info);
    static void Flash(IntPtr window){var info=new FlashInfo {size=(uint)Marshal.SizeOf(typeof(FlashInfo)),hwnd=window,flags=2,count=3,timeout=0};FlashWindowEx(ref info);}
    protected override void ExitThreadCore(){closing=true;timer.Stop();timer.Dispose();foreach(var watcher in watchers)watcher.Dispose();watchers.Clear();tray.Visible=false;tray.Dispose();panel.Dispose();base.ExitThreadCore();}
}
public static class Monitoring {
    public static void Open(string root){
        var c=VerifiedAccess.Check(root);if(!c.Ready)throw new InvalidOperationException(c.Message);
        string cached=VerifiedAccess.CacheSelf();
        using(var p=Process.Start(new ProcessStartInfo(cached,"--launch "+VerifiedAccess.QuoteDirectory(c.Root)){WorkingDirectory=Path.GetDirectoryName(cached),UseShellExecute=false})){}
    }
    public static void Run(string root){
        bool held=false;using(var mutex=new Mutex(false,"Local\\UMK3-FC2-Watch-"+WatchHistory.Key(root))){
            try{try{held=mutex.WaitOne(0);}catch(AbandonedMutexException){held=true;}if(!held)return;Application.Run(new WatchContext(root));}
            finally{if(held)mutex.ReleaseMutex();}
        }
    }
}
