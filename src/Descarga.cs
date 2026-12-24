using System;
using System.IO;
using System.Net;
using System.Diagnostics;
using System.Drawing;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

public sealed class DownloadProgress {
    public long Bytes, Total; public string Message;
    public DownloadProgress(long bytes,long total,string message){Bytes=bytes;Total=total;Message=message;}
}
public sealed class DownloadResult {
    public string Path, Sha256;public long Bytes;public bool Reused;
}
public static class DownloadService {
    public const string Version="2.1.45";
    public const string Url="https://web.fightcade.com/download/Fightcade-win32-v2.1.45.exe";
    public const string Filename="Fightcade-win32-v2.1.45.exe";
    public const string Sha256="81db623ee85d65cdaf0ad9e7c65e583ed3a29150c47d940e389ff634dde1af78";
    public const long Size=233723104;
    public static bool AllowedUrl(Uri uri) {
        return uri!=null&&uri.Scheme==Uri.UriSchemeHttps&&uri.IsDefaultPort&&String.IsNullOrEmpty(uri.UserInfo)&&
          (uri.Host.Equals("web.fightcade.com",StringComparison.OrdinalIgnoreCase)||uri.Host.Equals("www.fightcade.com",StringComparison.OrdinalIgnoreCase)||uri.Host.Equals("fightcade.com",StringComparison.OrdinalIgnoreCase));
    }
    public static string ValidateDestination(string destination) {
        string full=System.IO.Path.GetFullPath(destination);
        if(!full.EndsWith(".exe",StringComparison.OrdinalIgnoreCase))throw new IOException("Elegí un nombre de instalador con extensión .exe.");
        if((full+".download-"+new string('0',32)+".part").Length>=260)throw new IOException("La ruta es demasiado larga. Elegí una carpeta más corta, por ejemplo Descargas.");
        string parent=System.IO.Path.GetDirectoryName(full);
        if(!Directory.Exists(parent))throw new DirectoryNotFoundException("Elegí una carpeta existente para guardar la descarga.");
        for(var dir=new DirectoryInfo(parent);dir!=null;dir=dir.Parent) {
            if((dir.Attributes&FileAttributes.ReparsePoint)!=0)throw new IOException("La carpeta pasa por una unión o enlace. Elegí una ubicación física independiente.");
            if(Engine.GenZeroOwner(dir.FullName)!=null)throw new IOException("Esta carpeta pertenece a GenZero. Guardá el instalador en Descargas u otra carpeta independiente; GenZero no se modifica.");
        }
        if(File.Exists(full)&&(File.GetAttributes(full)&FileAttributes.ReparsePoint)!=0)throw new IOException("El destino es un enlace. Elegí otro archivo.");
        return full;
    }
    static DownloadResult Existing(string full,long size,string hash) {
        if(!File.Exists(full))return null;
        if(new FileInfo(full).Length!=size||Engine.Hash(full)!=hash)throw new IOException("Ya existe un archivo diferente con ese nombre. Se conserva: elegí otro nombre o carpeta.");
        return new DownloadResult {Path=full,Bytes=size,Sha256=hash,Reused=true};
    }
    // Shared disk pipeline. Tests supply small streams; the production network path
    // always supplies the fixed official size and SHA256 above.
    public static DownloadResult SaveVerifiedStream(System.IO.Stream input,string destination,long size,string hash,CancellationToken token,Action<DownloadProgress> progress) {
        token.ThrowIfCancellationRequested();
        string full=ValidateDestination(destination);var existing=Existing(full,size,hash);if(existing!=null)return existing;
        string partial=full+".download-"+Guid.NewGuid().ToString("N")+".part";
        bool created=false;
        try {
            long received=0;var watch=Stopwatch.StartNew();long last=-1000;
            using(var output=new FileStream(partial,FileMode.CreateNew,FileAccess.Write,FileShare.None)) {
                created=true;byte[] buffer=new byte[131072];
                while(true) {
                    token.ThrowIfCancellationRequested();int n=input.Read(buffer,0,buffer.Length);if(n==0)break;
                    if(n>size-received)throw new InvalidDataException("La descarga supera el tamaño de la versión comprobada.");
                    output.Write(buffer,0,n);received+=n;
                    if(watch.ElapsedMilliseconds-last>=120) {progress(new DownloadProgress(received,size,"Descargando Fightcade 2…"));last=watch.ElapsedMilliseconds;}
                }
                output.Flush(true);
            }
            token.ThrowIfCancellationRequested();
            if(received!=size)throw new InvalidDataException("La descarga está incompleta. No se creó el instalador final; podés reintentar.");
            progress(new DownloadProgress(size,size,"Verificando el archivo descargado…"));
            if(Engine.Hash(partial)!=hash)throw new InvalidDataException("El archivo no coincide con el instalador comprobado. No se conserva como instalador ni se aplica el parche.");
            token.ThrowIfCancellationRequested();
            // Never replace an existing file, including one created during download.
            File.Move(partial,full);created=false;
            progress(new DownloadProgress(size,size,"Descarga verificada. El instalador no se ejecutó."));
            return new DownloadResult {Path=full,Bytes=size,Sha256=hash,Reused=false};
        } finally {if(created)try{File.Delete(partial);}catch{}}
    }
    public static DownloadResult Download(string destination,CancellationToken token,Action<DownloadProgress> progress) {
        token.ThrowIfCancellationRequested();string full=ValidateDestination(destination);
        var existing=Existing(full,Size,Sha256);if(existing!=null){progress(new DownloadProgress(Size,Size,"El instalador ya estaba descargado y está verificado."));return existing;}
        ServicePointManager.SecurityProtocol|=SecurityProtocolType.Tls12;
        Uri uri=new Uri(Url);
        for(int redirect=0;redirect<6;redirect++) {
            token.ThrowIfCancellationRequested();
            if(!AllowedUrl(uri))throw new InvalidDataException("La descarga salió de la fuente oficial HTTPS. Se detuvo.");
            progress(new DownloadProgress(0,Size,"Conectando con la descarga oficial…"));
            var request=(HttpWebRequest)WebRequest.Create(uri);request.AllowAutoRedirect=false;request.Timeout=25000;request.ReadWriteTimeout=25000;
            request.UserAgent="UMK3-Patcher08/1.0";request.Method="GET";
            try {
                using(token.Register(()=>request.Abort()))using(var response=(HttpWebResponse)request.GetResponse()) {
                    int code=(int)response.StatusCode;
                    if(code>=300&&code<400) {
                        string location=response.Headers["Location"];if(String.IsNullOrEmpty(location))throw new InvalidDataException("Redirección de descarga sin destino.");
                        uri=new Uri(uri,location);continue;
                    }
                    if(response.StatusCode!=HttpStatusCode.OK)throw new IOException("El servidor no devolvió una descarga completa.");
                    if(response.ContentLength>=0&&response.ContentLength!=Size)throw new InvalidDataException("El servidor ofrece un archivo de tamaño diferente al comprobado. No se descargará automáticamente.");
                    if((response.ContentType??"").StartsWith("text/",StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("El servidor devolvió una página en lugar del instalador.");
                    using(var input=response.GetResponseStream())return SaveVerifiedStream(input,full,Size,Sha256,token,progress);
                }
            } catch(WebException) {if(token.IsCancellationRequested)throw new OperationCanceledException(token);throw;}
        }
        throw new IOException("Demasiadas redirecciones. Usá el sitio oficial o reintentá más tarde.");
    }
}

public sealed class DownloadForm:Form {
    readonly Color bg=Color.FromArgb(20,23,29),ink=Color.FromArgb(239,241,245),gold=Color.FromArgb(242,190,83);
    TextBox destination;Label message;ProgressBar progress;Button choose,start,cancel,folder,search,site,install;CancellationTokenSource cts;bool busy,closeAfterCancel;DownloadResult result;
    public string InstalledRoot {get;private set;}
    public DownloadForm() {
        Text="Descargar Fightcade 2 · Aplicador v14.1";ClientSize=new Size(760,448);StartPosition=FormStartPosition.CenterParent;FormBorderStyle=FormBorderStyle.FixedDialog;MaximizeBox=false;MinimizeBox=false;AutoScaleMode=AutoScaleMode.None;
        BackColor=bg;ForeColor=ink;Font=new Font("Segoe UI",10);
        using(var s=System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceStream("umk3.ico"))Icon=new Icon(s);
        Controls.Add(new Label {Text="FIGHTCADE 2  /  DESCARGA OFICIAL",ForeColor=gold,Font=new Font("Segoe UI",15,FontStyle.Bold),Bounds=new Rectangle(24,20,710,32)});
        Controls.Add(new Label {Text="Versión 2.1.45 · 223 MiB · comprobada con este parche.\r\nDescarga directa de web.fightcade.com con verificación del archivo.",Bounds=new Rectangle(24,62,710,46)});
        Controls.Add(new Label {Text="Después, instalá Fightcade en una carpeta nueva e independiente de GenZero.\r\nLa descarga no instala programas, no abre Fightcade ni aplica el parche.",Bounds=new Rectangle(24,116,710,46)});
        destination=new TextBox {ReadOnly=true,Bounds=new Rectangle(24,176,550,28),AccessibleName="Archivo de descarga"};Controls.Add(destination);
        string downloads=System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),"Downloads");if(!Directory.Exists(downloads))downloads=Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
        destination.Text=System.IO.Path.Combine(downloads,DownloadService.Filename);
        choose=Button("Guardar en…",590,173,140,ChooseDestination);
        progress=new ProgressBar {Bounds=new Rectangle(24,218,706,18)};Controls.Add(progress);
        message=new Label {Text="Elegí dónde guardar el instalador. Los archivos existentes se conservan.",Bounds=new Rectangle(24,248,706,58)};Controls.Add(message);
        start=Button("Descargar",24,314,125,StartDownload);start.BackColor=gold;start.ForeColor=Color.Black;
        cancel=Button("Volver",159,314,100,()=>{if(busy)cts.Cancel();else Close();});
        folder=Button("Abrir carpeta",269,314,125,()=>{if(result!=null)Process.Start("explorer.exe","\""+System.IO.Path.GetDirectoryName(result.Path)+"\"");});folder.Enabled=false;
        search=Button("Ya instalé: buscar",404,314,155,()=>{DialogResult=DialogResult.OK;Close();});search.Enabled=false;
        site=Button("Sitio oficial",569,314,150,()=>Process.Start(new ProcessStartInfo("https://www.fightcade.com/"){UseShellExecute=true}));
        install=Button("Instalar y aplicar el mismo parche…",24,359,280,InstallDownloaded);install.Enabled=false;
        Controls.Add(new Label {Text="Opcional: si todavía no tenés Fightcade original.",ForeColor=Color.Silver,Bounds=new Rectangle(320,366,410,30)});
        Controls.Add(new Label {Text="GenZero y las instalaciones existentes se conservan. No se abre Fightcade automáticamente.",ForeColor=Color.Silver,Bounds=new Rectangle(24,411,710,28)});
        FormClosing+=(s,e)=>{if(busy){closeAfterCancel=true;cts.Cancel();e.Cancel=true;}};
    }
    Button Button(string text,int x,int y,int width,Action action) {
        var b=new Button {Text=text,Bounds=new Rectangle(x,y,width,35),FlatStyle=FlatStyle.Flat,ForeColor=ink,BackColor=Color.FromArgb(32,37,46),Font=new Font("Segoe UI",9)};b.Click+=(s,e)=>action();Controls.Add(b);return b;
    }
    void ChooseDestination() {
        using(var d=new SaveFileDialog {Title="Guardar instalador de Fightcade 2",Filter="Instalador de Windows (*.exe)|*.exe",FileName=System.IO.Path.GetFileName(destination.Text),InitialDirectory=System.IO.Path.GetDirectoryName(destination.Text),OverwritePrompt=false,AddExtension=true,DefaultExt="exe"})
            if(d.ShowDialog(this)==DialogResult.OK)try {destination.Text=DownloadService.ValidateDestination(d.FileName);message.Text="Destino seleccionado. No se sobrescriben archivos diferentes.";}catch(Exception e){message.Text=e.Message;}
    }
    void InstallDownloaded() {if(result==null||busy)return;using(var f=new InstallationForm(result.Path))if(f.ShowDialog(this)==DialogResult.OK){InstalledRoot=f.InstalledRoot;DialogResult=DialogResult.OK;Close();}}
    async void StartDownload() {
        if(busy)return;busy=true;result=null;cts=new CancellationTokenSource();choose.Enabled=start.Enabled=folder.Enabled=search.Enabled=site.Enabled=install.Enabled=false;cancel.Text="Cancelar";
        string target=destination.Text;progress.Style=ProgressBarStyle.Marquee;
        var updates=new Progress<DownloadProgress>(p=>{progress.Style=p.Message.StartsWith("Verificando")?ProgressBarStyle.Marquee:ProgressBarStyle.Blocks;progress.Value=(int)Math.Min(100,p.Bytes*100/Math.Max(1,p.Total));message.Text=p.Message+"\r\n"+String.Format("{0:0.0} / {1:0.0} MiB",p.Bytes/1048576.0,p.Total/1048576.0);});
        try {
            result=await Task.Run(()=>DownloadService.Download(target,cts.Token,p=>((IProgress<DownloadProgress>)updates).Report(p)));
            message.Text=(result.Reused?"Instalador existente verificado. ":"Descarga completada y verificada. ")+"\r\nPodés usar «Instalar y aplicar el mismo parche» o continuar con la instalación manual.";
            progress.Style=ProgressBarStyle.Blocks;progress.Value=100;
        }catch(OperationCanceledException){message.Text="Descarga cancelada. No se creó un instalador final incompleto. Podés reintentar.";progress.Style=ProgressBarStyle.Blocks;progress.Value=0;}
        catch(Exception e){message.Text="No se completó la descarga: "+e.Message;progress.Style=ProgressBarStyle.Blocks;progress.Value=0;}
        finally {busy=false;cts.Dispose();cts=null;choose.Enabled=start.Enabled=site.Enabled=true;folder.Enabled=search.Enabled=install.Enabled=result!=null;cancel.Text="Volver";if(closeAfterCancel)Close();}
    }
}
