using System;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Linq;
using System.Collections.Generic;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using System.Drawing;
using System.Xml;

[assembly: System.Reflection.AssemblyTitle("ProStoreBackup")]
[assembly: System.Reflection.AssemblyDescription("Независимая утилита резервного копирования кассовых баз SQLite")]
[assembly: System.Reflection.AssemblyProduct("ProStoreBackup")]
[assembly: System.Reflection.AssemblyVersion("0.3.7.0")]
[assembly: System.Reflection.AssemblyFileVersion("0.3.7.0")]

namespace ProStoreBackup {
    public class Settings {
        public string Bucket = "", Client = "", Terminal = "", Source = "", Sqlite = "", Time = "03:00", Access = "", Secret = "";
        public string Endpoint = "https://storage.yandexcloud.net", Region = "ru-central1";
        public string LocalDir = "", MaxChat = "", MaxToken = "";
        public int Keep = 14, NativeMode = 0; public bool CloudEnabled = false, MaxEnabled = false, NotifySuccess = true, NotifyError = true;
    }
    public class Entry { public string Name; public long Size; public string Sha256; }
    public class Manifest { public string Format = "ProstorBackup/1", Origin="", NativeFile="", NativeSha256="", CreatedUtc, Computer, Client, Terminal, ProstorVersion, SourceFolder; public List<Entry> Files = new List<Entry>(); }
    public class RemoteFile { public string Path; public long Size; public string ModTime; public bool IsDir; public bool Local; public string FullPath; }
    static class Core {
        // Ранее настроенные ПК продолжают работать с прежней папкой и заданием.
        internal static string SelectRoot(string parent) {
            string legacy=Path.Combine(parent,"ProstorBackup");
            return Directory.Exists(legacy)?legacy:Path.Combine(parent,"ProStoreBackup");
        }
        internal static string TaskForRoot(string root) { return String.Equals(Path.GetFileName(root),"ProstorBackup",StringComparison.OrdinalIgnoreCase)?"ProstorBackup-Daily":"ProStoreBackup-Daily"; }
        internal static readonly string Root = SelectRoot(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData));
        internal static readonly string App = Path.Combine(Root, "ProStoreBackup.exe");
        internal static readonly string Config = Path.Combine(Root, "settings.json");
        internal static readonly string LogPath = Path.Combine(Root, "backup.log");
        internal static readonly string StatusPath = Path.Combine(Root, "status.txt");
        internal static readonly string SuccessPath = Path.Combine(Root, "last-success.txt");
        internal static readonly string TaskName = TaskForRoot(Root);
        internal const string Prefix = "prostor-backups/";
        internal static readonly string[] ExpectedDbNames = { "KassaDB.db", "ArhivDB.db", "EgaisDB.db" };
        internal static readonly string[] DbNames = { "KassaDB.db", "ArhivDB.db", "EgaisDB.db", "EDIDB.db", "EPDDB.db", "ImagesDB.db", "MarkDB.db", "SyncDB.db" };
        internal const string OptionsFile="EgaisOptions.db";
        internal static readonly string[] CopyFileNames=DbNames.Concat(new[]{OptionsFile}).ToArray();
        static JavaScriptSerializer Json = new JavaScriptSerializer { MaxJsonLength = 10000000 };
        internal static Action<string> Report = s => {};
        internal static void Message(string s) { Report(DateTime.Now.ToString("HH:mm:ss") + "  " + s); }
        internal static void Log(string s) {
            Message(s);
            try { if(File.Exists(LogPath) && new FileInfo(LogPath).Length > 4*1024*1024) { File.Copy(LogPath, LogPath + ".old", true); File.WriteAllText(LogPath, ""); } File.AppendAllText(LogPath, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "  " + s + "\r\n", Encoding.UTF8); } catch {}
        }
        // Каталог доступен только администраторам и SYSTEM; пароль не записывается открытым текстом.
        internal static void SecureRoot() {
            Directory.CreateDirectory(Root);
            if((File.GetAttributes(Root) & FileAttributes.ReparsePoint) != 0) throw new Exception("Рабочий каталог является ссылкой. Установка остановлена.");
            DirectorySecurity security = new DirectorySecurity();
            security.SetAccessRuleProtection(true, false);
            foreach(string sid in new[]{"S-1-5-18", "S-1-5-32-544"}) security.AddAccessRule(new FileSystemAccessRule(new SecurityIdentifier(sid), FileSystemRights.FullControl, InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit, PropagationFlags.None, AccessControlType.Allow));
            Directory.SetAccessControl(Root, security);
        }
        static string Protect(string value) { return Convert.ToBase64String(ProtectedData.Protect(Encoding.UTF8.GetBytes(value), null, DataProtectionScope.LocalMachine)); }
        static string Reveal(string value) { return Encoding.UTF8.GetString(ProtectedData.Unprotect(Convert.FromBase64String(value), null, DataProtectionScope.LocalMachine)); }
        internal static void Save(Settings s) {
            SecureRoot();
            Settings copy = Json.Deserialize<Settings>(Json.Serialize(s));
            copy.Access = Protect(copy.Access); copy.Secret = Protect(copy.Secret); copy.MaxToken = Protect(copy.MaxToken??"");
            string tmp = Config + "." + Guid.NewGuid().ToString("N") + ".tmp";
            File.WriteAllText(tmp, Json.Serialize(copy), Encoding.UTF8);
            if(File.Exists(Config)) File.Replace(tmp, Config, null); else File.Move(tmp, Config);
        }
        internal static Settings Load() {
            if(!File.Exists(Config)) return new Settings();
            string raw=File.ReadAllText(Config); Settings s = Json.Deserialize<Settings>(raw); var fields=Json.Deserialize<Dictionary<string,object>>(raw); s.Access = Reveal(s.Access); s.Secret = Reveal(s.Secret); if(!String.IsNullOrEmpty(s.MaxToken))s.MaxToken=Reveal(s.MaxToken);
            // Сохраняем работу прежней версии: отсутствие флага не означает выключение уже настроенного облака.
            if(!fields.ContainsKey("CloudEnabled"))s.CloudEnabled=!String.IsNullOrEmpty(s.Bucket)&&!String.IsNullOrEmpty(s.Access)&&!String.IsNullOrEmpty(s.Secret);
            if(!fields.ContainsKey("MaxEnabled"))s.MaxEnabled=!String.IsNullOrEmpty(s.MaxToken);return s;
        }
        internal static string Q(string s) {
            // Корректное экранирование параметров Win32, включая пробелы и кавычки.
            return "\"" + Regex.Replace(Regex.Replace(s, @"(\\*)""", "$1$1\\\""), @"(\\+)$", "$1$1") + "\"";
        }
        [System.Runtime.InteropServices.DllImport("kernel32.dll")]
        static extern uint GetOEMCP();
        [System.Runtime.InteropServices.DllImport("kernel32.dll")]
        static extern uint GetACP();
        internal static string DecodeToolOutput(byte[] bytes,string exe){
            if(bytes==null||bytes.Length==0)return "";
            // BOM и UTF-16 без BOM (schtasks /XML) определяем до любых восьмибитных кодировок.
            if(bytes.Length>=3&&bytes[0]==0xef&&bytes[1]==0xbb&&bytes[2]==0xbf)return Encoding.UTF8.GetString(bytes,3,bytes.Length-3);
            if(bytes.Length>=2&&bytes[0]==0xff&&bytes[1]==0xfe)return Encoding.Unicode.GetString(bytes,2,bytes.Length-2);
            if(bytes.Length>=2&&bytes[0]==0xfe&&bytes[1]==0xff)return Encoding.BigEndianUnicode.GetString(bytes,2,bytes.Length-2);
            int even=0,odd=0,pairs=Math.Min(bytes.Length/2,512);
            for(int i=0;i<pairs;i++){if(bytes[2*i]==0)even++;if(bytes[2*i+1]==0)odd++;}
            if(pairs>=4&&odd>pairs/3&&even<pairs/10)return Encoding.Unicode.GetString(bytes);
            if(pairs>=4&&even>pairs/3&&odd<pairs/10)return Encoding.BigEndianUnicode.GetString(bytes);
            // Rclone и современные версии SQLite обычно выдают UTF-8. Не заменяем ошибочные байты символом �.
            try{return new UTF8Encoding(false,true).GetString(bytes);}catch(DecoderFallbackException){}
            var encs=new List<int>();try{encs.Add((int)GetOEMCP());encs.Add((int)GetACP());}catch{}
            encs.Add(866);encs.Add(1251);
            // Если Windows-утилита пишет OEM, а приложение запущено как GUI, System.Console может выбрать иначе.
            // Проверяем читаемость конкурирующих декодирований, прежде всего для русского Windows.
            string best="";int bestScore=Int32.MinValue;
            foreach(int code in encs.Distinct()){
                try{
                    string value=Encoding.GetEncoding(code).GetString(bytes);int score=0;
                    foreach(char c in value){
                        if((c>='А'&&c<='я')||c=='ё'||c=='Ё')score+=4;
                        else if(c>=0x2500&&c<=0x259f||c=='�'||Char.IsControl(c)&&c!='\r'&&c!='\n'&&c!='\t')score-=16;
                        else if(c>127&&!Char.IsLetterOrDigit(c))score-=5;
                        else if(c>127)score-=2;
                    }
                    if(score>bestScore){bestScore=score;best=value;}
                }catch{}
            }
            return bestScore==Int32.MinValue?Encoding.Default.GetString(bytes):best;
        }
        internal static string Run(string exe, IEnumerable<string> args, Dictionary<string,string> env = null, int timeout = 900000) {
            ProcessStartInfo psi = new ProcessStartInfo(exe, String.Join(" ", args.Select(Q)));
            psi.UseShellExecute = false; psi.CreateNoWindow = true; psi.RedirectStandardOutput = true; psi.RedirectStandardError = true;
            if(env != null) foreach(var kv in env) psi.EnvironmentVariables[kv.Key] = kv.Value;
            using(Process p = Process.Start(psi))using(var output=new MemoryStream())using(var err=new MemoryStream()) {
                Task outTask=p.StandardOutput.BaseStream.CopyToAsync(output), errTask=p.StandardError.BaseStream.CopyToAsync(err);
                if(!p.WaitForExit(timeout)) { try { p.Kill(); } catch {} throw new Exception(Path.GetFileName(exe) + ": истекло время ожидания."); }
                Task.WaitAll(outTask,errTask);
                string outText=DecodeToolOutput(output.ToArray(),exe).Trim(),errText=DecodeToolOutput(err.ToArray(),exe).Trim();
                if(p.ExitCode != 0) throw new Exception(Path.GetFileName(exe) + " (код " + p.ExitCode + "): " + (!String.IsNullOrWhiteSpace(errText)?errText:!String.IsNullOrWhiteSpace(outText)?outText:"нет текста ошибки."));
                return outText;
            }
        }
        internal static string Hash(string path) { using(var fs=File.OpenRead(path)) using(var sha=SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(fs)).Replace("-", "").ToLowerInvariant(); }
        internal static string[] SqliteCandidates() {
            var paths=new List<string>{Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"sqlite3.exe"),Path.Combine(Root,"sqlite3.exe")};
            foreach(string basePath in new[]{Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles)})
                if(!String.IsNullOrEmpty(basePath))paths.Add(Path.Combine(basePath,"ProStore","SQLITE","sqlite3.exe"));
            return paths.Where(File.Exists).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        }
        internal static string FindSqlite() { return SqliteCandidates().FirstOrDefault()??""; }
        internal static string FindSource() {var r=SourceDiscovery.Find();return !r.Postgres&&r.Folders.Count==1?r.Folders[0]:"";}
        static void ValidateId(string id,string label) {
            // Имя одновременно служит именем папки. Русский текст и пробелы разрешены, обход пути — нет.
            if(String.IsNullOrWhiteSpace(id))throw new Exception(label+": введите название.");
            if(!Regex.IsMatch(id,@"^[\p{L}\p{N}][\p{L}\p{N} _.-]{0,63}$")||id.Contains("..")||id.EndsWith(".")||id.EndsWith(" ")||Regex.IsMatch(id,@"^(CON|PRN|AUX|NUL|COM[1-9¹²³]|LPT[1-9¹²³])(?:\.|$)",RegexOptions.IgnoreCase))
                throw new Exception(label+": до 64 символов, буквы (в том числе русские), цифры, пробелы, дефис, точка или подчёркивание.");
        }
        internal static void ValidateScope(Settings s, bool full) {
            if(!String.IsNullOrEmpty(s.Bucket)&&!Regex.IsMatch(s.Bucket,@"^[a-z0-9][a-z0-9.-]{1,61}[a-z0-9]$")) throw new Exception("Проверьте имя бакета.");
            if(full || !String.IsNullOrEmpty(s.Client)) ValidateId(s.Client,"Название точки");
            if(full || !String.IsNullOrEmpty(s.Terminal)) ValidateId(s.Terminal,"Название кассы");
            if(!String.IsNullOrEmpty(s.Terminal) && String.IsNullOrEmpty(s.Client)) throw new Exception("Укажите название торговой точки.");
            if(s.Keep<1||s.Keep>365)throw new Exception("Количество копий: от 1 до 365.");
            if(s.NativeMode<0||s.NativeMode>2||(full&&s.NativeMode==2&&!s.CloudEnabled))throw new Exception("Для облачных копий ПРОСТОРа включите облако S3.");
        }
        internal static void ValidateCloud(Settings s,bool full) {
            ValidateScope(s,full);if(String.IsNullOrWhiteSpace(s.Bucket)||String.IsNullOrWhiteSpace(s.Access) || String.IsNullOrWhiteSpace(s.Secret)) throw new Exception("Укажите имя бакета и оба ключа S3.");
            Uri uri;if(!Uri.TryCreate(s.Endpoint,UriKind.Absolute,out uri)||uri.Scheme!="https"||uri.UserInfo!=""||!String.IsNullOrEmpty(uri.Query)||!String.IsNullOrEmpty(uri.Fragment))throw new Exception("Укажите HTTPS-адрес S3 без параметров и логина.");
            if(String.IsNullOrWhiteSpace(s.Region)||!Regex.IsMatch(s.Region,@"^[a-zA-Z0-9-]+$"))throw new Exception("Укажите регион S3.");
        }
        internal static string LocalBase(Settings s) { return String.IsNullOrWhiteSpace(s.LocalDir)?Path.Combine(Root,"copies"):Path.GetFullPath(s.LocalDir); }
        internal static string LocalScope(Settings s) { ValidateScope(s,false); string p=LocalBase(s); if(!String.IsNullOrEmpty(s.Client))p=Path.Combine(p,s.Client);if(!String.IsNullOrEmpty(s.Terminal))p=Path.Combine(p,s.Terminal);return p; }
        static bool ArchiveName(string name) { return Regex.IsMatch(name??"",@"^backup-\d{8}-\d{6}Z-[a-f0-9]{8}\.zip$"); }
        internal static RemoteFile[] ListLocal(Settings s) {
            var dirs=new List<string>{LocalScope(s)};
            // В версии 0.1 в локальном пути присутствовало имя бакета. Старые копии показываем при восстановлении, не перемещая их автоматически.
            if(!String.IsNullOrEmpty(s.Bucket)&&!String.IsNullOrEmpty(s.Client)){string legacy=Path.Combine(LocalBase(s),s.Bucket,s.Client);if(!String.IsNullOrEmpty(s.Terminal))legacy=Path.Combine(legacy,s.Terminal);dirs.Add(legacy);}
            return dirs.Where(Directory.Exists).SelectMany(dir=>Directory.GetFiles(dir,"*.zip",SearchOption.AllDirectories).Where(p=>ArchiveName(Path.GetFileName(p))||NativeArchives.IsName(Path.GetFileName(p))).Select(p=>new RemoteFile{Local=true,FullPath=p,Path=p.Substring(LocalBase(s).Length).TrimStart('\\','/'),Size=new FileInfo(p).Length,ModTime=File.GetLastWriteTimeUtc(p).ToString("o")})).GroupBy(f=>f.FullPath,StringComparer.OrdinalIgnoreCase).Select(g=>g.First()).OrderByDescending(f=>f.ModTime).ToArray();
        }
        internal static void MaxSend(Settings s,string message) {
            long id;if(String.IsNullOrWhiteSpace(s.MaxToken)||!Int64.TryParse(s.MaxChat,out id))throw new Exception("Укажите токен МАХ и числовой Chat ID.");
            ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
            // Токен передаётся только в заголовке HTTPS, без URL, логов и командной строки.
            var request=(HttpWebRequest)WebRequest.Create("https://platform-api2.max.ru/messages?chat_id="+id);request.Method="POST";request.Timeout=15000;request.ReadWriteTimeout=15000;request.ContentType="application/json; charset=utf-8";request.Headers["Authorization"]=s.MaxToken;
            byte[] data=Encoding.UTF8.GetBytes(Json.Serialize(new{ text=message.Length>3900?message.Substring(0,3900):message }));request.ContentLength=data.Length;
            using(var stream=request.GetRequestStream())stream.Write(data,0,data.Length);using(var response=(HttpWebResponse)request.GetResponse())if((int)response.StatusCode>=300)throw new Exception("МАХ: HTTP "+(int)response.StatusCode);
        }
        static void Notify(Settings s,bool success,string note) { if(!s.MaxEnabled||String.IsNullOrEmpty(s.MaxToken)||(success?!s.NotifySuccess:!s.NotifyError))return;try{MaxSend(s,(success?"✅ ProStoreBackup: копия создана":"❌ ProStoreBackup: ошибка резервирования")+"\n"+s.Client+" / "+s.Terminal+"\n"+Environment.MachineName+"\n"+DateTime.Now.ToString("g")+"\n"+note);Log("Уведомление МАХ отправлено.");}catch(Exception e){Log("Уведомление МАХ не доставлено: "+e.Message.Replace(s.MaxToken,"[токен скрыт]"));} }
        internal static IEnumerable<string> SourceFiles(Settings s) {
            if(!Directory.Exists(s.Source)) throw new Exception("Папка базы кассы не найдена. Нажмите «Найти кассу» или выберите её вручную.");
            if(!File.Exists(s.Sqlite)) throw new Exception("Не найден компонент резервирования SQLite. Распакуйте весь комплект программы или выберите файл sqlite3.exe.");
            if(!File.Exists(Path.Combine(s.Source,DbNames[0]))) throw new Exception("В папке не найден KassaDB.db. Проверьте путь и тип СУБД.");
            return DbNames.Where(n=>File.Exists(Path.Combine(s.Source,n))).ToArray();
        }
        static string RclonePath { get { return Path.Combine(Root,"rclone.exe"); } }
        internal static string EnsureRclone() {
            SecureRoot(); if(File.Exists(RclonePath)) return RclonePath;
            string adjacent=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"rclone.exe");
            if(File.Exists(adjacent)) { File.Copy(adjacent,RclonePath); return RclonePath; }
            Message("Загрузка Rclone с официального сайта и проверка SHA-256…");
            ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
            string temp=Path.Combine(Root,"download-"+Guid.NewGuid().ToString("N")); Directory.CreateDirectory(temp);
            try {
                using(var web=new WebClient()) {
                    string ver=web.DownloadString("https://downloads.rclone.org/version.txt").Trim(); Match m=Regex.Match(ver,@"v\d+\.\d+\.\d+"); if(!m.Success) throw new Exception("Не удалось определить версию Rclone.");
                    string version=m.Value, file="rclone-"+version+"-windows-"+(Environment.Is64BitOperatingSystem?"amd64":"386")+".zip";
                    string url="https://downloads.rclone.org/"+version+"/"; string sums=web.DownloadString(url+"SHA256SUMS");
                    string expected=null; foreach(string line in sums.Split('\n')) { Match h=Regex.Match(line,@"^([a-fA-F0-9]{64})\s+\*?(.+?)\s*$"); if(h.Success && h.Groups[2].Value==file) expected=h.Groups[1].Value.ToLowerInvariant(); }
                    if(expected==null) throw new Exception("Не найдена контрольная сумма Rclone.");
                    string zip=Path.Combine(temp,file); web.DownloadFile(url+file,zip); if(Hash(zip)!=expected) throw new Exception("Контрольная сумма Rclone не совпала.");
                    using(var z=ZipFile.OpenRead(zip)) { var entry=z.Entries.Single(e=>e.Name=="rclone.exe"); entry.ExtractToFile(Path.Combine(temp,"rclone.exe")); }
                    File.Move(Path.Combine(temp,"rclone.exe"),RclonePath);
                }
            } finally { try { Directory.Delete(temp,true); } catch {} }
            return RclonePath;
        }
        static string Remote(Settings s) { return "yc:"+s.Bucket+"/"+Prefix+(String.IsNullOrEmpty(s.Client)?"":s.Client+"/")+(String.IsNullOrEmpty(s.Terminal)?"":s.Terminal+"/"); }
        static string Rclone(Settings s, params string[] args) {
            var env=new Dictionary<string,string>{{"RCLONE_CONFIG_YC_TYPE","s3"},{"RCLONE_CONFIG_YC_PROVIDER","Other"},{"RCLONE_CONFIG_YC_ENDPOINT",s.Endpoint},{"RCLONE_CONFIG_YC_REGION",s.Region},{"RCLONE_CONFIG_YC_ACCESS_KEY_ID",s.Access},{"RCLONE_CONFIG_YC_SECRET_ACCESS_KEY",s.Secret},{"RCLONE_CONFIG_YC_ENV_AUTH","false"},{"RCLONE_CONFIG_YC_NO_CHECK_BUCKET","true"}};
            try { return Run(EnsureRclone(),args.Concat(new[]{"--config","NUL","--contimeout","20s","--timeout","90s","--retries","3","--low-level-retries","4","--s3-no-check-bucket"}),env,3600000); }
            catch(Exception e) { throw new Exception(e.Message.Replace(s.Access,"[ключ скрыт]").Replace(s.Secret,"[ключ скрыт]")); }
        }
        internal static RemoteFile[] List(Settings s) {
            ValidateCloud(s,false); string result=Rclone(s,"lsjson",Remote(s),"--recursive","--files-only");
            return (Json.Deserialize<RemoteFile[]>(result)??new RemoteFile[0]).Where(f=> !f.IsDir && (ArchiveName(Path.GetFileName(f.Path))||NativeArchives.IsName(Path.GetFileName(f.Path)))).OrderByDescending(f=>f.ModTime).ToArray();
        }
        internal static void Snapshot(string source,string dest,string sqlite) {
            if(!File.Exists(source)) throw new Exception("Файл исчез: "+Path.GetFileName(source));
            // Online Backup API SQLite: не копируем открытый файл напрямую и не забираем WAL отдельно.
            string cmd=".backup \""+dest.Replace('\\','/')+"\"";
            Run(sqlite,new[]{"-batch","-bail","-readonly","-cmd",".timeout 20000",source,cmd},null,600000);
            if(!File.Exists(dest) || new FileInfo(dest).Length==0) throw new Exception("Не создан снимок "+Path.GetFileName(source));
            string check=Run(sqlite,new[]{"-batch","-bail","-readonly",dest,"PRAGMA quick_check;"}); if(check!="ok") throw new Exception("Ошибка SQLite quick_check: "+Path.GetFileName(source));
        }
        internal static void CheckSnapshot(string path,string sqlite){
            // Снимок уже самодостаточен: immutable не создаёт журналы около проверки.
            string uri=new Uri(Path.GetFullPath(path)).AbsoluteUri+"?mode=ro&immutable=1";
            string check=Run(sqlite,new[]{"-batch","-bail","-readonly",uri,"PRAGMA quick_check;"});
            if(check!="ok")throw new Exception("Ошибка SQLite quick_check: "+Path.GetFileName(path));
        }
        internal static void WriteArchive(string stage,string target,Manifest manifest){
            // Никогда не включаем временные WAL/SHM и прочие вспомогательные файлы.
            using(var zip=ZipFile.Open(target,ZipArchiveMode.Create)){
                foreach(var entry in manifest.Files)zip.CreateEntryFromFile(Path.Combine(stage,entry.Name),entry.Name,CompressionLevel.Optimal);
                zip.CreateEntryFromFile(Path.Combine(stage,"manifest.json"),"manifest.json",CompressionLevel.Optimal);
            }
        }
        internal static IEnumerable<string> CurrentCopyNames(Settings s){
            return SourceFiles(s).Concat(File.Exists(Path.Combine(s.Source,OptionsFile))?new[]{OptionsFile}:new string[0]);
        }
        static void CopyOptions(string source,string target){
            // Если ПРОСТОР держит файл открытым, сравниваем два последовательных чтения.
            for(int i=0;;i++){
                try{
                    try{using(var a=new FileStream(source,FileMode.Open,FileAccess.Read,FileShare.Read))using(var b=new FileStream(target,FileMode.CreateNew,FileAccess.Write,FileShare.None)){if(a.Length==0)throw new IOException("Файл настроек пуст.");a.CopyTo(b);}return;}
                    catch(IOException){
                        if(File.Exists(target))File.Delete(target);
                        using(var a=new FileStream(source,FileMode.Open,FileAccess.Read,FileShare.ReadWrite)){
                            long size=a.Length;if(size<=0)throw new IOException("Файл настроек пуст.");
                            using(var b=new FileStream(target,FileMode.CreateNew,FileAccess.Write,FileShare.None))a.CopyTo(b);
                            a.Position=0;string actual;using(var sha=SHA256.Create())actual=BitConverter.ToString(sha.ComputeHash(a)).Replace("-","").ToLowerInvariant();
                            if(a.Length==size&&new FileInfo(target).Length==size&&Hash(target)==actual)return;
                        }
                        throw new IOException("Настройки изменились при чтении.");
                    }
                }catch(IOException){if(File.Exists(target))File.Delete(target);if(i>=4)throw;Thread.Sleep(400);}
            }
        }
        internal static Manifest BuildArchive(Settings s,string target,string work) {
            string[] names=SourceFiles(s).ToArray(); foreach(string missing in ExpectedDbNames.Except(names)) Message("ВНИМАНИЕ: "+missing+" не найден, в архив не включён.");
            Directory.CreateDirectory(work); Manifest m=new Manifest{CreatedUtc=DateTime.UtcNow.ToString("o"),Computer=Environment.MachineName,Client=s.Client,Terminal=s.Terminal,SourceFolder=s.Source};
            foreach(string basePath in new[]{Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles)}){string exe=Path.Combine(basePath,"ProStore","ProStore.exe");if(File.Exists(exe)){try{m.ProstorVersion=FileVersionInfo.GetVersionInfo(exe).ProductVersion;}catch{}break;}}
            foreach(string n in names) { Message("Снимок и проверка: "+n); string p=Path.Combine(work,n); Snapshot(Path.Combine(s.Source,n),p,s.Sqlite); m.Files.Add(new Entry{Name=n,Size=new FileInfo(p).Length,Sha256=Hash(p)}); }
            if(File.Exists(Path.Combine(s.Source,OptionsFile))){string targetOptions=Path.Combine(work,OptionsFile);CopyOptions(Path.Combine(s.Source,OptionsFile),targetOptions);m.Files.Add(new Entry{Name=OptionsFile,Size=new FileInfo(targetOptions).Length,Sha256=Hash(targetOptions)});}
            File.WriteAllText(Path.Combine(work,"manifest.json"),Json.Serialize(m),Encoding.UTF8);
            WriteArchive(work,target,m);return m;
        }
        internal static Manifest VerifyExtract(string zip,string dir,string expectedClient=null,string expectedTerminal=null) {
            Directory.CreateDirectory(dir);
            if(Directory.EnumerateFileSystemEntries(dir).Any()) throw new Exception("Папка восстановления должна быть пустой.");
            using(var z=ZipFile.OpenRead(zip)) {
                var manifestEntry=z.Entries.Single(e=>e.FullName=="manifest.json"); if(manifestEntry.Length>65536) throw new Exception("Некорректный манифест.");
                Manifest m; using(var reader=new StreamReader(manifestEntry.Open())) m=Json.Deserialize<Manifest>(reader.ReadToEnd());
                if(m==null || m.Format!="ProstorBackup/1" || m.Files==null || m.Files.Count<1 || m.Files.Count>CopyFileNames.Length || !m.Files.Any(e=>e.Name=="KassaDB.db") || m.Files.Select(e=>e.Name).Distinct().Count()!=m.Files.Count || z.Entries.Count!=m.Files.Count+1) throw new Exception("Некорректный состав архива.");
                if(!String.IsNullOrEmpty(expectedClient) && m.Client!=expectedClient || !String.IsNullOrEmpty(expectedTerminal) && m.Terminal!=expectedTerminal) throw new Exception("Архив другой кассы!");
                // Разрешены только известные имена БД: защита от обхода пути при распаковке.
                foreach(var e in m.Files) {
                    if(!CopyFileNames.Contains(e.Name) || e.Size<1 || !Regex.IsMatch(e.Sha256??"",@"^[a-f0-9]{64}$")) throw new Exception("Некорректный файл в манифесте.");
                    var item=z.Entries.Single(x=>x.FullName==e.Name); if(item.Length!=e.Size) throw new Exception("Размер не совпал: "+e.Name);
                    var dest=Path.Combine(dir,e.Name); item.ExtractToFile(dest,false); if(Hash(dest)!=e.Sha256) throw new Exception("SHA-256 не совпал: "+e.Name);
                }
                return m;
            }
        }
        static void PruneLocal(string dir,int keep,bool writeLog=true) {
            // Удаляем исключительно архивы нашего формата, в каталоге этой кассы.
            foreach(var p in Directory.GetFiles(dir,"backup-*.zip").Where(p=>ArchiveName(Path.GetFileName(p))).OrderByDescending(p=>Path.GetFileName(p),StringComparer.Ordinal).Skip(keep)){File.Delete(p); if(File.Exists(p+".pending"))File.Delete(p+".pending");if(writeLog)Log("Удалена устаревшая локальная копия: "+Path.GetFileName(p));}
        }
        static void PruneCloud(Settings s) {
            var all=List(s).Where(f=>ArchiveName(f.Path)).OrderByDescending(f=>f.Path,StringComparer.Ordinal).ToArray();
            foreach(var f in all.Skip(s.Keep)){Rclone(s,"deletefile",Remote(s)+f.Path);Log("Удалена устаревшая облачная копия: "+f.Path);}
        }
        static void UploadNative(Settings s,string local,bool verifyRemote){
            // Независимое хранение: архивы ПРОСТОРа не участвуют в очистке собственных снимков.
            var existing=List(s).Where(f=>NativeArchives.IsName(f.Path)).ToDictionary(f=>f.Path,f=>f.Size,StringComparer.Ordinal);
            var files=Directory.GetFiles(local,"native-*.zip").Where(p=>NativeArchives.IsName(Path.GetFileName(p))).OrderByDescending(p=>p,StringComparer.Ordinal).ToArray();
            foreach(string file in files){
                string name=Path.GetFileName(file),remote=Remote(s)+name;long size=new FileInfo(file).Length,old;
                if(!existing.TryGetValue(name,out old)){
                    Rclone(s,"copyto",file,remote,"--checksum","--immutable");
                    var meta=Json.Deserialize<RemoteFile>(Rclone(s,"lsjson",remote,"--stat"));
                    if(meta==null||meta.Size!=size)throw new Exception("Облачный размер архива ПРОСТОРа не совпал: "+name);
                    existing[name]=size;Log("Архив ПРОСТОРа загружен: "+name);
                }else if(old!=size)throw new Exception("Облачный архив ПРОСТОРа имеет другой размер: "+name);
                if(verifyRemote&&file==files[0]){string test=Path.Combine(Root,"verify-native-"+Guid.NewGuid().ToString("N")+".zip");try{Rclone(s,"copyto",remote,test);if(Hash(file)!=Hash(test))throw new Exception("Проверка скачиванием архива ПРОСТОРа не пройдена.");}finally{if(File.Exists(test))File.Delete(test);}}
            }
            if(files.Length>0)foreach(var name in existing.Keys.OrderByDescending(x=>x,StringComparer.Ordinal).Skip(s.Keep)){Rclone(s,"deletefile",Remote(s)+name);Log("Удален старый облачный архив ПРОСТОРа: "+name);}
        }
        internal static void Backup(Settings s,bool verifyRemote) {
            SecureRoot();
            using(Mutex mutex=new Mutex(false,@"Global\ProstorBackupJob")) {
                bool locked=false; BackupHealth health=null; try { try{locked=mutex.WaitOne(0);}catch(AbandonedMutexException){locked=true;} if(!locked) throw new Exception("Резервирование уже выполняется.");
                    health=Health.Read(s);Health.Begin(health);ValidateScope(s,true); if(s.CloudEnabled)ValidateCloud(s,true); SourceFiles(s).ToArray();File.WriteAllText(StatusPath,"Выполняется: "+DateTime.Now.ToString("g"),Encoding.UTF8);
                    string id=DateTime.UtcNow.ToString("yyyyMMdd-HHmmss'Z'")+"-"+Guid.NewGuid().ToString("N").Substring(0,8), local=LocalScope(s), work=Path.Combine(Root,"work-"+id), archive=Path.Combine(local,"backup-"+id+".zip"), partial=archive+".partial";
                    Directory.CreateDirectory(local); Log("Начато: "+s.Client+"/"+s.Terminal);
                    // При повторном запуске задания в тот же день используем уже готовый снимок.
                    string today=Directory.GetFiles(local,"backup-*.zip").Where(p=>ArchiveName(Path.GetFileName(p))&&File.GetCreationTime(p).Date==DateTime.Today).OrderByDescending(p=>p,StringComparer.Ordinal).FirstOrDefault();
                    Manifest actual=null; if(!verifyRemote && today!=null){try{var previous=VerifyExtract(today,work,s.Client,s.Terminal);if(previous.Files.Select(f=>f.Name).OrderBy(n=>n).SequenceEqual(CurrentCopyNames(s).OrderBy(n=>n))){actual=previous;archive=today;Log("Повторная попытка отправки: "+Path.GetFileName(archive));}else Log("Состав баз изменился, создаём новый снимок.");}finally{if(Directory.Exists(work))Directory.Delete(work,true);}}
                    if(actual==null) {try{ actual=BuildArchive(s,partial,work); if(s.CloudEnabled)File.WriteAllText(archive+".pending","upload",Encoding.UTF8); File.Move(partial,archive); Log("Локальная копия готова: "+Path.GetFileName(archive)); } finally { if(Directory.Exists(work)) Directory.Delete(work,true); if(File.Exists(partial)) File.Delete(partial); }}
                    string absent=String.Join(", ", ExpectedDbNames.Except(actual.Files.Select(f=>f.Name)));Health.Local(health,archive,absent);
                    PruneLocal(local,s.Keep);
                    string[] nativeErrors=new string[0];
                    if(s.NativeMode>0){try{nativeErrors=NativeArchives.Import(s,local,s.Keep,Root,Log);}catch(Exception e){nativeErrors=new[]{e.Message};}}
                    // При утрате связи снимки остаются локально. Отправляем самые свежие первыми.
                    if(s.CloudEnabled){
                    foreach(string a in Directory.GetFiles(local,"backup-*.zip").Where(p=>ArchiveName(Path.GetFileName(p))&&(File.Exists(p+".pending")||p==archive)).OrderByDescending(x=>x,StringComparer.Ordinal)) {
                        string name=Path.GetFileName(a), remote=Remote(s)+name; Log("Загрузка: "+name);
                        Rclone(s,"copyto",a,remote,"--checksum","--immutable");
                        var meta=Json.Deserialize<RemoteFile>(Rclone(s,"lsjson",remote,"--stat")); if(meta==null || meta.Size!=new FileInfo(a).Length) throw new Exception("Облачный размер не совпал: "+name);
                        if(verifyRemote && a==archive) { string test=Path.Combine(Root,"verify-"+Guid.NewGuid().ToString("N")+".zip"); try { Rclone(s,"copyto",remote,test); if(Hash(a)!=Hash(test))throw new Exception("Проверка скачиванием не пройдена."); Log("Полная проверка скачиванием: OK"); } finally { if(File.Exists(test))File.Delete(test); } }
                        if(File.Exists(a+".pending"))File.Delete(a+".pending"); Health.Cloud(health,a,verifyRemote&&a==archive); Log("Подтверждена облачная копия: "+name);
                    }
                    try{PruneCloud(s);}catch(Exception e){throw new Exception("Копии загружены, но очистка старых архивов S3 не завершена: "+e.Message);}
                    }
                    if(s.NativeMode==2)UploadNative(s,local,verifyRemote);
                    if(nativeErrors.Length>0)throw new Exception("Основная копия создана, но импорт архивов ПРОСТОРа завершился с ошибкой: "+String.Join("; ",nativeErrors));
                    Health.End(health,true);
                    string result="Успешно: "+DateTime.Now.ToString("g")+" | "+Path.GetFileName(archive)+(absent.Length==0?"":" | Нет: "+absent);
                    File.WriteAllText(StatusPath,result,Encoding.UTF8); File.WriteAllText(SuccessPath,result,Encoding.UTF8); Log("Резервное копирование завершено.");Notify(s,true,(s.CloudEnabled?"Локальная и облачная копии готовы. До ":"Локальная копия готова. До ")+s.Keep+" архивов."+(absent.Length==0?"":"\nНе найдены: "+absent));
                } catch(Exception e) { if(!locked)throw; if(health!=null)Health.End(health,false); File.WriteAllText(StatusPath,"Ошибка: "+DateTime.Now.ToString("g")+" | "+e.Message,Encoding.UTF8); Log("ОШИБКА: "+e.Message);Notify(s,false,e.Message); throw; } finally { if(locked)mutex.ReleaseMutex(); }
            }
        }
        internal static string Recover(Settings s, RemoteFile f,string dest) {
            ValidateScope(s,false); if(f==null || f.Path.Contains("..") || (!f.Local && (f.Path.Contains("\\") || f.Path.StartsWith("/")))) throw new Exception("Выберите архив.");
            if(!f.Local)ValidateCloud(s,false);
            if(Directory.Exists(dest) && Directory.EnumerateFileSystemEntries(dest).Any()) throw new Exception("Выберите пустую папку. Существующие базы не перезаписываются.");
            SecureRoot(); string temp=Path.Combine(Root,"restore-"+Guid.NewGuid().ToString("N")); Directory.CreateDirectory(temp);
            try { string zip=Path.Combine(temp,"download.zip"), data=Path.Combine(temp,"data"); if(f.Local){Message("Чтение локального архива…");File.Copy(f.FullPath,zip);}else{ Message("Скачивание архива…"); Rclone(s,"copyto",Remote(s)+f.Path,zip); }if(new FileInfo(zip).Length!=f.Size) throw new Exception("Размер архива не совпал.");
                Message("Проверка SHA-256 и состава…"); Manifest m=VerifyExtract(zip,data,s.Client,s.Terminal); if(NativeArchives.IsName(Path.GetFileName(f.Path))!=(m.Origin==NativeArchives.Origin))throw new Exception("Источник архива не совпал с манифестом."); Directory.CreateDirectory(dest); var copied=new List<string>();
                try { foreach(string n in m.Files.Select(x=>x.Name)) {string d=Path.Combine(dest,n), p=d+".partial";copied.Add(p);File.Copy(Path.Combine(data,n),p,false);File.Move(p,d);copied.Remove(p);copied.Add(d); } } catch { foreach(string file in copied)try{File.Delete(file);}catch{} throw; }
                return "Источник: "+(m.Origin==NativeArchives.Origin?"ПРОСТОР":"ProStoreBackup")+"\r\nКопия проверена и распакована: "+m.Client+"/"+m.Terminal+". Файлов: "+m.Files.Count+".\r\n"+dest+"\r\nИсходная папка: "+(m.SourceFolder??"неизвестна")+"; версия ПРОСТОР: "+(m.ProstorVersion??"не определена");
            } finally { Directory.Delete(temp,true); }
        }
        internal static void RollbackConfig(string path,byte[] previous){
            // При отказе планировщика не оставляем новые параметры под старым заданием.
            if(previous==null){if(File.Exists(path))File.Delete(path);return;}
            string temp=path+"."+Guid.NewGuid().ToString("N")+".rollback";
            try{File.WriteAllBytes(temp,previous);if(File.Exists(path))File.Replace(temp,path,null);else File.Move(temp,path);}
            finally{if(File.Exists(temp))File.Delete(temp);}
        }
        // XML-схема планировщика не допускает ServiceAccount в LogonType.
        // SYSTEM передаём явно при регистрации, а SID фиксируем в Principal.
        internal static string TaskXml(string app,DateTime day,TimeSpan time){
            string escaped=System.Security.SecurityElement.Escape(app);
            return "<?xml version=\"1.0\" encoding=\"UTF-16\"?><Task version=\"1.2\" xmlns=\"http://schemas.microsoft.com/windows/2004/02/mit/task\"><Triggers><CalendarTrigger><StartBoundary>"+day.Date.Add(time).ToString("yyyy-MM-ddTHH:mm:ss")+"</StartBoundary><Enabled>true</Enabled><ScheduleByDay><DaysInterval>1</DaysInterval></ScheduleByDay></CalendarTrigger></Triggers><Principals><Principal id=\"Author\"><UserId>S-1-5-18</UserId><RunLevel>HighestAvailable</RunLevel></Principal></Principals><Settings><MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy><DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries><StopIfGoingOnBatteries>false</StopIfGoingOnBatteries><StartWhenAvailable>true</StartWhenAvailable><Enabled>true</Enabled><Hidden>false</Hidden><ExecutionTimeLimit>PT4H</ExecutionTimeLimit><RestartOnFailure><Interval>PT30M</Interval><Count>3</Count></RestartOnFailure></Settings><Actions Context=\"Author\"><Exec><Command>"+escaped+"</Command><Arguments>--backup</Arguments></Exec></Actions></Task>";
        }
        internal static void Install(Settings s) {
            ValidateScope(s,true);if(s.CloudEnabled)ValidateCloud(s,true); SourceFiles(s).ToArray(); TimeSpan time; if(!TimeSpan.TryParseExact(s.Time,@"hh\:mm",null,out time))throw new Exception("Укажите время в формате ЧЧ:ММ.");
            SecureRoot(); string here=Application.ExecutablePath; if(!String.Equals(here,App,StringComparison.OrdinalIgnoreCase)) File.Copy(here,App,true);
            if(s.CloudEnabled)EnsureRclone();
            // Служебное задание не должно запускать sqlite3.exe из пользовательского каталога.
            string pinnedSqlite=Path.Combine(Root,"sqlite3.exe");
            if(!String.Equals(Path.GetFullPath(s.Sqlite),pinnedSqlite,StringComparison.OrdinalIgnoreCase)) { Run(s.Sqlite,new[]{"-version"}); File.Copy(s.Sqlite,pinnedSqlite,true); Run(pinnedSqlite,new[]{"-version"}); }
            s.Sqlite=pinnedSqlite;
            // Смена реквизитов облака требует заново подтвердить доступ и загрузку.
            Settings previous=null;byte[] previousConfig=File.Exists(Config)?File.ReadAllBytes(Config):null;try{if(previousConfig!=null)previous=Load();}catch{}
            Save(s);
            // Планировщик: запуск от SYSTEM, пропущенный запуск после включения ПК, повтор при ошибке.
            string xml=Path.Combine(Root,"task.xml"); string body=TaskXml(App,DateTime.Today,time);
            try{File.WriteAllText(xml,body,Encoding.Unicode); Run("schtasks.exe",new[]{"/Create","/TN",TaskName,"/XML",xml,"/RU","SYSTEM","/F"});}
            catch(Exception e){
                try{RollbackConfig(Config,previousConfig);}catch(Exception rollback){throw new Exception("Ошибка планировщика: "+e.Message+"\r\nНе удалось вернуть предыдущие настройки: "+rollback.Message);}
                throw new Exception("Планировщик Windows не принял задание. Предыдущие настройки сохранены.\r\n"+e.Message);
            }
            if(previous!=null&&s.CloudEnabled&&(previous.Access!=s.Access||previous.Secret!=s.Secret)){
                var h=Health.Read(s);h.CloudArchive="";h.CloudUtc="";h.CloudSize=0;h.CloudCheck="";h.Attempt="";Health.Save(h);
            }
            Log("Ежедневное задание установлено: "+s.Time);
        }
        internal static string ReadStatus() { string s=File.Exists(StatusPath)?File.ReadAllText(StatusPath):"Копирование ещё не запускалось"; string task; try {var doc=new XmlDocument();doc.LoadXml(Run("schtasks.exe",new[]{"/Query","/TN",TaskName,"/XML"},null,10000).TrimStart('\ufeff')); var enabled=doc.SelectSingleNode("/*[local-name()='Task']/*[local-name()='Settings']/*[local-name()='Enabled']"); task=(enabled!=null&&enabled.InnerText=="false")?"Ежедневное задание отключено":"Ежедневное задание включено";}catch{task="Состояние задания не подтверждено";} string good=File.Exists(SuccessPath)?File.ReadAllText(SuccessPath):"Нет подтверждённых копий"; return task+"\r\n"+s+(s==good?"":"\r\nПоследняя копия: "+good); }
        internal static void SelfTest(string sqlite,string root) {
            var taskXml=new XmlDocument();taskXml.LoadXml(TaskXml(@"C:\ProgramData\ProStoreBackup\ProStoreBackup.exe",new DateTime(2026,12,31),TimeSpan.FromHours(3)));
            if(taskXml.SelectSingleNode("//*[local-name()='LogonType']")!=null||taskXml.SelectSingleNode("//*[local-name()='UserId']").InnerText!="S-1-5-18"||taskXml.SelectSingleNode("//*[local-name()='StartBoundary']").InnerText!="2026-12-31T03:00:00"||taskXml.SelectSingleNode("//*[local-name()='Arguments']").InnerText!="--backup")throw new Exception("Task XML regression");
            DonationButton.SelfTest(root);Health.SelfTest(root);SourceDiscovery.SelfTest(root);NativeArchives.SelfTest(sqlite,root);
            string russian="Ошибка: отказано в доступе.";
            foreach(int code in new[]{65001,866,1251,1200,1201}){var enc=Encoding.GetEncoding(code);var bytes=enc.GetBytes(russian);if(code==1200||code==1201)bytes=enc.GetPreamble().Concat(bytes).ToArray();if(DecodeToolOutput(bytes,"schtasks.exe")!=russian)throw new Exception("Windows error encoding "+code);}
            const string xml="<Task><Text>Касса</Text></Task>";if(DecodeToolOutput(Encoding.Unicode.GetBytes(xml),"schtasks.exe")!=xml)throw new Exception("Task XML UTF-16 decoding");
            string rollbackFile=Path.Combine(root,"rollback-test");File.WriteAllText(rollbackFile,"new");RollbackConfig(rollbackFile,Encoding.UTF8.GetBytes("old"));if(File.ReadAllText(rollbackFile)!="old")throw new Exception("Settings rollback failed");RollbackConfig(rollbackFile,null);if(File.Exists(rollbackFile))throw new Exception("New settings rollback failed");

            // Проверяем новый и прежний путь на синтетических каталогах, не касаясь ProgramData.
            string installParent=Path.Combine(root,"install-test");
            string fresh=SelectRoot(installParent);
            if(Path.GetFileName(fresh)!="ProStoreBackup"||TaskForRoot(fresh)!="ProStoreBackup-Daily")throw new Exception("Неверное имя новой установки.");
            string legacy=Path.Combine(installParent,"ProstorBackup");Directory.CreateDirectory(legacy);
            if(SelectRoot(installParent)!=legacy||TaskForRoot(legacy)!="ProstorBackup-Daily")throw new Exception("Нарушена совместимость старой установки.");
            var clean=new Settings{Client="Магазин на Ленина",Terminal="Касса 1",LocalDir=Path.Combine(root,"copies")};
            ValidateScope(clean,true);if(!LocalScope(clean).EndsWith(Path.Combine("Магазин на Ленина","Касса 1")))throw new Exception("Unicode path");
            foreach(string invalid in new[]{"../bad","CON","LPT1.txt","name.","some/name"}){bool rejected=false;try{ValidateId(invalid,"test");}catch{rejected=true;}if(!rejected)throw new Exception("Unsafe name accepted");}
            ValidateScope(clean,true); if(clean.CloudEnabled||clean.MaxEnabled||clean.Bucket!=""||clean.MaxChat!=""||clean.Access!=""||clean.Secret!=""||clean.MaxToken!="")throw new Exception("Настройки по умолчанию не должны содержать облачные данные.");
            string localBefore=LocalScope(clean);clean.Bucket="test-bucket";if(LocalScope(clean)!=localBefore)throw new Exception("Локальный путь не должен зависеть от бакета.");
            clean.Access="test";clean.Secret="test";clean.Endpoint="http://example.test";bool httpsOnly=false;try{ValidateCloud(clean,true);}catch{httpsOnly=true;}if(!httpsOnly)throw new Exception("Незащищённый endpoint должен быть отклонён.");clean.Endpoint="https://example.test";clean.Region="test-region";ValidateCloud(clean,true);
            Directory.CreateDirectory(root); string source=Path.Combine(root,"source"), stage=Path.Combine(root,"stage"), restored=Path.Combine(root,"restored"), zip=Path.Combine(root,"test.zip"); Directory.CreateDirectory(source);
            foreach(string n in DbNames) Run(sqlite,new[]{Path.Combine(source,n),"CREATE TABLE test(id INTEGER PRIMARY KEY, title TEXT); INSERT INTO test VALUES(1,'hello');"});
            File.WriteAllText(Path.Combine(source,OptionsFile),"test settings");
            BuildArchive(new Settings{Source=source,Sqlite=sqlite,Client="Магазин на Ленина",Terminal="Касса 1"},zip,stage);
            VerifyExtract(zip,restored,"Магазин на Ленина","Касса 1");if(File.ReadAllText(Path.Combine(restored,OptionsFile))!="test settings")throw new Exception("Settings restore failed"); foreach(string n in DbNames) if(Run(sqlite,new[]{Path.Combine(restored,n),"SELECT title FROM test;"})!="hello")throw new Exception("Проверка восстановления не пройдена.");
            // Архив старой версии содержит только три основных файла и должен по-прежнему восстанавливаться.
            string oldSource=Path.Combine(root,"old-source"),oldZip=Path.Combine(root,"old.zip");Directory.CreateDirectory(oldSource);
            foreach(string n in ExpectedDbNames)File.Copy(Path.Combine(source,n),Path.Combine(oldSource,n));
            var oldManifest=BuildArchive(new Settings{Source=oldSource,Sqlite=sqlite,Client="test",Terminal="01"},oldZip,Path.Combine(root,"old-stage"));
            if(oldManifest.Files.Count!=3||VerifyExtract(oldZip,Path.Combine(root,"old-restored"),"test","01").Files.Count!=3)throw new Exception("Legacy archive restore failed");
            bool blocked=false; try{VerifyExtract(zip,restored);}catch{blocked=true;} if(!blocked)throw new Exception("Не заблокирована запись в заполненную папку.");
            blocked=false; try{VerifyExtract(zip,Path.Combine(root,"wrong"),"other","01");}catch{blocked=true;} if(!blocked)throw new Exception("Не заблокировано восстановление чужого архива.");
            string prune=Path.Combine(root,"prune");Directory.CreateDirectory(prune);foreach(string n in new[]{"backup-20261228-030000Z-aabbccdd.zip","backup-20261229-030000Z-aabbccdd.zip","backup-20261230-030000Z-aabbccdd.zip","backup-unrelated.zip","notes.txt"})File.WriteAllText(Path.Combine(prune,n),"test");PruneLocal(prune,2,false);if(Directory.GetFiles(prune).Length!=4||File.Exists(Path.Combine(prune,"backup-20261228-030000Z-aabbccdd.zip"))||!File.Exists(Path.Combine(prune,"backup-unrelated.zip")))throw new Exception("Ошибка проверки срока хранения.");
            File.WriteAllText(Path.Combine(root,"PASS.txt"),"SYSTEM task XML, UTF-8/OEM/ANSI/UTF-16 tool output, settings rollback, Native archive import, original ZIP preserved, settings copy, Source discovery, Unicode safe names, legacy archive restore, Dashboard health, no false green, status scope, seven day timeline, donation icons, 50 captions, non-repeating rotation, state migration, clean defaults, current/legacy installation paths, local scope, HTTPS validation, SQLite backup, quick_check, ZIP, SHA-256, restore, non-empty destination, wrong client, retention filter: PASS");
        }
    }
    static class Program {
        [STAThread] static int Main(string[] args){try{if(args.Length>0&&args[0]=="--selftest"){Core.SelfTest(args[1],args[2]);return 0;}if(args.Length>0&&args[0]=="--backup"){Core.Backup(Core.Load(),false);return 0;}Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);Application.Run(new MainForm());return 0;}catch(Exception e){if(args.Length>0&&args[0]=="--selftest")try{File.WriteAllText(Path.Combine(args[2],"FAIL.txt"),e.ToString());}catch{}else Core.Log(e.Message);if(args.Length==0)MessageBox.Show(e.Message);return 1;}}
    }
}
