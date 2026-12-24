using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Security;
using System.Web.Script.Serialization;

public sealed class PreflightResult {
    public bool Allowed;
    public long RequiredBytes;
    public long? FreeBytes;
    public List<string> Issues=new List<string>();
}
public static class Support {
    public const string PatchId="UMK3-S11-677A33B3";
    static readonly HashSet<string> VideoKeys=new HashSet<string>(new[]{"nVidSelect","nVidDepth","nVidRefresh","nVidTransferMethod","bVidAutoSwitchFull","bAutoPause","nAudSelect","nAudSampleRate","nAudSegCount"},StringComparer.Ordinal);
    public static string Code(Inspection r) {
        if(r.State=="genzero")return "GENZERO-PROTEGIDO";
        if(r.EmulatorHash==Engine.Patched)return PatchId;
        if(r.EmulatorHash==Engine.V10)return "UMK3-G10-5BFFD57B";
        if(r.EmulatorHash==Engine.OldPatched)return "UMK3-G06-AD95639F";
        if(r.EmulatorHash==Engine.Original)return "FC2-OFICIAL-55";
        return "SIN-VERIFICAR";
    }
    static bool Physical(string file) {
        try {
            if((File.Exists(file)||Directory.Exists(file))&&(File.GetAttributes(file)&FileAttributes.ReparsePoint)!=0)return false;
            for(var d=new DirectoryInfo(Path.GetDirectoryName(file));d!=null;d=d.Parent)if(d.Exists&&(d.Attributes&FileAttributes.ReparsePoint)!=0)return false;
            return true;
        }catch{return false;}
    }
    static string FileAccessStatus(string file) {
        try {
            if(!Physical(file))return "linked_path";
            if(Directory.Exists(file))return "destination_is_directory";
            if(!File.Exists(file))return "missing";
            if((File.GetAttributes(file)&FileAttributes.ReadOnly)!=0)return "read_only";
            // Open and close without writing, changing attributes or timestamps.
            using(var s=new FileStream(file,FileMode.Open,FileAccess.ReadWrite,FileShare.None)){}
            return "ok";
        }catch(UnauthorizedAccessException){return "access_denied";}
        catch(SecurityException){return "access_denied";}
        catch(IOException e){int code=e.HResult&65535;return code==32||code==33?"locked":"io_error";}
        catch{return "not_checked";}
    }
    public static PreflightResult Preflight(string value,bool restore) {
        var r=Engine.Inspect(value);var result=new PreflightResult();
        if(!(restore?r.CanRestore:r.CanApply)){
            if(restore&&r.State=="compatible"){result.Allowed=true;return result;}
            if(r.State=="path_limit"){result.Issues.Add("emulator_path_too_long");return result;}
            if(r.State=="error"&&r.Root!=null&&Engine.GenZeroOwner(r.Root)==null){
                foreach(var pair in new[]{new[]{"emulator",Engine.Exe(r.Root)},new[]{"rom",Engine.RomPath(r.Root)}}){
                    if(restore&&pair[0]=="rom")continue;
                    string status=FileAccessStatus(pair[1]);if(status!="ok"&&status!="missing")result.Issues.Add(pair[0]+"_"+status);
                }
                if(result.Issues.Count>0)return result;
            }
            result.Issues.Add(r.State=="genzero"?"genzero_protected":"installation_not_compatible");return result;
        }
        if(Engine.EmulatorRunning(r.Root))result.Issues.Add("emulator_running");
        if(!File.Exists(Engine.Backup(r.Root))&&r.EmulatorHash!=Engine.Original)result.Issues.Add("original_backup_missing");
        foreach(var pair in new[]{new[]{"emulator",Engine.Exe(r.Root)},new[]{"rom",Engine.RomPath(r.Root)}}){
            if(restore&&pair[0]=="rom")continue;
            // Maximum stage suffix is .v12- + Guid(N) + .tmp = 41 characters.
            if(pair[1].Length+41>=260)result.Issues.Add(pair[0]+"_path_too_long");
            string status=FileAccessStatus(pair[1]);
            if(status!="ok"&&status!="missing")result.Issues.Add(pair[0]+"_"+status);
        }
        result.RequiredBytes=restore?34000000:39000000;
        if(!File.Exists(Engine.Backup(r.Root)))result.RequiredBytes+=34000000;
        try{
            var drive=new DriveInfo(Path.GetPathRoot(r.Root));
            if(drive.IsReady){result.FreeBytes=drive.AvailableFreeSpace;if(result.FreeBytes<result.RequiredBytes)result.Issues.Add("not_enough_space");}
        }catch{}
        result.Allowed=result.Issues.Count==0;return result;
    }
    public static string Explain(string code) {
        if(code=="emulator_running")return "Cerrá FBNeo de esta instalación y volvé a comprobar. No se cerrará automáticamente.";
        if(code=="genzero_protected")return "GenZero está protegido. Elegí el Fightcade independiente.";
        if(code=="original_backup_missing")return "Falta el respaldo oficial del emulador. Recuperalo antes de reinstalar o restaurar; no se reemplazará por un archivo desconocido.";
        if(code=="not_enough_space")return "No hay espacio suficiente para preparar la instalación. Liberá espacio en esa unidad y volvé a comprobar.";
        if(code.EndsWith("_path_too_long"))return "La ruta no deja espacio para preparar los archivos. Usá una carpeta más corta para esta instalación independiente.";
        if(code.EndsWith("_linked_path"))return "Se encontró un enlace en la ruta. Elegí una carpeta física independiente para proteger las copias compartidas.";
        if(code.EndsWith("_destination_is_directory"))return "El destino de un archivo es una carpeta. Revisá la instalación seleccionada antes de continuar.";
        if(code.EndsWith("_locked"))return (code.StartsWith("rom_")?"La ROM":"El emulador")+" está en uso. Cerrá el programa que lo está usando y reintentá.";
        if(code.EndsWith("_read_only"))return "Un archivo está marcado como sólo lectura. Revisá sus propiedades y volvé a comprobar.";
        if(code.EndsWith("_access_denied"))return "No hay permiso para acceder al destino. Elegí una instalación propia en una carpeta con permisos de escritura.";
        return "No se pudo preparar esta instalación. Revisá la compatibilidad y guardá el diagnóstico para investigar.";
    }
    public static string ErrorCode(Exception e) {
        if(e is UnauthorizedAccessException||e is SecurityException)return "access_denied";
        if(e is PathTooLongException)return "path_too_long";
        if(e is InvalidDataException)return "verification_failed";
        var io=e as IOException;
        if(io!=null){int code=io.HResult&65535;if(code==32||code==33)return "file_locked";if(code==112||code==39)return "not_enough_space";return "io_error";}
        if(e is InvalidOperationException)return "operation_blocked";
        return "operation_failed";
    }
    static Dictionary<string,object> Video(string root,bool allowed) {
        var output=new Dictionary<string,object>();if(!allowed)return output;
        try{
            string path=Path.Combine(root,"emulator","fbneo","config","fcadefbneo.ini");
            if(!Physical(path))return output;
            if(!File.Exists(path))path=Path.Combine(root,"emulator","fbneo","config","fcadefbneo.default.ini");
            if(!Physical(path)||!File.Exists(path)||new FileInfo(path).Length>1048576)return output;
            foreach(string line in File.ReadLines(path)){
                string[] parts=line.Trim().Split(new[]{' ','\t'},StringSplitOptions.RemoveEmptyEntries);
                int number;if(parts.Length==2&&VideoKeys.Contains(parts[0])&&Int32.TryParse(parts[1],out number)&&number>=-1&&number<=192000)output[parts[0]]=number;
            }
        }catch{}
        return output;
    }
    public static string Json(string value,string operation,string error) {
        var r=Engine.Inspect(value);bool blocked=r.State=="genzero"||r.State=="linked";
        bool correct=r.EmulatorHash==Engine.Patched,rom=false;
        if(!blocked)try{string path=Engine.RomPath(r.Root);rom=Physical(path)&&UserRom.Valid(path);}catch{}
        PreflightResult pre=Preflight(value,false);
        var knownOps=new[]{"none","apply_completed","restore_completed","apply_failed","restore_failed"};
        var knownErrors=new[]{"none","access_denied","path_too_long","file_locked","not_enough_space","io_error","verification_failed","operation_blocked","operation_failed"};
        var report=new Dictionary<string,object>{
            {"schema","umk3-fc2-support-1"},{"applicator_version",14},{"edition","14.1-no-rom"},{"correction_version",11},
            {"created_utc",DateTime.UtcNow.ToString("o")},{"installation_status",r.State},
            {"patch_code",Code(r)},{"patch_verified",correct&&!blocked},{"rom_verified",rom},
            {"launcher_reference",r.LauncherKnown?"2.1.45_verified":"unrecognized_or_protected"},
            {"ready_to_play",correct&&rom&&r.LauncherKnown&&!blocked},
            {"patch_scope",correct&&!blocked?"md_umk3u_only":"not_confirmed"},
            {"genzero_protected",r.State=="genzero"},{"can_prepare_installation",pre.Allowed},
            {"preflight_issues",pre.Issues},{"required_free_bytes",pre.RequiredBytes},
            {"available_free_megabytes",pre.FreeBytes.HasValue?(object)(pre.FreeBytes.Value/1048576):null},
            {"video_audio_options",Video(r.Root,!blocked&&r.State!="missing"&&r.State!="error")},
            {"last_operation",knownOps.Contains(operation)?operation:"none"},
            {"last_error_code",knownErrors.Contains(error)?error:"none"},
            {"monitor_events",blocked?new WatchEvent[0]:WatchHistory.Load(value)},
            {"verified_access_status",VerifiedAccess.Check(value).Status},{"ROM_install_policy","user_supplied_preserve_existing"},
            {"peer_version_detection","manual_code_comparison_only"},
            {"replay_validation","not_run_by_applicator"},
            {"v10_v11_compatibility","verified_local_ggpo; Internet/two_PC_pending"},
            {"privacy","No paths, usernames, hostnames, accounts, IPs, free text, ROMs or full configuration files"}
        };
        return new JavaScriptSerializer().Serialize(report);
    }
}
