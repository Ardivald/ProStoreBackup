using System;
using System.IO;
using System.Linq;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Web.Script.Serialization;
using System.Xml;

namespace ProStoreBackup {
    // Машиночитаемая история подтверждений. В паспорт не записываются ключи или токены.
    public class BackupHealth {
        public string Scope="", Attempt="", AttemptUtc="", Error="", LocalArchive="", LocalUtc="", CloudArchive="", CloudUtc="", CloudCheck="", Missing="";
        public long LocalSize, CloudSize;
    }
    internal sealed class BackupOverview {
        public string Task="unknown", Headline="", Detail="", LocalTitle="", LocalDetail="", CloudTitle="", CloudDetail="", TaskTitle="", TaskDetail="";
        public int Tone,LocalTone,CloudTone,TaskTone; // 0 нейтральный, 1 подтверждено, 2 внимание, 3 ошибка
    }
    static class Health {
        internal static readonly string StatusFile=Path.Combine(Core.Root,"health.json");
        static string Stamp(){return DateTime.UtcNow.ToString("o",CultureInfo.InvariantCulture);}
        internal static string Scope(Settings s){
            // Смена точки, исходной папки или назначения не переиспользует прежнее подтверждение.
            string local=Core.LocalBase(s),source=s.Source??"";
            try{if(source.Length>0)source=Path.GetFullPath(source);}catch{}
            string value=String.Join("\n",new[]{s.Client??"",s.Terminal??"",source.ToUpperInvariant(),local.ToUpperInvariant(),s.CloudEnabled?"S3":"local",s.CloudEnabled?s.Endpoint??"":"",s.CloudEnabled?s.Region??"":"",s.CloudEnabled?s.Bucket??"":"","copy-format-032",s.NativeMode.ToString(CultureInfo.InvariantCulture)});
            using(var sha=SHA256.Create())return Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(value)));
        }
        internal static BackupHealth Read(Settings s,string path=null) {
            string scope=Scope(s);path=path??StatusFile;
            try {if(File.Exists(path)){var data=new JavaScriptSerializer().Deserialize<BackupHealth>(File.ReadAllText(path));if(data!=null&&data.Scope==scope)return data;}}catch{}
            return new BackupHealth{Scope=scope};
        }
        internal static void Save(BackupHealth h,string path=null) {
            path=path??StatusFile;string temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
            try{File.WriteAllText(temp,new JavaScriptSerializer().Serialize(h),Encoding.UTF8);if(File.Exists(path))File.Replace(temp,path,null);else File.Move(temp,path);}
            catch{try{if(File.Exists(temp))File.Delete(temp);}catch{} /* Ошибка отображения не останавливает копирование. */}
        }
        internal static void Begin(BackupHealth h){h.Attempt="running";h.AttemptUtc=Stamp();h.Error="";Save(h);}
        internal static DateTime ParseUtc(string value){DateTime dt;return DateTime.TryParse(value,CultureInfo.InvariantCulture,DateTimeStyles.RoundtripKind,out dt)?dt.ToUniversalTime():DateTime.MinValue;}
        internal static string ArchiveTime(string archive){
            DateTime stamp;string n=Path.GetFileName(archive);if(n.StartsWith("backup-")&&n.Length>=23&&DateTime.TryParseExact(n.Substring(7,16),"yyyyMMdd-HHmmss'Z'",CultureInfo.InvariantCulture,DateTimeStyles.AssumeUniversal|DateTimeStyles.AdjustToUniversal,out stamp))return stamp.ToString("o",CultureInfo.InvariantCulture);
            return "";
        }
        internal static void Local(BackupHealth h,string archive,string missing){h.LocalArchive=Path.GetFileName(archive);h.LocalUtc=ArchiveTime(archive);h.LocalSize=new FileInfo(archive).Length;h.Missing=missing;Save(h);}
        internal static void Cloud(BackupHealth h,string archive,bool downloaded){
            // Повторная отправка старого архива не делает его более свежим.
            string when=ArchiveTime(archive);if(ParseUtc(when)<ParseUtc(h.CloudUtc))return;
            if(h.CloudArchive!=Path.GetFileName(archive)||downloaded||String.IsNullOrEmpty(h.CloudCheck))h.CloudCheck=downloaded?"download":"size";
            h.CloudArchive=Path.GetFileName(archive);h.CloudUtc=when;h.CloudSize=new FileInfo(archive).Length;Save(h);
        }
        internal static void End(BackupHealth h,bool success,string error=""){h.Attempt=success?"success":"error";h.Error=error;Save(h);}
        internal static string Schedule(Settings s){
            try{
                var doc=new XmlDocument();doc.LoadXml(Core.Run("schtasks.exe",new[]{"/Query","/TN",Core.TaskName,"/XML"},null,10000).TrimStart('\ufeff'));
                var enabled=doc.SelectSingleNode("/*[local-name()='Task']/*[local-name()='Settings']/*[local-name()='Enabled']");
                if(enabled!=null&&String.Equals(enabled.InnerText,"false",StringComparison.OrdinalIgnoreCase))return "disabled";
                var triggerEnabled=doc.SelectSingleNode("//*[local-name()='CalendarTrigger']/*[local-name()='Enabled']");if(triggerEnabled!=null&&String.Equals(triggerEnabled.InnerText,"false",StringComparison.OrdinalIgnoreCase))return "disabled";
                var principal=doc.SelectSingleNode("//*[local-name()='Principal']/*[local-name()='UserId']");if(principal==null||!(principal.InnerText=="S-1-5-18"||String.Equals(principal.InnerText,"SYSTEM",StringComparison.OrdinalIgnoreCase)||String.Equals(principal.InnerText,@"NT AUTHORITY\SYSTEM",StringComparison.OrdinalIgnoreCase)))return "mismatch";
                var command=doc.SelectSingleNode("//*[local-name()='Exec']/*[local-name()='Command']");var args=doc.SelectSingleNode("//*[local-name()='Exec']/*[local-name()='Arguments']");
                var boundary=doc.SelectSingleNode("//*[local-name()='CalendarTrigger']/*[local-name()='StartBoundary']");var daily=doc.SelectSingleNode("//*[local-name()='ScheduleByDay']/*[local-name()='DaysInterval']");
                DateTime start;if(command==null||args==null||boundary==null||daily==null||daily.InnerText!="1"||args.InnerText.Trim()!="--backup"||!String.Equals(command.InnerText.Trim('"'),Core.App,StringComparison.OrdinalIgnoreCase)||!File.Exists(Core.App)||!DateTime.TryParse(boundary.InnerText,out start)||start.ToString("HH:mm")!=s.Time)return "mismatch";
                return "enabled";
            }catch{return "unknown";}
        }
        static string DateLabel(string value){DateTime dt=ParseUtc(value);if(dt==DateTime.MinValue)return "Дата не подтверждена";var local=dt.ToLocalTime();return (local.Date==DateTime.Today?"Сегодня":local.Date==DateTime.Today.AddDays(-1)?"Вчера":local.ToString("dd.MM.yyyy"))+" · "+local.ToString("HH:mm");}
        static bool Fresh(string value,DateTime now){var dt=ParseUtc(value);return dt!=DateTime.MinValue&&dt<=now.AddMinutes(5)&&now-dt<=TimeSpan.FromHours(26);}
        internal static BackupOverview Evaluate(Settings s,BackupHealth h,string task,bool configured,bool dirty,DateTime now,bool localExists){
            if(!configured)task="unknown";var o=new BackupOverview{Task=task};bool localFresh=localExists&&Fresh(h.LocalUtc,now),cloudFresh=Fresh(h.CloudUtc,now)&&h.CloudSize>0;bool running=h.Attempt=="running"&&ParseUtc(h.AttemptUtc)>now.AddHours(-4)&&ParseUtc(h.AttemptUtc)<=now.AddMinutes(5);
            o.LocalTone=localFresh?1:2;o.LocalTitle=localFresh?"Копия готова":localExists?"Копия устарела":"Не подтверждена";o.LocalDetail=localExists?DateLabel(h.LocalUtc)+"\n"+(h.LocalSize/1048576.0).ToString("0.0")+" МБ · ZIP":"Создайте проверенную копию";
            o.CloudTone=!s.CloudEnabled?0:cloudFresh?1:2;o.CloudTitle=!s.CloudEnabled?"Не подключено":cloudFresh?"Копия загружена":String.IsNullOrEmpty(h.CloudUtc)?"Не подтверждена":"Копия устарела";o.CloudDetail=!s.CloudEnabled?"Локальный режим\nМожно подключить S3":String.IsNullOrEmpty(h.CloudUtc)?"Ожидает успешной загрузки":DateLabel(h.CloudUtc)+"\n"+(h.CloudCheck=="download"?"Проверено скачиванием":"Размер проверен при загрузке");
            o.TaskTone=task=="enabled"?1:task=="disabled"||task=="mismatch"?2:0;o.TaskTitle=task=="enabled"?"Включено":task=="disabled"?"Приостановлено":task=="mismatch"?"Нужно обновить":"Не подтверждено";o.TaskDetail=task=="enabled"?"Каждый день в "+s.Time+"\nРаботает без входа в Windows":task=="disabled"?"Копии остаются на месте":"Проверьте и включите задание";
            if(dirty&&configured){o.Tone=2;o.Headline="Есть несохранённые настройки";o.Detail="Карточки показывают действующую конфигурацию. Примените изменения, чтобы обновить расписание.";}
            else if(!configured){o.Tone=0;o.Headline="Настроим резервное копирование";o.Detail="Выберите кассу, хранение и время; затем запустите первую проверку. Старый компьютер для восстановления не нужен.";}
            else if(running){o.Tone=0;o.Headline="Копирование запущено";o.Detail="Обновите состояние после завершения. Прежние подтверждения показаны в карточках.";}
            else if(h.Attempt=="error"||h.Attempt=="running"){o.Tone=3;o.Headline="Требуется внимание";o.Detail=h.Attempt=="running"?"Последний запуск не завершился. Проверьте журнал и состояние задания.":"Последнее копирование завершилось ошибкой. Откройте журнал, чтобы увидеть причину.";}
            else if(h.Attempt!="success"||task!="enabled"||!localFresh||(s.CloudEnabled&&!cloudFresh)){o.Tone=2;o.Headline="Нужно подтвердить резервирование";o.Detail="Проверьте карточки ниже. Необходимы свежая копия и включённое ежедневное задание.";}
            else if(!String.IsNullOrEmpty(h.Missing)){o.Tone=2;o.Headline="Копии есть, но не полный состав";o.Detail="В момент копирования не обнаружены: "+h.Missing+". Убедитесь, что эти базы не нужны кассе.";}
            else {o.Tone=1;o.Headline="Резервирование работает";o.Detail=s.CloudEnabled?"Свежие локальная и облачная копии подтверждены последним запуском. Расписание включено.":"Свежая локальная копия подтверждена. Расписание включено; облако не настроено.";}
            return o;
        }
        internal static bool[] LocalDays(Settings s,DateTime today) {
            if(String.IsNullOrWhiteSpace(s.Client)||String.IsNullOrWhiteSpace(s.Terminal))return null;
            var days=new bool[7];try{string scope=Core.LocalScope(s);if(!Directory.Exists(scope))return days;foreach(var path in Directory.GetFiles(scope,"backup-*.zip")){
                if(new FileInfo(path).Length<=0||!System.Text.RegularExpressions.Regex.IsMatch(Path.GetFileName(path),@"^backup-\d{8}-\d{6}Z-[a-f0-9]{8}\.zip$"))continue;var utc=ParseUtc(ArchiveTime(path));if(utc==DateTime.MinValue)continue;int i=6-(today.Date-utc.ToLocalTime().Date).Days;if(i>=0&&i<7)days[i]=true;
            }return days;}catch{return null;}
        }
        internal static BackupOverview ReadOverview(Settings s,bool configured,bool dirty){
            var h=Read(s);bool exists=false;try{if(!String.IsNullOrEmpty(h.LocalArchive)&&Path.GetFileName(h.LocalArchive)==h.LocalArchive){var file=new FileInfo(Path.Combine(Core.LocalScope(s),h.LocalArchive));exists=file.Exists&&file.Length==h.LocalSize&&h.LocalSize>0;}}catch{}
            return Evaluate(s,h,Schedule(s),configured,dirty,DateTime.UtcNow,exists);
        }
        internal static void SelfTest(string root){
            var s=new Settings{Client="test",Terminal="01",Source=root,LocalDir=root,CloudEnabled=true};var h=new BackupHealth{Scope=Scope(s),Attempt="success",LocalUtc=DateTime.UtcNow.AddHours(-1).ToString("o"),CloudUtc=DateTime.UtcNow.AddHours(-1).ToString("o"),LocalSize=100,CloudSize=100,CloudCheck="size"};
            var now=DateTime.UtcNow;if(Evaluate(s,h,"enabled",true,false,now,true).Tone!=1)throw new Exception("Health fresh state failed");
            if(Evaluate(s,h,"enabled",true,true,now,true).Tone==1||Evaluate(s,h,"disabled",true,false,now,true).Tone==1||Evaluate(s,h,"enabled",true,false,now,false).Tone==1||Evaluate(s,h,"enabled",true,false,now.AddDays(2),true).Tone==1)throw new Exception("Health false green");
            h.Attempt="error";if(Evaluate(s,h,"enabled",true,false,now,true).Tone!=3)throw new Exception("Health error not visible");h.Attempt="success";h.Missing="EgaisDB.db";if(Evaluate(s,h,"enabled",true,false,now,true).Tone!=2)throw new Exception("Health missing DB not visible");
            var file=Path.Combine(root,"test-health.json");Directory.CreateDirectory(root);Save(h,file);if(Read(s,file).Missing!="EgaisDB.db")throw new Exception("Health persistence failed");s.Bucket="another";if(Read(s,file).LocalSize!=0)throw new Exception("Health scope mismatch");
            if(ArchiveTime("backup-20261231-010203Z-aabbccdd.zip")!="2026-12-31T01:02:03.0000000Z")throw new Exception("Health archive timestamp");
            var scope=Core.LocalScope(s);Directory.CreateDirectory(scope);var today=DateTime.Today;
            foreach(int age in new[]{0,2,8}){string stamp=today.AddDays(-age).AddHours(12).ToUniversalTime().ToString("yyyyMMdd-HHmmss'Z'",CultureInfo.InvariantCulture);File.WriteAllText(Path.Combine(scope,"backup-"+stamp+"-aabbccdd.zip"),"presence");}
            var days=LocalDays(s,today);if(days==null||days.Count(x=>x)!=2||!days[6]||!days[4])throw new Exception("Archive timeline filter");
            s.Client="";if(LocalDays(s,today)!=null)throw new Exception("Archive timeline scope");
        }
    }
}
