using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Drawing;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Web.Script.Serialization;
using Microsoft.Win32;

public sealed class Inspection {
    public string Root, State, Title, Advice, EmulatorHash, EmulatorVersion, Launcher, LauncherVersion, LauncherStatus, RomStatus, BackupStatus, InstallationType, OwnerRoot, ProtocolRoute;
    public bool CanApply, CanRestore, LauncherKnown;
}
public sealed class ScanReport {
    public List<string> Found = new List<string>();
    public int Visited, Skipped;
    public bool Cancelled, Limited;
}
public static class Engine {
    public const string Original = "95cf89875dd4eafd591369d73683c5a5d58d7c4ae33127b627d3bf92cbb928d7";
    public const string OldPatched = "ad95639fc868057a6e4a59cc9fe6c13dac613cb778dc6192948af5e23aa6ca57";
    public const string V10 = "5bffd57b0b1a945aaad0c7f02161268a90d437d108440e41f5e6a78acdeb0705";
    public const string Patched = "677a33b38836aef29c7b1be90589f9a7a1349d68b00857a14447f4f84c430525";
    public const string Wrapper = "17df0e4e3a16320d1e41af49c66c7da06c52e8ff9c8bcf7fada3bb04459d623e";
    public static string Exe(string root) { return Path.Combine(root,"emulator","fbneo","fcadefbneo.exe"); }
    public static string Backup(string root) { return Path.Combine(root,"emulator","fbneo","fcadefbneo.original55-before-mdscan01.exe"); }
    public static string RomPath(string root) { return Path.Combine(root,"emulator","fbneo","roms","megadrive","umk3u.zip"); }
    public static string GenZeroOwner(string value) {
        try {
            string p=Path.GetFullPath(value);
            if(File.Exists(Path.Combine(p,"fc2-electron","resources","app","lib","genzero-route.js")))return p;
            for(int n=0;n<5;n++) {
                if(File.Exists(Path.Combine(p,".genzero-installation.json")) || (File.Exists(Path.Combine(p,"GenZero Rollback.exe"))&&File.Exists(Path.Combine(p,"gui.py"))&&File.Exists(Path.Combine(p,"run_app.py"))) || (Directory.Exists(Path.Combine(p,"Fightcade"))&&Directory.Exists(Path.Combine(p,"runtime"))&&Directory.Exists(Path.Combine(p,"radmin_backend")))) return p;
                var parent=Directory.GetParent(p);if(parent==null)break;p=parent.FullName;
            }
        } catch { }
        return null;
    }
    static bool LinkedPath(string root) {
        for(var d=new DirectoryInfo(root);d!=null;d=d.Parent) if(d.Exists&&(d.Attributes&FileAttributes.ReparsePoint)!=0)return true;
        foreach(string p in new[]{Path.Combine(root,"emulator"),Path.Combine(root,"emulator","fbneo"),Exe(root)}) {
            if((File.Exists(p)||Directory.Exists(p))&&(File.GetAttributes(p)&FileAttributes.ReparsePoint)!=0)return true;
        }
        return false;
    }
    public static string GlobalRoute() {
        foreach(var hive in new[]{Registry.CurrentUser,Registry.ClassesRoot})try {
            using(var k=hive.OpenSubKey(hive==Registry.CurrentUser?@"Software\Classes\fcade\shell\open\command":@"fcade\shell\open\command"))if(k!=null)return Convert.ToString(k.GetValue(null));
        }catch { }
        return "Sin asociación fcade registrada";
    }
    public static string Hash(string file) { using (var s=File.Open(file,FileMode.Open,FileAccess.Read,FileShare.Read)) using(var h=SHA256.Create()) return BitConverter.ToString(h.ComputeHash(s)).Replace("-","").ToLowerInvariant(); }
    public static string Normalize(string value) {
        string p=Path.GetFullPath(value.Trim().Trim('"'));
        if(File.Exists(p)) p=Path.GetDirectoryName(p);
        for(int n=0;n<4;n++) {
            if(File.Exists(Exe(p)) || File.Exists(Path.Combine(p,"Fightcade2.exe"))) return p;
            var parent=Directory.GetParent(p); if(parent==null) break; p=parent.FullName;
        }
        return Path.GetFullPath(value.Trim().Trim('"'));
    }
    static string VersionOf(string p) { try { var v=FileVersionInfo.GetVersionInfo(p); return String.IsNullOrWhiteSpace(v.ProductVersion)?"sin versión declarada":v.ProductVersion; } catch { return "no disponible"; } }
    public static Inspection Inspect(string value) {
        var r=new Inspection {State="missing",Title="No se encontró Fightcade en esta carpeta",Advice="Elegí la carpeta principal de Fightcade: debe contener Fightcade2.exe y emulator\\fbneo\\fcadefbneo.exe.",RomStatus="No comprobada",BackupStatus="No comprobado",LauncherStatus="No encontrado",LauncherVersion="No disponible",EmulatorVersion="No disponible",InstallationType="Sin determinar",ProtocolRoute=GlobalRoute()};
        try {
            r.Root=Normalize(value);
            r.OwnerRoot=GenZeroOwner(r.Root);
            if(r.OwnerRoot!=null) {r.State="genzero";r.InstallationType="GenZero · copia protegida";r.Title="Fightcade de GenZero · no se modifica";r.Advice="Esta copia usa la integración de GenZero. Aplicar y Restaurar están bloqueados aquí. Elegí la instalación independiente de Fightcade original para este parche y abrí cada copia desde su propio acceso. Sus perfiles y la asociación de Windows se conservan.";r.LauncherStatus="Administrado por GenZero";return r;}
            if(Backup(r.Root).Length>=260) {r.State="path_limit";r.Title="La ruta es demasiado larga para este aplicador";r.Advice="Elegí una instalación independiente en una ruta más corta. La ruta del respaldo debe tener menos de 260 caracteres. No se modificará esta carpeta.";return r;}
            if(LinkedPath(r.Root)) {r.State="linked";r.Title="Carpeta o emulador enlazado · elegí la ruta física";r.Advice="Se detectó una unión o enlace en la ruta. Para preservar copias compartidas con GenZero, no se aplicará ni restaurará desde aquí. Elegí la carpeta física independiente de Fightcade original.";return r;}
            string launcher=Path.Combine(r.Root,"Fightcade2.exe");
            string electron=Path.Combine(r.Root,"fc2-electron","fc2-electron.exe");
            r.Launcher=launcher;
            if(File.Exists(launcher)) {
                r.LauncherVersion=VersionOf(launcher);
                string vf=Path.Combine(r.Root,"VERSION.txt");
                if(File.Exists(vf)&&new FileInfo(vf).Length<4096) r.LauncherVersion=File.ReadAllText(vf).Trim()+" (VERSION.txt local)";
                string app=Path.Combine(r.Root,"fc2-electron","resources","app","lib","main.js");
                r.LauncherKnown=Hash(launcher)==Reference.Launcher && File.Exists(electron) && Hash(electron)==Reference.Electron && File.Exists(app) && Hash(app)==Reference.App;
                r.LauncherStatus=r.LauncherKnown?"Archivos de arranque reconocidos: referencia 2.1.45":"Archivos de arranque distintos o incompletos: requieren revisión";
            }
            if(!File.Exists(Exe(r.Root))) return r;
            r.InstallationType="Fightcade original · instalación independiente";
            r.EmulatorVersion=VersionOf(Exe(r.Root)); r.EmulatorHash=Hash(Exe(r.Root));
            bool original=r.EmulatorHash==Original, patched=r.EmulatorHash==Patched, older=r.EmulatorHash==OldPatched||r.EmulatorHash==V10;
            string bp=Backup(r.Root); bool backup=File.Exists(bp), backupOK=backup && Hash(bp)==Original;
            r.BackupStatus=backup?(backupOK?"Original verificado":"Respaldo distinto: se conserva") :"Sin respaldo; se creará al aplicar";
            string rp=RomPath(r.Root); bool rom=File.Exists(rp), romOK=rom && UserRom.Valid(rp);
            r.RomStatus=rom?(romOK?"umk3u.zip correcta, en roms\\megadrive":"Otra umk3u.zip. Movela a una carpeta segura antes de aplicar") :"Falta umk3u.zip. Al aplicar, elegí tu .bin original de Genesis USA";
            if(!original&&!patched&&!older) { r.State="unknown"; r.Title="FBNeo no compatible con este parche"; r.Advice="El emulador es distinto del original y del parche conocidos. Puede ser una actualización u otra modificación. Este parche necesita adaptación y pruebas para ese binario; no se puede resolver sólo cambiando el launcher. No se modificará."; return r; }
            if(!r.LauncherKnown) { r.State="launcher";r.Title="Revisar el launcher de Fightcade";r.Advice="FBNeo es compatible, pero los archivos de arranque no coinciden con la referencia 2.1.45. Puede ser otra versión o una instalación incompleta. No se aplicará hasta revisar esta combinación; no se recomienda actualizar o bajar de versión a ciegas.";return r; }
            r.CanRestore=(patched||older)&&backupOK;
            if(backup&&!backupOK) { r.State="backup";r.Title="El respaldo original es diferente";r.Advice="El respaldo existente no coincide con el original esperado. Se conserva; no se habilita la aplicación ni la restauración.";return r; }

            r.CanApply=true;
            if(older) {r.State="upgrade";r.Title="Parche anterior · actualizar corrección exclusiva de UMK3";r.Advice="Actualiza a v11: limita CPU/audio y ventanas a UMK3. Los demás juegos vuelven a las rutinas oficiales. Usá tu propia ROM USA. Ambos jugadores deben usar la misma versión.";}
            else if(patched) { r.State="active";r.Title="Parche v11 activo · corrección exclusiva de UMK3";r.Advice=romOK?"Launcher reconocido, FBNeo parcheado y ROM correcta. No necesitás reaplicar. Podés restaurar el original si hay respaldo verificado.":"FBNeo ya tiene v11. Para agregar tu ROM, guardá cualquier ZIP incompatible fuera de la carpeta y pulsá Aplicar parche."; }
            else { r.State="compatible";r.Title="Compatible · listo para aplicar";r.Advice=backupOK?"FBNeo volvió al original y hay un respaldo válido. El parche puede haberse perdido por una actualización o una restauración. Podés reaplicar el mismo parche; no se puede determinar la causa sólo con estos archivos.":"Launcher reconocido y FBNeo original exacto. Se creará un respaldo y se aplicará CPU/audio y la corrección exclusiva de UMK3 v11."; }
        } catch(Exception e) { r.State="error";r.Title="No se pudo comprobar esta carpeta";r.Advice=e.Message+". Revisá la ruta y el acceso a los archivos.";r.CanApply=r.CanRestore=false; }
        return r;
    }
    public static bool EmulatorRunning(string root) {
        string target=Exe(root);
        foreach(var p in Process.GetProcessesByName("fcadefbneo")) using(p) {
            try { if(String.Equals(p.MainModule.FileName,target,StringComparison.OrdinalIgnoreCase))return true; }
            catch { return true; }
        }
        return false;
    }
    public static int Apply(string root, bool restore, Action<string> progress,string image=null) {return ScopedPatch.Apply(root,restore,progress,image);}
    public static List<string> DefaultRoots() {
        var paths=new List<string>();
        foreach(var f in new[]{Environment.SpecialFolder.MyDocuments,Environment.SpecialFolder.DesktopDirectory,Environment.SpecialFolder.LocalApplicationData,Environment.SpecialFolder.ProgramFiles,Environment.SpecialFolder.ProgramFilesX86}) paths.Add(Environment.GetFolderPath(f));
        string user=Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        paths.Insert(0,Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),"Fightcade"));
        paths.Add(Path.Combine(user,"Downloads"));paths.Add(Path.Combine(user,"OneDrive","Documents"));paths.Add(@"C:\Fightcade");paths.Add(@"C:\Games");
        paths.Add(AppDomain.CurrentDomain.BaseDirectory);paths.Add(Environment.CurrentDirectory);
        foreach(var hive in new[]{Registry.CurrentUser,Registry.LocalMachine})foreach(var key in new[]{@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall",@"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall"}) {
            try { using(var k=hive.OpenSubKey(key)) {if(k==null)continue;foreach(string sub in k.GetSubKeyNames())using(var s=k.OpenSubKey(sub)) {
                if(s==null)continue;string name=Convert.ToString(s.GetValue("DisplayName"));
                if(name.IndexOf("fightcade",StringComparison.OrdinalIgnoreCase)>=0) {string loc=Convert.ToString(s.GetValue("InstallLocation"));if(!String.IsNullOrWhiteSpace(loc))paths.Insert(0,loc);}
            }} }catch { }
        }
        try { using(var k=Registry.ClassesRoot.OpenSubKey(@"fcade\shell\open\command")) {
            string cmd=k==null?"":Convert.ToString(k.GetValue(null));
            if(cmd.StartsWith("\"")) {int end=cmd.IndexOf('"',1);if(end>1)paths.Insert(0,Path.GetDirectoryName(cmd.Substring(1,end-1)));}
        }}catch { }
        return paths.Where(x=>!String.IsNullOrWhiteSpace(x)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
    }
    public static ScanReport Scan(IEnumerable<string> roots,int depth,int limit,CancellationToken token,Action<string> progress) {
        var report=new ScanReport();var visited=new HashSet<string>(StringComparer.OrdinalIgnoreCase);var hits=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var queue=new Queue<Tuple<string,int>>();foreach(string root in roots)queue.Enqueue(Tuple.Create(root,0));
        while(queue.Count>0) {
            if(token.IsCancellationRequested){report.Cancelled=true;break;}
            if(report.Visited>=limit){report.Limited=true;break;}
            var item=queue.Dequeue();string p;
            try {
                p=Path.GetFullPath(item.Item1); if(!visited.Add(p)||!Directory.Exists(p))continue;
                if((File.GetAttributes(p)&FileAttributes.ReparsePoint)!=0){report.Skipped++;continue;}
                report.Visited++;if(report.Visited%16==1)progress("Buscando · "+report.Visited+" carpetas revisadas\r\n"+p);
                if(File.Exists(Exe(p))) {if(hits.Add(p))report.Found.Add(p);continue;}
                if(item.Item2>=depth)continue;
                // Avoid traversing emulator internals, caches and large project/vendor trees.
                foreach(string child in Directory.GetDirectories(p)) {
                    string n=Path.GetFileName(child);
                    if(n.StartsWith(".")||new[]{"node_modules","Windows","AppData","01_FUENTES","02_AVANCE_E_INVESTIGACION","04_HERRAMIENTAS","06_ARCHIVO","07_BASE_Y_REFERENCIAS","cache","qa","vendor","build"}.Contains(n,StringComparer.OrdinalIgnoreCase))continue;
                    if(queue.Count>=limit*2){report.Limited=true;break;}
                    queue.Enqueue(Tuple.Create(child,item.Item2+1));
                }
            } catch {report.Skipped++;}
        }
        return report;
    }
}

