using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using System.Drawing;
using System.Windows.Forms;

public sealed class InstallResult {
    public string Root, State, EmulatorHash;public int ArchiveEntries;public bool PatchApplied;
}
public static class InstallationService {
    public static string TarPath {get {return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System),"tar.exe");}}
    public static string ValidateTarget(string destination) {
        string full=Path.GetFullPath(destination.Trim().Trim('"')).TrimEnd(Path.DirectorySeparatorChar);
        if(Directory.Exists(full)||File.Exists(full))throw new IOException("La carpeta de destino ya existe. Elegí una carpeta NUEVA; no se reemplazan instalaciones ni archivos existentes.");
        var parent=Directory.GetParent(full);if(parent==null||!parent.Exists)throw new IOException("La carpeta contenedora debe existir. Elegí otra ubicación.");
        for(var d=parent;d!=null;d=d.Parent) {
            if((d.Attributes&FileAttributes.ReparsePoint)!=0)throw new IOException("La ruta contiene una unión o enlace. Elegí una ubicación física independiente.");
            if(Engine.GenZeroOwner(d.FullName)!=null)throw new IOException("Esta ubicación pertenece a GenZero. Elegí una carpeta fuera de su instalación.");
        }
        // The pinned official archive's longest entry has 89 characters. Keep
        // staging and destination inside the limits of the unchanged v06 helper.
        if(full.Length+91>=260||Path.Combine(parent.FullName,".fc2-inst-"+new string('0',12)).Length+91>=260)throw new IOException("La ruta es demasiado larga. Elegí una carpeta más corta, por ejemplo Documentos\\Fightcade-UMK3.");
        return full;
    }
    static string RunTar(string arguments,CancellationToken token) {
        token.ThrowIfCancellationRequested();
        var start=new ProcessStartInfo(TarPath,arguments){UseShellExecute=false,CreateNoWindow=true,WindowStyle=ProcessWindowStyle.Hidden,RedirectStandardOutput=true,RedirectStandardError=true};
        using(var p=Process.Start(start)) {
            var output=p.StandardOutput.ReadToEndAsync();var errors=p.StandardError.ReadToEndAsync();var watch=Stopwatch.StartNew();
            while(!p.WaitForExit(100)) {
                if(token.IsCancellationRequested||watch.Elapsed.TotalMinutes>10) {
                    try{p.Kill();}catch{}p.WaitForExit();token.ThrowIfCancellationRequested();throw new IOException("La preparación tardó demasiado y se detuvo.");
                }
            }
            token.ThrowIfCancellationRequested();string text=output.GetAwaiter().GetResult();string error=errors.GetAwaiter().GetResult();
            if(p.ExitCode!=0)throw new IOException("No se pudieron preparar los archivos de Fightcade: "+error);
            return text;
        }
    }
    static void ValidateEntries(string[] entries) {
        if(entries.Length!=1508)throw new InvalidDataException("El contenido del instalador no coincide con el paquete comprobado.");
        foreach(string name in entries) {
            if(name.Length>89||Path.IsPathRooted(name)||name.Contains(":")||name.Split('/','\\').Any(part=>part=="..")||name==".umk3-stage")throw new InvalidDataException("Se encontró una ruta no admitida dentro del instalador.");
        }
    }
    static bool NoLinks(string directory) {
        foreach(string p in Directory.GetFileSystemEntries(directory)) {
            var a=File.GetAttributes(p);if((a&FileAttributes.ReparsePoint)!=0)return false;
            if((a&FileAttributes.Directory)!=0&&!NoLinks(p))return false;
        }
        return true;
    }
    static void CleanPrivateStage(string stage,string parent,string ownership) {
        if(!Directory.Exists(stage))return;
        string absolute=Path.GetFullPath(stage);string marker=Path.Combine(absolute,".umk3-stage");
        if(Path.GetDirectoryName(absolute)!=parent||!Path.GetFileName(absolute).StartsWith(".fc2-inst-",StringComparison.Ordinal)||!File.Exists(marker)||File.ReadAllText(marker)!=ownership||(File.GetAttributes(absolute)&FileAttributes.ReparsePoint)!=0||!NoLinks(absolute))throw new IOException("Se conserva la carpeta de preparación para revisión: "+stage);
        // All paths are bounded by this newly created, owned directory. Never
        // remove an installed target or follow a reparse point during cleanup.
        Directory.Delete(absolute,true);
    }
    public static InstallResult Install(string package,string destination,CancellationToken token,Action<string> progress,string image=null) {
        token.ThrowIfCancellationRequested();ValidateTarget(destination);
        // Keep the verified package read-locked until extraction finishes, so it
        // cannot be replaced between the SHA256 check and the archive reader.
        using(var locked=new FileStream(package,FileMode.Open,FileAccess.Read,FileShare.Read))return InstallLocked(package,destination,token,progress,image);
    }
    static InstallResult InstallLocked(string package,string destination,CancellationToken token,Action<string> progress,string image=null) {
        token.ThrowIfCancellationRequested();string target=ValidateTarget(destination);
        if(!File.Exists(TarPath))throw new IOException("Esta opción necesita tar incluido en Windows 10/11. Podés usar la instalación manual del paquete descargado.");
        progress("1/5 · Verificando el instalador oficial…");
        if(!File.Exists(package)||new FileInfo(package).Length!=DownloadService.Size||Engine.Hash(package)!=DownloadService.Sha256)throw new InvalidDataException("El instalador no coincide con el archivo oficial comprobado. Descargalo de nuevo.");
        token.ThrowIfCancellationRequested();
        string listing=RunTar("-tf \""+package+"\"",token);
        string[] entries=listing.Split('\n').Select(x=>x.TrimEnd('\r')).Where(x=>x.Length>0).ToArray();ValidateEntries(entries);
        string parent=Directory.GetParent(target).FullName;string ownership=Guid.NewGuid().ToString("N");string stage=Path.Combine(parent,".fc2-inst-"+ownership.Substring(0,12));
        if(Directory.Exists(stage)||File.Exists(stage))throw new IOException("La carpeta privada de preparación ya existe. Reintentá.");
        Directory.CreateDirectory(stage);File.WriteAllText(Path.Combine(stage,".umk3-stage"),ownership);
        try {
            progress("2/5 · Preparando Fightcade en una carpeta nueva…");token.ThrowIfCancellationRequested();
            RunTar("-xf \""+package+"\" -C \""+stage+"\"",token);
            progress("3/5 · Comprobando launcher y emulador instalados…");token.ThrowIfCancellationRequested();
            var before=Engine.Inspect(stage);if(before.State!="compatible"||!before.CanApply)throw new InvalidDataException("La instalación preparada no es compatible: "+before.Title+". "+before.Advice);
            progress("4/5 · Aplicando CPU/audio y protección de ventanas v11…");
            Engine.Apply(stage,false,x=>progress("4/5 · "+x),image);token.ThrowIfCancellationRequested();
            var patched=Engine.Inspect(stage);if(patched.State!="active"||!patched.CanRestore)throw new InvalidDataException("No se confirmó el parche o el respaldo original de la nueva instalación.");
            progress("5/5 · Confirmando la carpeta final…");token.ThrowIfCancellationRequested();ValidateTarget(target);
            // Move publishes only a verified installation and never replaces a
            // destination another process/user created while work was running.
            Directory.Move(stage,target);File.Delete(Path.Combine(target,".umk3-stage"));
            var final=Engine.Inspect(target);if(final.State!="active")throw new IOException("La carpeta nueva quedó en "+target+", pero requiere revisión: "+final.Title);
            progress("Fightcade instalado y mismo parche verificado. GenZero se conserva.");
            return new InstallResult {Root=target,State=final.State,EmulatorHash=final.EmulatorHash,ArchiveEntries=entries.Length,PatchApplied=true};
        } finally {
            if(Directory.Exists(stage))try{CleanPrivateStage(stage,parent,ownership);}catch(Exception e){progress(e.Message);}
        }
    }
}

