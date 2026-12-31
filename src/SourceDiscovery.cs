using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;

namespace ProStoreBackup {
    internal sealed class SourceSearch {
        public readonly List<string> Folders=new List<string>();
        public int Checked;
        public bool Postgres;
    }
    static class SourceDiscovery {
        // Поиск только в типичных каталогах ПРОСТОР; не обходим весь диск и чужие документы.
        internal static SourceSearch Find() {
            var installs=new[]{Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles)}.Where(x=>!String.IsNullOrEmpty(x)).Select(p=>Path.Combine(p,"ProStore")).Distinct(StringComparer.OrdinalIgnoreCase);
            var locals=new List<string>{Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData)};
            string profile=Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            if(!String.IsNullOrEmpty(profile)){locals.Add(Path.Combine(profile,"AppData","Local"));locals.Add(Path.Combine(profile,"AppData","Roaming"));}
            // При запуске от администратора или в изолированной среде профиль кассира может отличаться.
            try {
                string parent=Path.GetDirectoryName(profile);
                if(!String.IsNullOrEmpty(parent))foreach(string p in Directory.EnumerateDirectories(parent)){
                    try{if((File.GetAttributes(p)&FileAttributes.ReparsePoint)!=0)continue;locals.Add(Path.Combine(p,"AppData","Local"));locals.Add(Path.Combine(p,"AppData","Roaming"));}catch{}
                }
            }catch{}
            return Search(installs,locals,Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData));
        }
        internal static SourceSearch Search(IEnumerable<string> installs,IEnumerable<string> locals,string common) {
            var result=new SourceSearch();var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            Action<string> add=p=>{try{
                if(String.IsNullOrWhiteSpace(p))return;
                string path=Path.GetFullPath(p);if(!seen.Add(path))return;result.Checked++;
                if(File.Exists(Path.Combine(path,"KassaDB.db")))result.Folders.Add(path);
            }catch{}};
            foreach(string home in installs){
                try{
                    string ini=Path.Combine(home,"options.ini");
                    if(File.Exists(ini))foreach(string line in File.ReadAllLines(ini,Encoding.GetEncoding(1251))){
                        Match db=Regex.Match(line,@"^\s*UsePGSQL\s*=\s*(\d+)",RegexOptions.IgnoreCase);if(db.Success&&db.Groups[1].Value!="0")result.Postgres=true;
                        Match m=Regex.Match(line,@"^\s*BaseDir\s*=\s*(.+?)\s*$",RegexOptions.IgnoreCase);if(!m.Success)continue;
                        string raw=Environment.ExpandEnvironmentVariables(m.Groups[1].Value.Trim().Trim('"'));
                        if(!String.IsNullOrEmpty(raw))add(Path.IsPathRooted(raw)?raw:Path.Combine(home,raw));
                    }
                }catch{}
                add(home);add(Path.Combine(home,"SQLITE"));add(Path.Combine(home,"DATA"));add(Path.Combine(home,"BASE"));
            }
            if(!String.IsNullOrEmpty(common)){string p=Path.Combine(common,"ProStore");add(p);add(Path.Combine(p,"SQLITE"));add(Path.Combine(p,"DATA"));}
            foreach(string local in locals.Where(x=>!String.IsNullOrEmpty(x)).Distinct(StringComparer.OrdinalIgnoreCase)){
                string p=Path.Combine(local,"ProStore");add(p);add(Path.Combine(p,"SQLITE"));add(Path.Combine(p,"DATA"));
                foreach(string name in new[]{"Program Files (x86)","Program Files"}){p=Path.Combine(local,"VirtualStore",name,"ProStore");add(p);add(Path.Combine(p,"SQLITE"));add(Path.Combine(p,"DATA"));}
            }
            return result;
        }
        internal static void SelfTest(string root){
            string install=Path.Combine(root,"discover-install"),local=Path.Combine(root,"discover-profile","AppData","Local"),data=Path.Combine(local,"ProStore");
            Directory.CreateDirectory(install);Directory.CreateDirectory(data);
            File.WriteAllText(Path.Combine(install,"options.ini"),";BaseDir=not-configured\r\nUsePGSQL=0");
            File.WriteAllText(Path.Combine(data,"KassaDB.db"),"test");
            var r=Search(new[]{install},new[]{local},null);
            if(r.Folders.Count!=1||r.Folders[0]!=data||r.Postgres)throw new Exception("Default LocalAppData discovery failed");
            string alt=Path.Combine(install,"other");Directory.CreateDirectory(alt);File.WriteAllText(Path.Combine(alt,"KassaDB.db"),"test");
            File.WriteAllText(Path.Combine(install,"options.ini"),"BaseDir=other\r\nUsePGSQL=0");
            r=Search(new[]{install},new[]{local},null);if(r.Folders.Count!=2||!r.Folders.Contains(alt))throw new Exception("Ambiguous/relative BaseDir discovery failed");
            File.WriteAllText(Path.Combine(install,"options.ini"),"UsePGSQL=1");if(!Search(new[]{install},new[]{local},null).Postgres)throw new Exception("PostgreSQL detection failed");
        }
    }
}