sealed class InstallChoice {
    public string Path;public bool GenZero;
    public InstallChoice(string path){Path=path;GenZero=Engine.GenZeroOwner(path)!=null;}
    public override string ToString(){return (GenZero?"GenZero · protegida  |  ":"Fightcade original  |  ")+Path;}
}

public sealed class MainForm:Form {
    readonly Color bg=Color.FromArgb(20,23,29), card=Color.FromArgb(32,37,46), ink=Color.FromArgb(239,241,245), muted=Color.FromArgb(174,184,200), gold=Color.FromArgb(242,190,83);
    TextBox path,details; ComboBox found; Label state,advice,activity,patchBadge; ProgressBar bar; Button auto,browse,deep,check,apply,restore,cancel,open,copy,download,save,code,launch,access; PreflightResult lastPreflight; string lastOperation="none",lastError="none"; Inspection current; CancellationTokenSource cancellation; bool busy,applying; string lastReport="";int validationId;
    public MainForm(string initial) {
        Text="UMK3 · Aplicador de parche para Fightcade · v14.1";ClientSize=new Size(920,800);MinimumSize=new Size(936,839);StartPosition=FormStartPosition.CenterScreen;
        BackColor=bg;ForeColor=ink;Font=new Font("Segoe UI",10);AutoScaleMode=AutoScaleMode.None;
        using(var s=Assembly.GetExecutingAssembly().GetManifestResourceStream("umk3.ico"))Icon=new Icon(s);
        var layout=new TableLayoutPanel {Dock=DockStyle.Fill,Padding=new Padding(28,18,28,18),ColumnCount=1,RowCount=13};Controls.Add(layout);
        int[] heights={38,26,32,44,40,32,42,42,184,74,16,44,44};foreach(int n in heights)layout.RowStyles.Add(new RowStyle(SizeType.Absolute,n));
        layout.Controls.Add(Label("UMK3  /  FIGHTCADE",19,gold),0,0);
        layout.Controls.Add(Label("Aplicador v14.1 · misma corrección UMK3 v11 · otros juegos originales",10,muted),0,1);
        layout.Controls.Add(Label("1   Encontrá tu instalación",12,ink),0,2);
        var findRow=Row(); auto=Button("Buscar automáticamente",190,()=>StartScan(null));browse=Button("Examinar…",120,ChooseFolder);deep=Button("Escanear carpeta…",160,()=>ChooseScan());cancel=Button("Detener búsqueda",154,()=>{if(cancellation!=null)cancellation.Cancel();});cancel.Enabled=false;findRow.Controls.AddRange(new Control[]{auto,browse,deep,cancel});layout.Controls.Add(findRow,0,3);
        path=new TextBox {Dock=DockStyle.Fill,BackColor=card,ForeColor=ink,BorderStyle=BorderStyle.FixedSingle,AccessibleName="Carpeta principal de Fightcade"};
        path.TextChanged+=(s,e)=>{current=null;lastPreflight=null;patchBadge.Text="Código pendiente de comprobar";lastOperation=lastError="none";validationId++;apply.Enabled=restore.Enabled=open.Enabled=copy.Enabled=save.Enabled=code.Enabled=launch.Enabled=access.Enabled=false;lastReport="";state.ForeColor=gold;state.Text="Comprobá la carpeta seleccionada";details.Text="Carpeta pendiente de comprobar.\r\nLa instalación anterior ya no está seleccionada.\r\nNecesita Fightcade2.exe y emulator\\fbneo\\fcadefbneo.exe.";advice.Text="Usá Comprobar para verificar la compatibilidad antes de aplicar.";};
        var pathRow=new TableLayoutPanel {Dock=DockStyle.Fill,ColumnCount=2};pathRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));pathRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,126));pathRow.Controls.Add(path,0,0);check=Button("Comprobar",120,()=>ValidatePath());pathRow.Controls.Add(check,1,0);layout.Controls.Add(pathRow,0,4);
        found=new ComboBox {Dock=DockStyle.Fill,DropDownStyle=ComboBoxStyle.DropDownList,BackColor=card,ForeColor=ink,AccessibleName="Instalaciones encontradas"};found.SelectedIndexChanged+=(s,e)=>{var choice=found.SelectedItem as InstallChoice;if(choice!=null){path.Text=choice.Path;if(!busy)ValidatePath();}};layout.Controls.Add(found,0,5);
        var downloadRow=Row();download=Button("Descargar Fightcade 2…",205,ChooseDownload);downloadRow.Controls.Add(download);downloadRow.Controls.Add(new Label {Text="Si falta el original · versión comprobada con este parche",ForeColor=muted,AutoSize=true,Margin=new Padding(0,11,0,0)});layout.Controls.Add(downloadRow,0,6);
        state=Label("2   Comprobación de compatibilidad",12,gold);layout.Controls.Add(state,0,7);
        details=new TextBox {Dock=DockStyle.Fill,ReadOnly=true,Multiline=true,ScrollBars=ScrollBars.Vertical,BackColor=card,ForeColor=ink,BorderStyle=BorderStyle.None,AccessibleName="Detalle de compatibilidad",Text="Necesitás una instalación de Fightcade con Fightcade2.exe y emulator\\fbneo\\fcadefbneo.exe.\r\nUsá Ultimate Mortal Kombat 3 de Genesis USA original (.bin de 4 MiB). No modifiques la ROM.\r\nLa búsqueda sólo lee carpetas; no aplica cambios automáticamente."};layout.Controls.Add(details,0,8);
        advice=Label("",10,muted);layout.Controls.Add(advice,0,9);
        bar=new ProgressBar {Dock=DockStyle.Fill,Height=8,Style=ProgressBarStyle.Blocks,MarqueeAnimationSpeed=35};layout.Controls.Add(bar,0,10);
        var buttons=Row();apply=Button("Aplicar parche",155,()=>RunPatch(false));apply.BackColor=gold;apply.ForeColor=Color.Black;restore=Button("Restaurar original",154,()=>RunPatch(true));open=Button("Abrir carpeta",130,()=>{if(current!=null)Process.Start("explorer.exe",current.Root);});copy=Button("Copiar diagnóstico",160,CopyDiagnostic);save=Button("Guardar diagnóstico…",180,SaveDiagnostic);code=Button("Copiar código",140,CopyCode);
        launch=Button("Abrir verificado",160,OpenVerified);access=Button("Crear acceso…",155,CreateAccess);buttons.Controls.AddRange(new Control[]{apply,restore,open,launch,access});layout.Controls.Add(buttons,0,11);
        var supportRow=Row();supportRow.Controls.AddRange(new Control[]{copy,save,code});patchBadge=new Label {Text="Código pendiente de comprobar",AutoSize=true,ForeColor=muted,Font=new Font("Segoe UI",9),Margin=new Padding(0,11,0,0)};supportRow.Controls.Add(patchBadge);layout.Controls.Add(supportRow,0,12);
        apply.Enabled=restore.Enabled=open.Enabled=copy.Enabled=save.Enabled=code.Enabled=launch.Enabled=access.Enabled=false;
        activity=Label("",9,muted);activity.Dock=DockStyle.Bottom;activity.Height=34;activity.Padding=new Padding(28,0,28,0);Controls.Add(activity);activity.BringToFront();
        FormClosing+=(s,e)=>{if(applying){e.Cancel=true;MessageBox.Show(this,"Esperá a que termine la aplicación y la verificación.");}else if(busy){e.Cancel=true;if(cancellation!=null)cancellation.Cancel();}};
        Shown+=(s,e)=>{if(initial!=null){path.Text=initial;ValidatePath();}else StartScan(null);};
    }
    Label Label(string text,int size,Color color) {return new Label {Text=text,Dock=DockStyle.Fill,ForeColor=color,Font=new Font("Segoe UI",size,size>=12?FontStyle.Bold:FontStyle.Regular),AutoEllipsis=true,TextAlign=ContentAlignment.MiddleLeft};}
    FlowLayoutPanel Row(){return new FlowLayoutPanel {Dock=DockStyle.Fill,WrapContents=false,Margin=Padding.Empty};}
    Button Button(string text,int width,Action action) {var b=new Button {Text=text,Width=width,Height=34,Font=new Font("Segoe UI",9),FlatStyle=FlatStyle.Flat,BackColor=card,ForeColor=ink,Margin=new Padding(0,3,10,3),Cursor=Cursors.Hand};b.FlatAppearance.BorderColor=Color.FromArgb(69,78,94);b.Click+=(s,e)=>action();return b;}
    void Busy(bool value,bool scan) {
        busy=value;launch.Enabled=!value&&current!=null&&VerifiedAccess.Check(current.Root).Ready;access.Enabled=!value&&current!=null&&VerifiedAccess.CanCreate(current.Root);foreach(var c in new Control[]{path,auto,browse,deep,check,found,download})c.Enabled=!value;
        cancel.Enabled=value&&scan;open.Enabled=copy.Enabled=save.Enabled=code.Enabled=!value&&current!=null;apply.Enabled=!value&&current!=null&&current.CanApply&&(lastPreflight==null||lastPreflight.Allowed);restore.Enabled=!value&&current!=null&&current.CanRestore;
        bar.Style=value?ProgressBarStyle.Marquee:ProgressBarStyle.Blocks;bar.Value=value?0:100;
    }
    void ChooseFolder(){using(var d=new FolderBrowserDialog {Description="Elegí la carpeta de Fightcade que contiene emulator. También podés elegir emulator o fbneo: se reconocerá la carpeta principal.",ShowNewFolderButton=false})if(d.ShowDialog(this)==DialogResult.OK){path.Text=d.SelectedPath;ValidatePath();}}
    void ChooseScan(){using(var d=new FolderBrowserDialog {Description="Buscar instalaciones dentro de esta carpeta (hasta 5 niveles, sin seguir uniones ni enlaces).",ShowNewFolderButton=false})if(d.ShowDialog(this)==DialogResult.OK)StartScan(d.SelectedPath);}
    void ChooseDownload(){if(busy)return;using(var d=new DownloadForm())if(d.ShowDialog(this)==DialogResult.OK){if(d.InstalledRoot!=null){path.Text=d.InstalledRoot;ValidatePath();}else StartScan(null);}}
    async void StartScan(string root) {
        if(busy)return;Busy(true,true);cancellation=new CancellationTokenSource();current=null;lastPreflight=null;patchBadge.Text="Código pendiente de comprobar";found.Items.Clear();state.Text="Buscando instalaciones…";advice.Text="Podés detener la búsqueda y elegir la carpeta con Examinar. No se siguen enlaces ni uniones.";
        var progress=new Progress<string>(x=>{activity.Text=x.Replace("\r\n"," · ");});
        try {
            var report=await Task.Run(()=>Engine.Scan(root==null?Engine.DefaultRoots():new[]{root}.ToList(),root==null?3:5,10000,cancellation.Token,x=>((IProgress<string>)progress).Report(x)));
            foreach(var choice in report.Found.Select(p=>new InstallChoice(p)).OrderBy(c=>c.GenZero))found.Items.Add(choice);
            activity.Text=String.Format("{0} carpetas · {1} instalaciones · {2} omitidas{3}{4}",report.Visited,report.Found.Count,report.Skipped,report.Cancelled?" · búsqueda detenida":"",report.Limited?" · límite alcanzado":"");
            Busy(false,false);
            if(found.Items.Count>0){found.SelectedIndex=0;}
            else {state.Text="No se encontró una instalación en el alcance revisado";advice.Text="Si no tenés Fightcade original, usá Descargar Fightcade 2. Si ya está instalado, elegí Examinar o Escanear carpeta. Se mantiene separado de GenZero.";}
        } catch(Exception e){Busy(false,false);state.Text="No se completó la búsqueda";advice.Text=e.Message;}
        finally{cancellation.Dispose();cancellation=null;}
    }
    async void ValidatePath() {
        if(busy||String.IsNullOrWhiteSpace(path.Text))return;
        int id=++validationId;string selected=path.Text;Busy(true,false);state.Text="Comprobando archivos y compatibilidad…";
        var r=await Task.Run(()=>Engine.Inspect(selected));
        if(id==validationId) {current=r;ShowInspection(r);}
        Busy(false,false);
    }
    void ShowInspection(Inspection r) {
        state.Text=r.Title;
        state.ForeColor=r.CanApply?Color.FromArgb(130,220,170):gold;
        advice.Text=r.Advice;open.Enabled=Directory.Exists(r.Root);copy.Enabled=save.Enabled=code.Enabled=true;lastPreflight=Support.Preflight(r.Root,false);
        string emu=r.EmulatorHash==Engine.Patched?"parche v11 activo":(r.EmulatorHash==Engine.OldPatched||r.EmulatorHash==Engine.V10)?"parche anterior compatible · actualizable":r.EmulatorHash==Engine.Original?"original compatible":"requiere revisión";
        details.Text="Tipo: "+r.InstallationType+"\r\nCarpeta: "+r.Root+"\r\nLauncher: "+r.LauncherVersion+"\r\n"+r.LauncherStatus+"\r\nFBNeo: "+r.EmulatorVersion+" · "+emu+"\r\nROM: "+r.RomStatus+"\r\nRespaldo: "+r.BackupStatus+"\r\n\r\nRuta de enlaces fcade en Windows (sólo lectura): "+r.ProtocolRoute+"\r\nAbrí cada copia con su propio acceso. El aplicador no cambia esta asociación ni consulta actualizaciones en Internet.";
        if(r.State=="genzero") details.Text="Tipo: GenZero · copia protegida\r\nCarpeta: "+r.Root+"\r\nLauncher, emulador y perfiles: administrados por GenZero.\r\nEste parche v11 corresponde al Fightcade original independiente.\r\nGenZero se abre desde su propio acceso.\r\n\r\nRuta de enlaces fcade en Windows (sólo lectura): "+r.ProtocolRoute+"\r\nEl aplicador no cambia esta asociación ni modifica la copia de GenZero.";
        bool romOK=r.RomStatus!=null&&r.RomStatus.StartsWith("umk3u.zip correcta",StringComparison.Ordinal);
        if(r.State=="active")state.Text=romOK?"Listo para jugar · corrección UMK3 v11 activa":"Parche UMK3 v11 activo · revisá tu ROM USA";
        else if(r.State=="compatible")state.Text="Corrección no activa · emulador oficial detectado";
        details.Text+="\r\n\r\nCódigo para comparar con el otro jugador: "+Support.Code(r)+"\r\nAplicador: v14.1 · corrección instalada: "+(r.EmulatorHash==Engine.Patched?"UMK3 v11":"ver estado anterior")+"\r\nLa versión del rival no se detecta automáticamente.";
        if(r.State!="genzero")details.Text+="\r\nAntes de instalar: "+(lastPreflight.Allowed?"archivos accesibles y espacio disponible; los permisos de carpeta se confirman al aplicar":"requiere atención")+"\r\n"+String.Join("\r\n",lastPreflight.Issues.Select(Support.Explain));
        details.Text+="\r\nRepeticiones de otros juegos: rutinas oficiales con UMK3 v11. El aplicador no ejecuta ni certifica una repetición concreta.";
        if(lastPreflight.Issues.Count>0&&r.CanApply)advice.Text=Support.Explain(lastPreflight.Issues[0]);
        lastReport=Support.Json(r.Root,lastOperation,lastError);
        launch.Enabled=VerifiedAccess.Check(r.Root).Ready;access.Enabled=VerifiedAccess.CanCreate(r.Root);
        patchBadge.Text="Código: "+Support.Code(r);
        apply.Text=r.State=="active"?"Reinstalar parche":"Aplicar parche";
    }
    void OpenVerified(){if(busy||current==null)return;try{Monitoring.Open(current.Root);activity.Text="Abriendo Fightcade con verificación previa y vigilancia de cambios. No se reinstala automáticamente.";}catch(Exception e){current=Engine.Inspect(current.Root);ShowInspection(current);advice.Text=e.Message;}}
    void CreateAccess(){
        if(busy||current==null)return;
        using(var d=new SaveFileDialog {Title="Crear acceso con comprobación previa",InitialDirectory=Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),FileName="Fightcade UMK3 verificado.lnk",Filter="Acceso directo (*.lnk)|*.lnk",DefaultExt="lnk",AddExtension=true,DereferenceLinks=false,OverwritePrompt=false}){
            if(d.ShowDialog(this)!=DialogResult.OK)return;
            try{VerifiedAccess.Create(current.Root,d.FileName);activity.Text="Acceso creado. Usa una copia estable del verificador; podés mover o borrar el aplicador descargado.";}
            catch(Exception e){advice.Text="No se creó el acceso: "+e.Message;}
        }
    }
    void CopyCode(){if(busy||current==null)return;try{Clipboard.SetText(Support.Code(current));activity.Text="Código del parche copiado para comparar entre jugadores.";}catch(Exception){MessageBox.Show(this,"No se pudo copiar el código. Podés leerlo junto a este botón.");}}
    void CopyDiagnostic(){if(busy||current==null)return;try{lastReport=Support.Json(current.Root,lastOperation,lastError);Clipboard.SetText(lastReport);activity.Text="Diagnóstico copiado sin rutas ni datos personales. No se envió a nadie.";}catch(Exception){MessageBox.Show(this,"No se pudo copiar. Probá Guardar diagnóstico.");}}
    void SaveDiagnostic(){
        if(busy||current==null)return;
        using(var d=new SaveFileDialog {Title="Guardar diagnóstico para compartir",FileName="Diagnostico-UMK3.json",Filter="Diagnóstico JSON (*.json)|*.json",DefaultExt="json",AddExtension=true,OverwritePrompt=true}){
            if(d.ShowDialog(this)!=DialogResult.OK)return;
            try{lastReport=Support.Json(current.Root,lastOperation,lastError);File.WriteAllText(d.FileName,lastReport,new UTF8Encoding(false));activity.Text="Diagnóstico guardado sin rutas ni datos personales. No se subió ni envió automáticamente.";}
            catch(Exception){MessageBox.Show(this,"No se pudo guardar el diagnóstico. Elegí una carpeta con permiso de escritura.");}
        }
    }

    async void RunPatch(bool restoring) {
        if(busy||current==null)return;string root=current.Root;var pre=Support.Preflight(root,restoring);if(!pre.Allowed){advice.Text=String.Join("\r\n",pre.Issues.Select(Support.Explain));lastOperation=restoring?"restore_failed":"apply_failed";lastError="operation_blocked";lastReport=Support.Json(root,lastOperation,lastError);return;}
        if(MessageBox.Show(this,(restoring?"Restaurar el emulador original verificado. La ROM y los ajustes se conservan.":"Usá Ultimate Mortal Kombat 3 (USA) de Sega Genesis, original y sin modificar (.bin de 4 MiB). No uses Modern ni otra región.\r\n\r\nSi umk3u.zip ya es válido, dejalo como está. Si falta, elegí tu .bin. El parche modifica FBNeo y guarda su respaldo. No modifica tu ROM.\r\n\r\nAmbos jugadores necesitan la misma corrección v11. Cerrá FBNeo antes de continuar.")+"\r\n\r\nCarpeta: "+root,restoring?"Restaurar original":"Aplicar corrección exclusiva v11",MessageBoxButtons.OKCancel,MessageBoxIcon.Information)!=DialogResult.OK)return;
        string image = null;
        if (!restoring && !UserRom.Select(this, root, out image)) return;
        applying=true;Busy(true,false);state.Text=restoring?"Restaurando…":"Aplicando el parche…";advice.Text="No cierres esta ventana hasta que termine la verificación.";
        var progress=new Progress<string>(x=>activity.Text=x);
        string outcome;
        try {await Task.Run(()=>Engine.Apply(root,restoring,x=>((IProgress<string>)progress).Report(x),image));lastOperation=restoring?"restore_completed":"apply_completed";lastError="none";outcome=restoring?"Original restaurado y verificado. ROM y configuración conservadas.":"Parche exclusivo de UMK3 y ROM verificados. Otros juegos usan rutinas originales. Ambos jugadores de UMK3 necesitan v11.";}
        catch(Exception e) {lastOperation=restoring?"restore_failed":"apply_failed";lastError=Support.ErrorCode(e);outcome="No se completó la operación: "+e.Message+" Podés volver a comprobar y reintentar; el diagnóstico indica el estado actual de cada componente.";}
        current=await Task.Run(()=>Engine.Inspect(root));ShowInspection(current);advice.Text=outcome;lastReport=Support.Json(root,lastOperation,lastError);activity.Text="Comprobación final terminada";applying=false;Busy(false,false);
    }
}
static class Program {
    static string Json(object x){return new JavaScriptSerializer().Serialize(x);}
    [STAThread] static int Main(string[] args) {
        try {
            if(args.Length>0&&new[]{"--watch","--launch-check","--create-shortcut","--diagnose","--preflight","--inspect","--scan","--apply","--restore","--download","--install"}.Contains(args[0])) {
                Console.SetOut(new StreamWriter(Console.OpenStandardOutput(),new UTF8Encoding(false)) {AutoFlush=true});
                Console.SetError(new StreamWriter(Console.OpenStandardError(),new UTF8Encoding(false)) {AutoFlush=true});
            }
            if(args.Length==2&&args[0]=="--launch-check"){Console.WriteLine(Json(VerifiedAccess.Check(args[1])));return 0;}
            if((args.Length==3||args.Length==4)&&args[0]=="--create-shortcut"){Console.WriteLine(VerifiedAccess.Create(args[1],args[2],args.Length==4?args[3]:null));return 0;}
            if(args.Length==2&&args[0]=="--watch"){
                Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);Monitoring.Run(args[1]);return 0;
            }
            if(args.Length==2&&args[0]=="--launch"){
                Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
                try{VerifiedAccess.Start(args[1]);}
                catch(Exception e){var form=new MainForm(args[1]);form.Shown+=(sender,eventArgs)=>MessageBox.Show(form,"Fightcade no se abrió. "+e.Message+"\r\n\r\nComprobá la instalación y aplicá la corrección si corresponde.","Acceso verificado",MessageBoxButtons.OK,MessageBoxIcon.Information);Application.Run(form);return 2;}
                Monitoring.Run(args[1]);return 0;
            }
            if(args.Length==2&&args[0]=="--diagnose"){Console.WriteLine(Support.Json(args[1],"none","none"));return 0;}
            if(args.Length==2&&args[0]=="--preflight"){Console.WriteLine(Json(Support.Preflight(args[1],false)));return 0;}
            if(args.Length==2&&args[0]=="--inspect") {Console.WriteLine(Json(Engine.Inspect(args[1])));return 0;}
            if(args.Length==2&&args[0]=="--scan") {Console.WriteLine(Json(Engine.Scan(new[]{args[1]},5,10000,CancellationToken.None,x=>{})));return 0;}
            if(args.Length==2&&args[0]=="--download") {Console.WriteLine(Json(DownloadService.Download(args[1],CancellationToken.None,p=>Console.Error.WriteLine(p.Message))));return 0;}
            if((args.Length==3||args.Length==4)&&args[0]=="--install") {Console.WriteLine(Json(InstallationService.Install(args[1],args[2],CancellationToken.None,p=>Console.Error.WriteLine(p),args.Length==4?args[3]:null)));return 0;}
            if(args.Length==3&&args[0]=="--apply")return Engine.Apply(args[1],false,x=>Console.WriteLine(x),args[2]);
            if(args.Length==2&&(args[0]=="--apply"||args[0]=="--restore")) {return Engine.Apply(args[1],args[0]=="--restore",x=>Console.WriteLine(x));}
            Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
            if(args.Length==1&&args[0]=="--download-window"){Application.Run(new DownloadForm());return 0;}
            Application.Run(new MainForm(args.Length==2&&args[0]=="--preview"?args[1]:null));return 0;
        }catch(Exception e){if(args.Length==0||(args.Length>0&&(args[0]=="--preview"||args[0]=="--download-window")))MessageBox.Show(e.Message,"No se pudo abrir el aplicador",MessageBoxButtons.OK,MessageBoxIcon.Error);else Console.Error.WriteLine(e.Message);return 1;}
    }
}