public sealed class InstallationForm:Form {
    string package;TextBox target;Label message;Button choose,start,cancel;ProgressBar progress;bool busy,closeAfterCancel;CancellationTokenSource cts;
    public string InstalledRoot {get;private set;}
    public InstallationForm(string verifiedPackage) {
        package=verifiedPackage;Text="Instalar Fightcade y aplicar parche · v11";ClientSize=new Size(760,340);StartPosition=FormStartPosition.CenterParent;FormBorderStyle=FormBorderStyle.FixedDialog;MaximizeBox=false;MinimizeBox=false;AutoScaleMode=AutoScaleMode.None;Font=new Font("Segoe UI",10);BackColor=Color.FromArgb(20,23,29);ForeColor=Color.White;
        using(var s=System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceStream("umk3.ico"))Icon=new Icon(s);
        Controls.Add(new Label {Text="INSTALAR FIGHTCADE + MISMO PARCHE",Font=new Font("Segoe UI",15,FontStyle.Bold),ForeColor=Color.FromArgb(242,190,83),Bounds=new Rectangle(24,20,710,35)});
        Controls.Add(new Label {Text="Opcional: si ya tenés Fightcade, usá Examinar en el aplicador.\r\nSe crea una carpeta NUEVA fuera de GenZero, con respaldo para restaurar el original.",Bounds=new Rectangle(24,65,710,50)});
        target=new TextBox {Bounds=new Rectangle(24,128,550,28),Text=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),"Fightcade-UMK3"),AccessibleName="Nueva carpeta de Fightcade"};Controls.Add(target);
        choose=Button("Elegir ubicación…",590,125,145,()=>{using(var d=new FolderBrowserDialog {Description="Elegí la carpeta contenedora. Dentro se propondrá Fightcade-UMK3; debe ser una carpeta nueva fuera de GenZero.",ShowNewFolderButton=false})if(d.ShowDialog(this)==DialogResult.OK)target.Text=Path.Combine(d.SelectedPath,"Fightcade-UMK3");});
        progress=new ProgressBar {Bounds=new Rectangle(24,174,710,16)};Controls.Add(progress);
        message=new Label {Text="Se comprobará el paquete y la instalación antes de aplicar el mismo parche.\r\nFightcade no se abrirá automáticamente.",Bounds=new Rectangle(24,208,710,58)};Controls.Add(message);
        start=Button("Instalar y aplicar parche",24,285,220,StartInstall);start.BackColor=Color.FromArgb(242,190,83);start.ForeColor=Color.Black;
        cancel=Button("Volver",260,285,130,()=>{if(busy)cts.Cancel();else{if(InstalledRoot!=null)DialogResult=DialogResult.OK;Close();}});
        FormClosing+=(s,e)=>{if(busy){closeAfterCancel=true;cts.Cancel();e.Cancel=true;}};
    }
    Button Button(string text,int x,int y,int width,Action f){var b=new Button {Text=text,Bounds=new Rectangle(x,y,width,35),FlatStyle=FlatStyle.Flat,Font=new Font("Segoe UI",9),BackColor=Color.FromArgb(32,37,46)};b.Click+=(s,e)=>f();Controls.Add(b);return b;}
    async void StartInstall() {
        if(busy)return;string path;
        try{path=InstallationService.ValidateTarget(target.Text);}catch(Exception e){message.Text=e.Message;return;}
        if(MessageBox.Show(this,"Usá Ultimate Mortal Kombat 3 (USA) original de Genesis (.bin de 4 MiB), sin modificar. Ambos jugadores necesitan la corrección v11.\r\n\r\nCrear Fightcade y aplicar el parche en esta carpeta nueva\r\n\r\n"+path+"\r\n\r\nGenZero y las instalaciones existentes se conservan.","Confirmar nueva instalación",MessageBoxButtons.OKCancel,MessageBoxIcon.Information)!=DialogResult.OK)return;
        string image;
        if (!UserRom.Select(this,null,out image)) return;
        busy=true;cts=new CancellationTokenSource();choose.Enabled=start.Enabled=target.Enabled=false;cancel.Text="Cancelar";progress.Style=ProgressBarStyle.Marquee;
        var updates=new Progress<string>(x=>message.Text=x);
        try {
            var result=await Task.Run(()=>InstallationService.Install(package,path,cts.Token,x=>((IProgress<string>)updates).Report(x),image));
            InstalledRoot=result.Root;message.Text="Instalación y parche verificados.\r\n"+InstalledRoot;progress.Style=ProgressBarStyle.Blocks;progress.Value=100;
        }catch(OperationCanceledException){message.Text="Instalación cancelada. No se reemplazó ninguna instalación existente.";progress.Style=ProgressBarStyle.Blocks;progress.Value=0;}
        catch(Exception e){message.Text="No se completó la instalación: "+e.Message;progress.Style=ProgressBarStyle.Blocks;progress.Value=0;}
        finally {busy=false;cts.Dispose();cts=null;choose.Enabled=target.Enabled=start.Enabled=InstalledRoot==null;cancel.Text=InstalledRoot==null?"Volver":"Usar instalación";if(closeAfterCancel)Close();}
    }
}
