using System;using System.IO;using System.Linq;using System.Drawing;using System.Windows.Forms;using System.Reflection;using ProStoreBackup;
class Preview033 {
 static BindingFlags flags=BindingFlags.Instance|BindingFlags.NonPublic;
 static object Call(MainForm f,string n,params object[] a){return typeof(MainForm).GetMethod(n,flags).Invoke(f,a);}
 static void Set(MainForm f,string n,object a){typeof(MainForm).GetField(n,flags).SetValue(f,a);}
 static object Get(MainForm f,string n){return typeof(MainForm).GetField(n,flags).GetValue(f);}
 static void Capture(MainForm f,string dir,string name){f.PerformLayout();f.Invalidate(true);f.Update();Application.DoEvents();using(var b=new Bitmap(f.Width,f.Height)){f.DrawToBitmap(b,new Rectangle(0,0,b.Width,b.Height));b.Save(Path.Combine(dir,name+".png"));}}
 static void Assert(bool ok,string msg){if(!ok)throw new Exception(msg);}
 static void WaitList(MainForm f){
   var deadline=DateTime.UtcNow.AddSeconds(15);
   while((bool)Get(f,"busy")&&DateTime.UtcNow<deadline){Application.DoEvents();System.Threading.Thread.Sleep(10);}
   Application.DoEvents();Assert(!(bool)Get(f,"busy"),"Archive listing timed out");Assert(((Panel)Get(f,"content")).Enabled&&!((ProgressBar)Get(f,"busyProgress")).Visible,"Archive listing left controls disabled");
 }
 static RemoteFile[] TestListing(Settings s,bool local){
   if(local)return Core.ListLocal(s);
   // Облако имитируется: проверяем запрос нужной области без реальных ключей и сети.
   var file=new RemoteFile{Path="backup-20261231-030000Z-aabbccdd.zip",Size=1572864,ModTime="2026-12-31T03:00:00Z"};
   if(!String.IsNullOrEmpty(s.Client))return new[]{file};
   file.Path="Магазин на Ленина/Касса 1/"+file.Path;
   return new[]{file,new RemoteFile{Path="Другая точка/Касса 2/backup-20261230-030000Z-aabbccdd.zip",Size=1048576,ModTime="2026-12-30T03:00:00Z"}};
 }
 static void Fixture(string root,string client,string terminal,string name,int size){
   // Файлы предназначены только для проверки отображения списка, не восстановления.
   string folder=Path.Combine(root,client,terminal);Directory.CreateDirectory(folder);File.WriteAllBytes(Path.Combine(folder,name),new byte[size]);
 }
 static void AssertScope(MainForm f,int count,bool all,bool local){
   WaitList(f);var list=(ListView)Get(f,"archives");var files=(RemoteFile[])Get(f,"files");var settings=(Settings)Get(f,"listedSettings");
   Assert(list.Visible&&list.Items.Count==count&&files.Length==count,"Incorrect archive count");
   Assert(settings!=null&&(String.IsNullOrEmpty(settings.Client)&&String.IsNullOrEmpty(settings.Terminal))==all,"Incorrect scope");
   Assert(files.All(file=>file.Local==local),"Wrong storage");
   Assert(!((Button)Get(f,"restoreButton")).Enabled,"Old selection not cleared");
 }
 static DonationButton FindDonation(Control parent){foreach(Control child in parent.Controls){var button=child as DonationButton;if(button!=null)return button;button=FindDonation(child);if(button!=null)return button;}return null;}
 static void VerifyDonation(MainForm f){
   var button=FindDonation(f);Assert(button!=null&&button.Visible&&button.ShowCaption,"Donation caption not visible");
   Assert(button.Parent.ClientRectangle.Contains(button.Bounds),"Donation button outside footer");
   Assert(button.Parent.Controls.OfType<Label>().All(label=>label.Bottom<=button.Top),"Donation overlaps version");
   // Проверяем все подписи, включая самые длинные, на нескольких масштабах.
   using(var g=button.CreateGraphics())foreach(float zoom in new[]{1f,1.25f,1.5f,2f}){
     int height=(int)(68*zoom),width=(int)(188*zoom)-(int)(height*.68f)-7;
     var flags=TextFormatFlags.WordBreak|TextFormatFlags.NoPadding|TextFormatFlags.NoPrefix;
     using(var font=new Font("Segoe UI",9*zoom,FontStyle.Bold))using(var hintFont=new Font("Segoe UI",9*zoom*.87f)){
       int hintHeight=TextRenderer.MeasureText(g,"Поддержать проект",hintFont,new Size(width,Int32.MaxValue),flags).Height;
       for(int i=0;i<DonationButton.CaptionCount;i++)using(var variant=new DonationButton(new DonationButton.Choice(0,i))){
         int captionHeight=TextRenderer.MeasureText(g,variant.Caption,font,new Size(width,Int32.MaxValue),flags).Height;
         Assert(captionHeight+hintHeight+6<=height,"Donation caption clipped: "+variant.Caption+" / "+zoom);
       }
     }
   }
 }
 [STAThread] static void Main(string[] a){
   string dir=a[0];Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
   using(var f=new MainForm(TestListing)){
     Set(f,"checking",true);f.ShowInTaskbar=false;f.Opacity=0;Exception failure=null;
     // Реальный цикл сообщений WinForms: асинхронная загрузка возвращается в UI-поток.
     f.Shown+=(sender,args)=>f.BeginInvoke((Action)(()=>{try{VerifyDonation(f);
     var demo=new Settings{Client="Магазин на Ленина",Terminal="Касса 1",Source=@"C:\ProStore\data",Sqlite=Path.Combine(dir,"sqlite3.exe"),LocalDir=@"C:\ProStoreBackup\copies",NativeMode=1,CloudEnabled=false,Bucket="",MaxEnabled=true,MaxChat="-1234567"};
     Set(f,"loading",true);Set(f,"configured",true);Call(f,"Apply",demo);Set(f,"saved",demo);Set(f,"savedSignature",new System.Web.Script.Serialization.JavaScriptSerializer().Serialize((Settings)Call(f,"Input")));Set(f,"loading",false);
     Call(f,"SelectPage",1);Capture(f,dir,"summary033");Call(f,"SetupAt",0);Capture(f,dir,"edit-cash033");
     Assert(((Button[])Get(f,"editTabs")).All(b=>b.Visible),"Edit tabs not shown");Call(f,"SelectStep",1);Assert(((CheckBox)Get(f,"cloud")).Visible,"Cloud toggle not accessible in editor");Capture(f,dir,"edit-storage033");
     ((CheckBox)Get(f,"cloud")).Checked=true;Assert(((Panel)Get(f,"cloudFields")).Visible,"Cloud fields not shown");Capture(f,dir,"edit-cloud033");
     ((TextBox)Get(f,"bucket")).Text="demo-bucket";Call(f,"SelectStep",2);Assert(((TextBox)Get(f,"bucket")).Text=="demo-bucket","Switch lost draft cloud fields");Capture(f,dir,"edit-max033");
     string fixture=Path.Combine(dir,"ui-archives-"+Guid.NewGuid().ToString("N"));
     Fixture(fixture,demo.Client,demo.Terminal,"backup-20261231-030000Z-aabbccdd.zip",1572864);
     Fixture(fixture,demo.Client,demo.Terminal,"native-20261231-000700Z-aabbccdd.zip",314573);
     Fixture(fixture,"Другая точка","Касса 2","backup-20261230-030000Z-aabbccdd.zip",1468006);
     demo.LocalDir=fixture;Set(f,"loading",true);Call(f,"Apply",demo);Set(f,"savedSignature",new System.Web.Script.Serialization.JavaScriptSerializer().Serialize((Settings)Call(f,"Input")));Set(f,"loading",false);Set(f,"setupMode",0);
     Call(f,"SelectPage",2);AssertScope(f,2,false,true);
     var allCash=(CheckBox)Get(f,"allCash");var list=(ListView)Get(f,"archives");
     Assert(!((FlowLayoutPanel)Get(f,"restoreAccessRow")).Visible,"Local tab contains cloud button");
     list.Items[0].Selected=true;Application.DoEvents();Assert(((Button)Get(f,"restoreButton")).Enabled,"Selection not enabled");
     allCash.Checked=true;AssertScope(f,3,true,true);
     ((Label)Get(f,"restoreInfo")).Text="Локальная папка · C:\\ProStoreBackup\\copies\nВсе торговые точки и кассы";Capture(f,dir,"copies033");
     allCash.Checked=false;AssertScope(f,2,false,true);
     // При повторном входе виден архив, который появился после прошлой загрузки.
     Call(f,"SelectPage",3);Fixture(fixture,demo.Client,demo.Terminal,"backup-20261231-040000Z-aabbccdd.zip",1048576);Call(f,"SelectPage",2);AssertScope(f,3,false,true);
     Call(f,"SetRestoreTab",1,true);Assert(((Label)Get(f,"restoreEmpty")).Visible&&!list.Visible,"Empty cloud state not visible");Assert(((FlowLayoutPanel)Get(f,"restoreAccessRow")).Visible,"Cloud access button absent");Capture(f,dir,"cloud-empty033");
     Call(f,"SetupAt",1);Assert((int)Get(f,"setupMode")==3,"Recovery mode not entered");((TextBox)Get(f,"bucket")).Text="recovery-only";Call(f,"EndRecovery");Assert(((TextBox)Get(f,"bucket")).Text=="","Recovery draft entered backup settings");
     Call(f,"SelectPage",2);Call(f,"SetupAt",1);((TextBox)Get(f,"bucket")).Text="test-bucket";((TextBox)Get(f,"access")).Text="mock-access";((TextBox)Get(f,"secret")).Text="mock-secret";Call(f,"NextSetup");AssertScope(f,2,true,false);
     allCash.Checked=false;AssertScope(f,1,false,false);
     allCash.Checked=true;AssertScope(f,2,true,false);
     allCash.Checked=false;AssertScope(f,1,false,false);
     Call(f,"SetRestoreTab",0,true);AssertScope(f,3,false,true);
     // F5 повторяет запрос без отдельной кнопки.
     Fixture(fixture,demo.Client,demo.Terminal,"backup-20261231-050000Z-aabbccdd.zip",1048576);Call(f,"ProcessCmdKey",new Message(),Keys.F5);AssertScope(f,4,false,true);
     Assert(demo.Bucket==""&&demo.Access==""&&demo.Secret=="","Recovery changed saved settings");
     Call(f,"SelectPage",3);demo.LocalDir=@"C:\ProStoreBackup\copies";Set(f,"loading",true);Call(f,"Apply",demo);Set(f,"savedSignature",new System.Web.Script.Serialization.JavaScriptSerializer().Serialize((Settings)Call(f,"Input")));Set(f,"loading",false);Set(f,"recoveryAccess",null);
     Directory.Delete(fixture,true);
     Call(f,"SelectPage",3);((RichTextBox)Get(f,"activity")).Clear();Call(f,"AppendJournal","31.12.2026 03:00  Начато резервное копирование\r\n");Call(f,"AppendJournal","31.12.2026 03:01  Локальный архив создан и проверен\r\n");Call(f,"AppendJournal","31.12.2026 03:01  Ошибка: облако недоступно\r\n");Assert(((RichTextBox)Get(f,"activity")).Text.Contains("облако недоступно"),"Journal text missing");Capture(f,dir,"journal033");
     Call(f,"SelectPage",0);Capture(f,dir,"dashboard033");
     var good=new BackupHealth{Attempt="success",LocalUtc=DateTime.UtcNow.AddHours(-2).ToString("o"),LocalSize=1000000,CloudUtc=DateTime.UtcNow.AddHours(-2).ToString("o"),CloudSize=1000000,CloudCheck="download"};demo.CloudEnabled=true;demo.Bucket="example-bucket";Set(f,"current",Health.Evaluate(demo,good,"enabled",true,false,DateTime.UtcNow,true));Call(f,"RenderOverview",demo);((ArchiveTimeline)Get(f,"timeline")).SetDays(new[]{true,true,true,true,true,true,true});Capture(f,dir,"dashboard-good033");demo.CloudEnabled=false;demo.Bucket="";
     Set(f,"setupMode",1);Set(f,"setupStep",0);Call(f,"SelectPage",1);Capture(f,dir,"wizard033");Set(f,"setupMode",0);f.Size=new Size(880,700);Call(f,"SelectPage",1);Call(f,"SetupAt",0);Capture(f,dir,"edit-small033");VerifyDonation(f);
     }catch(Exception e){failure=e;}finally{f.Dispose();Application.ExitThread();}}));
     Application.Run(f);if(failure!=null)throw failure;
   }
   Console.WriteLine("UI edit tabs, cloud activation, draft preservation, recovery isolation, automatic archive scope (local and mocked S3), F5, donation caption layout and screenshot capture: PASS");
 }
}
