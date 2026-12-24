using System;
using System.IO;
using System.Reflection;
using System.Linq;
using System.Security.Cryptography;

public static class ScopedPatch {
    static byte[] Resource(string name) {
        using(var s=Assembly.GetExecutingAssembly().GetManifestResourceStream(name)) {
            if(s==null)throw new InvalidDataException("Falta un recurso del paquete.");
            using(var m=new MemoryStream()){s.CopyTo(m);return m.ToArray();}
        }
    }
    static string Digest(byte[] b){using(var h=SHA256.Create())return BitConverter.ToString(h.ComputeHash(b)).Replace("-","").ToLowerInvariant();}
    static byte[] Patched(byte[] original) {
        if(Digest(original)!=Engine.Original)throw new InvalidDataException("El original no coincide con la referencia.");
        using(var m=new MemoryStream(Resource("scoped_delta")))using(var r=new BinaryReader(m)) {
            int oldLength=r.ReadInt32(),length=r.ReadInt32(),count=r.ReadInt32();
            if(oldLength!=original.Length||length<oldLength||length>oldLength+1048576||count<1||count>10000)throw new InvalidDataException("Delta no válido.");
            var b=new byte[length];Array.Copy(original,b,original.Length);
            for(int i=0;i<count;i++){
                int at=r.ReadInt32(),n=r.ReadInt32();
                if(at<0||n<1||at>b.Length-n)throw new InvalidDataException("Segmento no válido.");
                byte[] part=r.ReadBytes(n);if(part.Length!=n)throw new InvalidDataException("Delta incompleto.");Array.Copy(part,0,b,at,n);
            }
            if(m.Position!=m.Length||Digest(b)!=Engine.Patched)throw new InvalidDataException("Resultado del parche incorrecto.");return b;
        }
    }
    static void SaveStage(string path,byte[] b) {using(var f=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None)){f.Write(b,0,b.Length);f.Flush(true);}}
    static void Publish(string temp,string dest){if(File.Exists(dest))File.Replace(temp,dest,null);else File.Move(temp,dest);}
    static void CheckRomPath(string root) {
        string rom=Engine.RomPath(root);
        for(var d=new DirectoryInfo(Path.GetDirectoryName(rom));d!=null;d=d.Parent) {
            if(d.Exists&&(d.Attributes&FileAttributes.ReparsePoint)!=0)throw new IOException("La carpeta de ROMs tiene un enlace. Elegí una ruta física independiente.");
        }
        if(File.Exists(rom)&&(File.GetAttributes(rom)&FileAttributes.ReparsePoint)!=0)throw new IOException("La ROM de destino es un enlace y no se reemplazará.");
        if(Directory.Exists(rom))throw new IOException("La ruta umk3u.zip es una carpeta; no se reemplazará.");
    }
    public static int Apply(string root,bool restore,Action<string> progress,string image=null) {
        var inspection=Engine.Inspect(root);root=inspection.Root;
        if(!(restore?inspection.CanRestore:inspection.CanApply)) {
            if(restore&&inspection.State=="compatible"){progress("Original ya activo.");return 0;}
            throw new InvalidOperationException(inspection.Title+". "+inspection.Advice);
        }
        var pre=Support.Preflight(root,restore);if(!pre.Allowed)throw new InvalidOperationException(String.Join(" ",pre.Issues.Select(Support.Explain)));
        if(Engine.EmulatorRunning(root))throw new InvalidOperationException("Cerrá FBNeo de esta instalación antes de continuar. No se cerrará automáticamente.");
        string exe=Engine.Exe(root),backup=Engine.Backup(root),expected=inspection.EmulatorHash;
        byte[] original=expected==Engine.Original?File.ReadAllBytes(exe):File.ReadAllBytes(backup);
        if(Digest(original)!=Engine.Original)throw new InvalidDataException("No hay un original verificado para reconstruir el emulador.");
        progress("1/3 · Original, compatibilidad y recursos comprobados");
        byte[] result = restore ? original : Patched(original);
        string rompath = Engine.RomPath(root);
        byte[] rom = null;
        if (!restore) {
            CheckRomPath(root);
            rom = UserRom.Prepare(rompath, image);
        }
        string tag=".v12-"+Guid.NewGuid().ToString("N")+".tmp",exetemp=exe+tag,romtemp=rompath+tag;
        bool published=false;
        try {
            if(rom!=null){CheckRomPath(root);Directory.CreateDirectory(Path.GetDirectoryName(rompath));SaveStage(romtemp,rom);}
            SaveStage(exetemp,result);
            if(Engine.Hash(exe)!=expected)throw new IOException("El emulador cambió durante la preparación.");
            if(!File.Exists(backup)){
                if(expected!=Engine.Original)throw new IOException("Falta el respaldo original del emulador.");
                using(var f=new FileStream(backup,FileMode.CreateNew,FileAccess.Write,FileShare.None)){f.Write(original,0,original.Length);f.Flush(true);}
            }
            if(Engine.Hash(backup)!=Engine.Original)throw new IOException("El respaldo del emulador cambió durante la preparación.");
            if (!restore) {
                progress("2/3 · Verificando tu ROM de Genesis USA");
                CheckRomPath(root);
                // Move fails if another process created a ZIP during staging.
                if (rom != null) File.Move(romtemp, rompath);
                if (!UserRom.Valid(rompath)) throw new IOException("No se pudo verificar umk3u.zip.");
            }
            if(Engine.EmulatorRunning(root)||Engine.Hash(exe)!=expected)throw new IOException("FBNeo se abrió o cambió antes de terminar. Cerralo y volvé a aplicar.");
            progress(restore?"2/3 · Restaurando el emulador oficial":"3/3 · Aplicando la corrección exclusiva de UMK3");
            Publish(exetemp,exe);published=true;
            if(Engine.Hash(exe)!=(restore?Engine.Original:Engine.Patched))throw new IOException("No se pudo verificar el emulador final.");
            progress(restore?"Original restaurado. ROM conservada.":"UMK3 corregido. Los demás juegos usan las rutinas originales. ROM del jugador verificada.");
            return 0;
        } catch(Exception e){
            if(rom!=null&&!File.Exists(romtemp)&&UserRom.Valid(rompath)&&!published)
                throw new IOException("La ROM correcta quedó instalada; faltó completar el emulador. Cerrá FBNeo y volvé a aplicar. "+e.Message,e);
            throw;
        } finally {try{File.Delete(exetemp);}catch{}try{File.Delete(romtemp);}catch{}}
    }
}
