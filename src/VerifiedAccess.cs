using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Diagnostics;
using System.Collections.Generic;
using System.Runtime.InteropServices;

public sealed class LaunchCheck {
    public bool Ready;
    public string Status,Message,PatchCode;
    internal string Root;
}
public static class VerifiedAccess {
    static bool Physical(string path) {
        try {
            if((File.Exists(path)||Directory.Exists(path))&&(File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)return false;
            for(var d=new DirectoryInfo(Path.GetDirectoryName(path));d!=null;d=d.Parent)if(d.Exists&&(d.Attributes&FileAttributes.ReparsePoint)!=0)return false;
            return true;
        }catch{return false;}
    }
    static bool Independent(string path){return Physical(path)&&Engine.GenZeroOwner(path)==null;}
    static string[] CriticalFiles(string root){return new[]{Engine.Exe(root),Engine.RomPath(root),Path.Combine(root,"Fightcade2.exe"),Path.Combine(root,"fc2-electron","fc2-electron.exe"),Path.Combine(root,"fc2-electron","resources","app","lib","main.js")};}
    public static LaunchCheck Check(string root) {
        var r=Engine.Inspect(root);var c=new LaunchCheck {Root=r.Root,Status="not_verified",Message="No se pudo verificar esta instalación. Revisá la carpeta en el aplicador.",PatchCode=Support.Code(r)};
        if(r.State=="genzero"){c.Status="genzero_protected";c.Message="Este acceso corresponde al Fightcade independiente. La copia de GenZero está protegida y no se abrirá ni modificará desde aquí.";return c;}
        if(r.Root==null||r.State=="missing"){c.Status="missing";c.Message="No se encontró la instalación. Elegí su carpeta en el aplicador y creá de nuevo el acceso.";return c;}
        if(!Independent(r.Root)||CriticalFiles(r.Root).Any(p=>!Independent(p))){c.Status="linked_path";c.Message="La instalación o uno de sus archivos usa un enlace. Elegí una copia física independiente de GenZero.";return c;}
        if(!r.LauncherKnown){c.Status="launcher_changed";c.Message="Fightcade cambió o su instalación está incompleta. No se abrirá con una combinación que no fue verificada.";return c;}
        if(r.EmulatorHash==Engine.Original){c.Status="patch_inactive";c.Message="La corrección no está activa: se detectó el emulador oficial. Puede haber sido actualizado o restaurado. Aplicá el parche y volvé a abrir desde este acceso.";return c;}
        if(r.EmulatorHash==Engine.V10||r.EmulatorHash==Engine.OldPatched){c.Status="previous_patch";c.Message="Hay un parche anterior. Aplicá la corrección exclusiva de UMK3 v11 antes de usar este acceso; el aplicador v14 instala esa misma corrección.";return c;}
        if(r.EmulatorHash!=Engine.Patched){c.Status="emulator_changed";c.Message="El emulador es diferente del verificado. Revisá la comprobación y el diagnóstico antes de abrirlo.";return c;}
        try {
            if(!UserRom.Valid(Engine.RomPath(r.Root))){c.Status="rom_incorrect";c.Message="Falta umk3u.zip o no se pudo verificar. Conservá cualquier ZIP incompatible fuera de la carpeta y aplicá con tu ROM original USA.";return c;}
        }catch{c.Status="rom_unreadable";c.Message="No se pudo leer la ROM. Cerrá el programa que la usa y volvé a comprobar.";return c;}
        c.Ready=true;c.Status="ready";c.Message="Corrección UMK3 v11 y ROM verificadas. Listo para abrir esta instalación de Fightcade.";return c;
    }
    public static bool CanCreate(string root) {
        var r=Engine.Inspect(root);
        return r.Root!=null&&r.State!="genzero"&&r.State!="linked"&&r.LauncherKnown&&Independent(r.Root)&&CriticalFiles(r.Root).All(Independent)&&new[]{Engine.Original,Engine.OldPatched,Engine.V10,Engine.Patched}.Contains(r.EmulatorHash);
    }
    public static void Start(string root,Action<ProcessStartInfo> starter=null) {
        var c=Check(root);if(!c.Ready)throw new InvalidOperationException(c.Message);
        var leases=new List<FileStream>();
        try {
            // Hold read leases through validation and process creation. This prevents
            // an updater from replacing these files between check and launch.
            foreach(string file in CriticalFiles(c.Root))leases.Add(new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.Read));
            c=Check(c.Root);if(!c.Ready)throw new InvalidOperationException(c.Message);
            var psi=new ProcessStartInfo(Path.Combine(c.Root,"Fightcade2.exe")) {WorkingDirectory=c.Root,Arguments="",UseShellExecute=false};
            if(starter!=null)starter(psi);else using(var p=Process.Start(psi)){}
        }finally{foreach(var lease in leases)lease.Dispose();}
    }
    static object Invoke(object target,string name,BindingFlags kind,params object[] args){return target.GetType().InvokeMember(name,kind,null,target,args);}
    internal static string QuoteDirectory(string path){int end=path.Length;while(end>0&&path[end-1]=='\\')end--;return "\""+path+new string('\\',path.Length-end)+"\"";}
    internal static bool CanObserve(string value){var r=Engine.Inspect(value);return r.Root!=null&&r.State!="genzero"&&r.State!="linked"&&Independent(r.Root)&&CriticalFiles(r.Root).All(Independent)&&Directory.Exists(Path.Combine(r.Root,"emulator","fbneo"));}
    public static string CacheSelf(string cacheRoot=null) {
        string self=typeof(VerifiedAccess).Assembly.Location,hash=Engine.Hash(self);
        if(cacheRoot==null){string local=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);if(String.IsNullOrWhiteSpace(local))throw new IOException("No se encontró una carpeta de datos propia para el verificador.");cacheRoot=Path.Combine(local,"UMK3-Fightcade","Verificador");}
        cacheRoot=Path.GetFullPath(cacheRoot);
        string folder=Path.Combine(cacheRoot,"v14-"+hash.Substring(0,16)),cached=Path.Combine(folder,"Verificar-UMK3.exe");
        if(!Independent(cached)||cached.Length+43>=260)throw new IOException("No se puede preparar una copia independiente del verificador en esa carpeta.");
        Directory.CreateDirectory(folder);
        if(File.Exists(cached)){
            if(Engine.Hash(cached)!=hash)throw new IOException("La copia existente del verificador es diferente. Se conserva; elegí otra ubicación.");
        }else{
            string tmp=cached+"."+Guid.NewGuid().ToString("N")+".tmp";
            try{File.Copy(self,tmp,false);if(Engine.Hash(tmp)!=hash)throw new IOException("No se pudo verificar la copia del aplicador.");File.Move(tmp,cached);}
            finally{if(File.Exists(tmp))File.Delete(tmp);}
        }
        return cached;
    }
    public static string Create(string root,string linkPath,string cacheRoot=null) {
        var r=Engine.Inspect(root);if(!CanCreate(root))throw new InvalidOperationException("Elegí un Fightcade independiente reconocido. No se crean accesos sobre copias de GenZero o rutas enlazadas.");root=r.Root;
        linkPath=Path.GetFullPath(linkPath);
        if(!String.Equals(Path.GetExtension(linkPath),".lnk",StringComparison.OrdinalIgnoreCase))throw new IOException("El acceso debe terminar en .lnk.");
        if(!Independent(linkPath)||!Directory.Exists(Path.GetDirectoryName(linkPath)))throw new IOException("Elegí una carpeta física existente fuera de GenZero para guardar el acceso.");
        if(File.Exists(linkPath)||Directory.Exists(linkPath))throw new IOException("Ese nombre ya existe. Elegí otro para conservar el acceso anterior.");
        if(linkPath.Length+43>=260)throw new PathTooLongException("La ruta del acceso es demasiado larga. Elegí una carpeta más corta.");
        string cached=CacheSelf(cacheRoot),folder=Path.GetDirectoryName(cached);
        string staged=Path.Combine(Path.GetDirectoryName(linkPath),"umk3-"+Guid.NewGuid().ToString("N")+".lnk");
        object shell=null,shortcut=null;
        try {
            // Check again before creating the link. No protocol associations,
            // launcher settings or emulator files are written by this feature.
            if(!CanCreate(root)||!Independent(linkPath)||File.Exists(linkPath))throw new IOException("La carpeta o el destino cambió. Volvé a comprobar.");
            shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell",true));
            shortcut=Invoke(shell,"CreateShortcut",BindingFlags.InvokeMethod,staged);
            Invoke(shortcut,"TargetPath",BindingFlags.SetProperty,cached);
            Invoke(shortcut,"Arguments",BindingFlags.SetProperty,"--launch "+QuoteDirectory(root));
            Invoke(shortcut,"WorkingDirectory",BindingFlags.SetProperty,folder);
            Invoke(shortcut,"Description",BindingFlags.SetProperty,"Fightcade independiente: comprobar corrección exclusiva de UMK3 antes de abrir");
            Invoke(shortcut,"IconLocation",BindingFlags.SetProperty,cached+",0");
            Invoke(shortcut,"Save",BindingFlags.InvokeMethod);
            if(!File.Exists(staged))throw new IOException("No se pudo guardar el acceso.");
            File.Move(staged,linkPath);return linkPath;
        }finally{
            if(shortcut!=null&&Marshal.IsComObject(shortcut))Marshal.FinalReleaseComObject(shortcut);
            if(shell!=null&&Marshal.IsComObject(shell))Marshal.FinalReleaseComObject(shell);
            if(File.Exists(staged))File.Delete(staged);
        }
    }
}
