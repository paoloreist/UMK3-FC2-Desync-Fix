using System;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Windows.Forms;

internal static class UserRom {
    const int Length = 4 * 1024 * 1024;
    const string Name = "ultimate mortal kombat 3 (usa).bin";
    const string Expected = "75dd7e0c182a759a7e5beabbca7581ff11336c416fa4711804cf6f148fbc45c0";
    const string Conflict = "Ya existe un umk3u.zip que no coincide con la versión USA o no se puede leer. Guardalo en otra carpeta antes de aplicar. No se sobrescribió.";

    static bool Verified(Stream input) {
        byte[] buffer = new byte[Length];
        for (int total=0; total<Length;) {
            int n=input.Read(buffer,total,Length-total);
            if(n==0) return false;
            total+=n;
        }
        if(input.ReadByte()!=-1) return false;
        using(var hash=SHA256.Create())
            return BitConverter.ToString(hash.ComputeHash(buffer)).Replace("-","").ToLowerInvariant()==Expected;
    }

    public static bool Valid(string path) {
        try {
            if(!File.Exists(path) || (File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0) return false;
            using(var f=File.OpenRead(path)) {
                if(f.Length>Length+65536) return false;
                using(var zip=new ZipArchive(f,ZipArchiveMode.Read)) {
                    if(zip.Entries.Count!=1) return false;
                    var entry=zip.Entries[0];
                    if(entry.Length!=Length || !String.Equals(entry.FullName,Name,StringComparison.OrdinalIgnoreCase)) return false;
                    using(var input=entry.Open()) return Verified(input);
                }
            }
        } catch(IOException) {return false;}
          catch(InvalidDataException) {return false;}
          catch(UnauthorizedAccessException) {return false;}
          catch(ArgumentException) {return false;}
          catch(NotSupportedException) {return false;}
    }

    public static bool Select(IWin32Window owner,string root,out string image) {
        image=null;
        if(root!=null && File.Exists(Engine.RomPath(root))) {
            if(Valid(Engine.RomPath(root))) return true;
            MessageBox.Show(owner,Conflict,"UMK3",MessageBoxButtons.OK,MessageBoxIcon.Warning);
            return false;
        }
        using(var dialog=new OpenFileDialog {
            Title="Elegí tu Ultimate Mortal Kombat 3 original · Genesis USA (4 MiB)",
            Filter="ROM de Genesis USA (*.bin)|*.bin",CheckFileExists=true,RestoreDirectory=true
        }) {
            if(dialog.ShowDialog(owner)!=DialogResult.OK) return false;
            image=dialog.FileName;
            return true;
        }
    }

    // Only create a new archive when none exists. Never extract untrusted filenames.
    public static byte[] Prepare(string dest,string image) {
        if(File.Exists(dest)) {
            if(!Valid(dest)) throw new InvalidDataException(Conflict);
            return null;
        }
        if(String.IsNullOrWhiteSpace(image)) throw new InvalidDataException("Falta tu archivo .bin de Genesis USA.");
        using(var input=File.OpenRead(image)) {
            if(input.Length!=Length || !Verified(input))
                throw new InvalidDataException("La ROM no coincide. Elegí Ultimate Mortal Kombat 3 de Genesis USA original, de 4 MiB, sin modificaciones.");
            input.Position=0;
            using(var output=new MemoryStream()) {
                using(var zip=new ZipArchive(output,ZipArchiveMode.Create,true))
                using(var stream=zip.CreateEntry(Name,CompressionLevel.Optimal).Open())
                    input.CopyTo(stream);
                return output.ToArray();
            }
        }
    }
}
