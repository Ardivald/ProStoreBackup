using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Security.Cryptography;
using System.Web.Script.Serialization;
using System.Text.RegularExpressions;

namespace ProStoreBackup {
    // Импортируем штатные архивы как отдельный источник. Исходные ZIP ПРОСТОРа никогда не изменяем.
    static class NativeArchives {
        internal const string Origin="ProStore";
        internal static bool IsName(string name){return Regex.IsMatch(name??"",@"^native-\d{8}-\d{6}Z-[a-f0-9]{8}\.zip$");}
        internal static DateTime ParseDate(string file){
            DateTime d;if(!DateTime.TryParseExact(Path.GetFileNameWithoutExtension(file),"yyyy-MM-dd_HH-mm",CultureInfo.InvariantCulture,DateTimeStyles.None,out d))return DateTime.MinValue;
            return d.ToUniversalTime();
        }
        internal static string[] Import(Settings s,string target,int keep,string workingRoot,Action<string> log){
            var errors=new List<string>();string folder=Path.Combine(s.Source,"ARHIV");
            Directory.CreateDirectory(target);
            if(!Directory.Exists(folder)){log("ПРОСТОР: папка штатных архивов пока отсутствует.");return new string[0];}
            foreach(var file in Directory.GetFiles(folder,"*.zip").Select(p=>new{Path=p,Date=ParseDate(p)}).Where(x=>x.Date!=DateTime.MinValue).OrderByDescending(x=>x.Date).Take(keep)){
                try{string imported=ImportOne(s,file.Path,file.Date,target,workingRoot);if(imported!=null)log("Импортирован архив ПРОСТОР: "+Path.GetFileName(file.Path));}
                catch(Exception e){errors.Add(Path.GetFileName(file.Path)+": "+e.Message);}
            }
            // Лимит действует только в хранилище программы, отдельно от наших снимков.
            foreach(var f in Directory.GetFiles(target,"native-*.zip").Where(p=>IsName(Path.GetFileName(p))).OrderByDescending(p=>p,StringComparer.Ordinal).Skip(keep)){File.Delete(f);log("Удалена устаревшая импортированная копия: "+Path.GetFileName(f));}
            return errors.ToArray();
        }
        internal static string ImportOne(Settings s,string original,DateTime date,string target,string workingRoot){
            using(var src=new FileStream(original,FileMode.Open,FileAccess.Read,FileShare.Read)){
                string hash;using(var sha=SHA256.Create())hash=BitConverter.ToString(sha.ComputeHash(src)).Replace("-","").ToLowerInvariant();
                string name="native-"+date.ToString("yyyyMMdd-HHmmss'Z'",CultureInfo.InvariantCulture)+"-"+hash.Substring(0,8)+".zip", dest=Path.Combine(target,name);
                if(File.Exists(dest)){
                    using(var z=ZipFile.OpenRead(dest))using(var reader=new StreamReader(z.Entries.Single(e=>e.FullName=="manifest.json").Open())){
                        var m=new JavaScriptSerializer().Deserialize<Manifest>(reader.ReadToEnd());if(m==null||m.Origin!=Origin||m.NativeSha256!=hash||m.Client!=s.Client||m.Terminal!=s.Terminal)throw new Exception("Существующая импортированная копия не совпадает с исходной.");
                    }
                    return null;
                }
                Directory.CreateDirectory(workingRoot);string stage=Path.Combine(workingRoot,"native-"+Guid.NewGuid().ToString("N")),partial=dest+"."+Guid.NewGuid().ToString("N")+".partial";
                Directory.CreateDirectory(stage);
                try{
                    src.Position=0;var manifest=new Manifest{Origin=Origin,NativeFile=Path.GetFileName(original),NativeSha256=hash,CreatedUtc=date.ToString("o"),Client=s.Client,Terminal=s.Terminal,Computer=Environment.MachineName,SourceFolder=s.Source};
                    using(var zip=new ZipArchive(src,ZipArchiveMode.Read,true)){
                        if(zip.Entries.Count<1||zip.Entries.Count>Core.CopyFileNames.Length||zip.Entries.Select(e=>e.FullName).Distinct(StringComparer.OrdinalIgnoreCase).Count()!=zip.Entries.Count||!zip.Entries.Any(e=>e.FullName=="KassaDB.db"))throw new Exception("Неожиданный состав ZIP ПРОСТОРа.");
                        if(zip.Entries.Any(e=>!Core.CopyFileNames.Contains(e.FullName)||e.Length<=0)||zip.Entries.Sum(e=>e.Length)>64L*1024*1024*1024)throw new Exception("Неизвестный, пустой или слишком большой файл в ZIP ПРОСТОРа.");
                        foreach(var entry in zip.Entries){
                            string path=Path.Combine(stage,entry.FullName);entry.ExtractToFile(path);
                            if(new FileInfo(path).Length!=entry.Length)throw new Exception("Размер извлечённого файла не совпал.");
                            if(Core.DbNames.Contains(entry.FullName)){
                                Core.CheckSnapshot(path,s.Sqlite);
                            }
                            manifest.Files.Add(new Entry{Name=entry.FullName,Size=entry.Length,Sha256=Core.Hash(path)});
                        }
                    }
                    File.WriteAllText(Path.Combine(stage,"manifest.json"),new JavaScriptSerializer().Serialize(manifest),Encoding.UTF8);
                    Core.WriteArchive(stage,partial,manifest);
                    File.Move(partial,dest);
                    File.SetLastWriteTimeUtc(dest,date);
                    return dest;
                }finally{if(File.Exists(partial))File.Delete(partial);if(Directory.Exists(stage))Directory.Delete(stage,true);}
            }
        }
        internal static void SelfTest(string sqlite,string root){
            string baseDir=Path.Combine(root,"native-test"), source=Path.Combine(baseDir,"source"), vendor=Path.Combine(source,"ARHIV"), data=Path.Combine(baseDir,"data"), output=Path.Combine(baseDir,"output"), scratch=Path.Combine(baseDir,"scratch");
            Directory.CreateDirectory(vendor);Directory.CreateDirectory(data);
            Core.Run(sqlite,new[]{Path.Combine(data,"KassaDB.db"),"PRAGMA journal_mode=WAL; CREATE TABLE t(id INTEGER); INSERT INTO t VALUES(1);"});
            File.WriteAllText(Path.Combine(data,"EgaisOptions.db"),"opaque settings");
            string zip=Path.Combine(vendor,"2026-12-31_00-00.zip");ZipFile.CreateFromDirectory(data,zip);string before=Core.Hash(zip);
            var s=new Settings{Source=source,Sqlite=sqlite,Client="Точка",Terminal="Касса",Keep=14,NativeMode=1};
            if(Import(s,output,14,scratch,x=>{}).Length!=0)throw new Exception("Native import error");
            string imported=Directory.GetFiles(output).Single();if(!IsName(Path.GetFileName(imported))||Core.Hash(zip)!=before)throw new Exception("Native origin/source changed");
            var m=Core.VerifyExtract(imported,Path.Combine(baseDir,"restored"),s.Client,s.Terminal);
            if(m.Origin!=Origin||m.NativeSha256!=before||!m.Files.Any(f=>f.Name=="EgaisOptions.db"))throw new Exception("Native verification failed");
            if(Import(s,output,14,scratch,x=>{}).Length!=0||Directory.GetFiles(output).Length!=1)throw new Exception("Native duplicate import");
            string unsafeZip=Path.Combine(vendor,"2026-12-31_01-00.zip");
            using(var z=ZipFile.Open(unsafeZip,ZipArchiveMode.Create)){z.CreateEntryFromFile(Path.Combine(data,"KassaDB.db"),"KassaDB.db");z.CreateEntry("../evil.txt");}
            if(Import(s,output,14,scratch,x=>{}).Length!=1||Directory.GetFiles(output).Length!=1)throw new Exception("Unsafe native archive accepted");
            // Отдельная ротация не касается копий ProStoreBackup или исходных файлов ПРОСТОР.
            string own=Path.Combine(output,"backup-20261231-000000Z-aabbccdd.zip");File.WriteAllText(own,"own");
            string older=Path.Combine(vendor,"2026-12-30_00-00.zip");File.Copy(zip,older);
            if(Import(s,output,14,scratch,x=>{}).Length!=1||Directory.GetFiles(output,"native-*.zip").Length!=2)throw new Exception("Native second archive failed");
            Import(s,output,1,scratch,x=>{});
            if(!File.Exists(own)||!File.Exists(zip)||!File.Exists(older)||Directory.GetFiles(output,"native-*.zip").Length!=1)throw new Exception("Native retention crossed source boundary");
        }
    }
}
