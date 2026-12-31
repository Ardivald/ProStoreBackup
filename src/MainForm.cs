using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Drawing;
using System.Text;
using System.Web.Script.Serialization;

namespace ProStoreBackup {
    class MainForm : Form {
        // Цвет сообщает состояние, а не украшает экран.
        static readonly Color Ink=Color.FromArgb(25,49,49), Muted=Color.FromArgb(83,111,111), Accent=Color.FromArgb(12,117,100), Canvas=Color.FromArgb(234,241,239), White=Color.White, Sidebar=Color.FromArgb(23,43,47), Line=Color.FromArgb(204,222,217);
        static readonly Color[] ToneFill={Color.FromArgb(233,239,239),Color.FromArgb(224,243,232),Color.FromArgb(255,244,218),Color.FromArgb(253,232,230)};
        static readonly Color[] ToneInk={Color.FromArgb(66,86,89),Color.FromArgb(18,107,65),Color.FromArgb(135,91,16),Color.FromArgb(164,51,43)};
        internal const string Product="ProStoreBackup", Version="0.3.7";
        internal static readonly string ProjectUrl="", SupportUrl="https://finance.ozon.ru/apps/sbp/ozonbankpay/01a2cb9a-37b9-733b-8992-d8fae38665a0";
        internal static readonly string HelpUrl="https://пип.онлайн/chat?product=prostorbackup&source=desktop&version="+Version;
        readonly ToolTip tips=new ToolTip{InitialDelay=350,ReshowDelay=100,AutoPopDelay=7000,ShowAlways=true};
        readonly TextBox bucket=new TextBox(),client=new TextBox(),terminal=new TextBox(),source=new TextBox(),sqlite=new TextBox(),access=new TextBox(),secret=new TextBox(),endpoint=new TextBox(),region=new TextBox(),localDir=new TextBox(),maxChat=new TextBox(),maxToken=new TextBox();
        readonly NumericUpDown keep=new NumericUpDown{Minimum=1,Maximum=365,Value=14};
        readonly DateTimePicker time=new DateTimePicker{Format=DateTimePickerFormat.Custom,CustomFormat="HH:mm",ShowUpDown=true};
        readonly CheckBox cloud=new CheckBox(),maxEnabled=new CheckBox(),notifySuccess=new CheckBox(),notifyError=new CheckBox();
        readonly ComboBox provider=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList},nativeMode=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList};
        int restoreIndex; Button[] restoreTabs,editTabs; Button accessRestore; FlowLayoutPanel restoreAccessRow; Label archiveCount=new Label(),restoreEmpty=new Label();
        Panel restoreListHost; TableLayoutPanel editTabStrip; Settings recoveryAccess; bool archiveListing;
        readonly Func<Settings,bool,RemoteFile[]> readArchives;
        readonly string[] navGlyphs={"\uE80F","\uE713","\uE7B8","\uE823","\uE946"};
        readonly RichTextBox activity=new RichTextBox{ReadOnly=true,Multiline=true,ScrollBars=RichTextBoxScrollBars.Vertical,WordWrap=true,DetectUrls=false};
        readonly Label header=new Label(),subheader=new Label(),footer=new Label(),heroTitle=new Label(),heroDetail=new Label(),localTitle=new Label(),localDetail=new Label(),cloudTitle=new Label(),cloudDetail=new Label(),taskTitle=new Label(),taskDetail=new Label(),dashboardContext=new Label(),setupInfo=new Label(),sourceCheck=new Label(),cloudCheck=new Label(),maxCheck=new Label(),restoreInfo=new Label(),journalInfo=new Label();
        readonly Panel content=new Panel(),setupContent=new Panel(),cloudFields=new Panel(),maxFields=new Panel(),heroPanel=new SoftPanel(),advancedS3=new Panel();
        readonly CheckBox advanced=new CheckBox{Text="Endpoint и регион",AutoSize=true},sourceAdvanced=new CheckBox{Text="Расширенные параметры SQLite",AutoSize=true},allCash=new CheckBox{AutoSize=true,Text="Показать копии всех касс"};
        readonly Panel sqliteFields=new Panel();
        readonly Label setupStage=LabelText("",13,FontStyle.Bold),summaryCash=LabelText("",10),summaryStorage=LabelText("",10),summaryMax=LabelText("",10);
        Panel setupSummary,summaryIntro,summaryConfigured,localStorageCard,cloudReminder;FlowLayoutPanel setupFooter;
        Button stepBack,stepNext,stepCancel,startWizard;
        int setupMode; // 0 обзор, 1 мастер, 2 редактирование, 3 доступ к облаку для восстановления
        Settings recoveryBefore;
        readonly ArchiveTimeline timeline=new ArchiveTimeline();
        Button mainAction,taskAction,restoreButton,applyHeader;
        readonly ProgressBar busyProgress=new ProgressBar{Style=ProgressBarStyle.Marquee,MarqueeAnimationSpeed=0};
        readonly List<Button> nav=new List<Button>();readonly List<Panel> pages=new List<Panel>(),steps=new List<Panel>();
        readonly ListView archives=new ListView{View=View.Details,FullRowSelect=true,MultiSelect=false,HideSelection=false,BorderStyle=BorderStyle.FixedSingle};
        readonly System.Windows.Forms.Timer refreshTimer=new System.Windows.Forms.Timer{Interval=30000};
        RemoteFile[] files=new RemoteFile[0];bool busy,loading=true,checking,configured;int selected,setupStep,statusRevision;Settings listedSettings,saved;string savedSignature="",taskState="unknown";BackupOverview current;
        readonly string[] titles={"Главная","Настройка","Копии и восстановление","Журнал","О программе"};
        readonly string[] captions={"Состояние резервного копирования","Параметры резервирования","Выберите архив и безопасно извлеките базы","Последние операции и диагностика","Версия, обратная связь и поддержка"};
        readonly string[] stepTitles={"Касса и расписание","Хранение копий","Уведомления"};

        public MainForm():this(null){}
        // В тестах можно подставить список S3 без подключения к реальному хранилищу.
        internal MainForm(Func<Settings,bool,RemoteFile[]> archiveReader){
            readArchives=archiveReader??((s,local)=>local?Core.ListLocal(s):Core.List(s));
            Text=Product+" — резервное копирование кассы";Font=new Font("Segoe UI",10);BackColor=Canvas;ForeColor=Ink;
            Size=new Size(1110,790);MinimumSize=new Size(880,700);StartPosition=FormStartPosition.CenterScreen;AutoScaleMode=AutoScaleMode.Dpi;
            var shell=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=1,Margin=new Padding(0),Padding=new Padding(0)};shell.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,216));shell.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));Controls.Add(shell);
            var side=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=8,BackColor=Sidebar,Padding=new Padding(14,22,14,14),Margin=new Padding(0)};
            side.RowStyles.Add(new RowStyle(SizeType.Absolute,83));for(int i=0;i<5;i++)side.RowStyles.Add(new RowStyle(SizeType.Absolute,49));side.RowStyles.Add(new RowStyle(SizeType.Percent,100));side.RowStyles.Add(new RowStyle(SizeType.Absolute,120));shell.Controls.Add(side,0,0);
            var brand=new Panel{Dock=DockStyle.Fill,Margin=new Padding(0)};var brandName=LabelText(Product,16,FontStyle.Bold,White);brandName.Location=new Point(8,3);brandName.Size=new Size(180,35);brand.Controls.Add(brandName);var kind=LabelText("Резервирование кассы",9,FontStyle.Regular,Color.FromArgb(162,191,187));kind.Location=new Point(8,42);kind.Size=new Size(180,23);brand.Controls.Add(kind);side.Controls.Add(brand,0,0);
            for(int i=0;i<titles.Length;i++){int index=i;var button=new SoftButton{Text=i==2?"Резервные копии":titles[i],Glyph=navGlyphs[i],Navigation=true,TextAlign=ContentAlignment.MiddleLeft,Padding=new Padding(11,0,5,0),Dock=DockStyle.Fill,Margin=new Padding(0,3,0,3),FlatStyle=FlatStyle.Flat,ForeColor=Color.FromArgb(221,235,233),BackColor=Sidebar,Cursor=Cursors.Hand,Font=new Font("Segoe UI",10)};button.FlatAppearance.BorderSize=0;button.FlatAppearance.MouseOverBackColor=Color.FromArgb(43,74,78);button.Click+=(s,e)=>SelectPage(index);side.Controls.Add(button,0,i+1);nav.Add(button);}
            var sideFooter=new Panel{Dock=DockStyle.Fill,Margin=new Padding(0)};sideFooter.Controls.Add(new Label{Text="Версия "+Version+"\nНезависимый проект",ForeColor=Color.FromArgb(159,191,187),Location=new Point(6,0),Size=new Size(180,42),Font=new Font("Segoe UI",9),Padding=new Padding(0,4,0,0)});
            // Подпись видна сразу, а вся нижняя карточка является кнопкой поддержки.
            var donate=new DonationButton{ShowCaption=true,Size=new Size(188,68),Location=new Point(0,47),Font=new Font("Segoe UI",9,FontStyle.Bold),Cursor=Cursors.Hand};donate.Click+=(s,e)=>OpenUrl(SupportUrl);tips.SetToolTip(donate,donate.DonationTip);sideFooter.Controls.Add(donate);side.Controls.Add(sideFooter,0,7);
            var right=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=3,Margin=new Padding(0),Padding=new Padding(24,22,24,10),BackColor=Canvas};right.RowStyles.Add(new RowStyle(SizeType.Absolute,77));right.RowStyles.Add(new RowStyle(SizeType.Percent,100));right.RowStyles.Add(new RowStyle(SizeType.Absolute,35));shell.Controls.Add(right,1,0);
            var head=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=1,Margin=new Padding(0)};head.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));head.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,174));var textHead=new Panel{Dock=DockStyle.Fill,Margin=new Padding(0)};header.Font=new Font("Segoe UI",22,FontStyle.Bold);header.Dock=DockStyle.Top;header.Height=40;header.ForeColor=Ink;subheader.Dock=DockStyle.Fill;subheader.ForeColor=Muted;subheader.Padding=new Padding(0,3,0,0);textHead.Controls.Add(subheader);textHead.Controls.Add(header);head.Controls.Add(textHead,0,0);
            applyHeader=Btn("Применить",Install,true);applyHeader.AutoSize=false;applyHeader.Dock=DockStyle.Top;applyHeader.Height=37;applyHeader.Margin=new Padding(7,3,0,0);applyHeader.Visible=false;head.Controls.Add(applyHeader,1,0);right.Controls.Add(head,0,0);
            content.Dock=DockStyle.Fill;content.Margin=new Padding(0);right.Controls.Add(content,0,1);
            var foot=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=1,Margin=new Padding(0)};foot.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));foot.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,118));footer.Text="Готово";footer.Dock=DockStyle.Fill;footer.TextAlign=ContentAlignment.MiddleLeft;footer.ForeColor=Muted;footer.AutoEllipsis=true;busyProgress.Dock=DockStyle.Fill;busyProgress.Margin=new Padding(6,10,0,7);busyProgress.Visible=false;foot.Controls.Add(footer,0,0);foot.Controls.Add(busyProgress,1,0);right.Controls.Add(foot,0,2);
            pages.Add(Dashboard());pages.Add(SetupPage());pages.Add(RestorePage());pages.Add(JournalPage());pages.Add(AboutPage());foreach(var page in pages){page.Dock=DockStyle.Fill;page.Visible=false;content.Controls.Add(page);}
            Core.Report=line=>{if(!IsDisposed&&IsHandleCreated)try{BeginInvoke((Action)(()=>{AppendJournal(line+Environment.NewLine);footer.Text=line;}));}catch{}};
            LoadSettings();loading=false;HookChanges();UpdateFields();SelectPage(0);PresentOverview();
            Shown+=(s,e)=>RefreshStatus();refreshTimer.Tick+=(s,e)=>{if(selected==0&&!busy)RefreshStatus();};refreshTimer.Start();
        }
        static Label LabelText(string text,float size=10,FontStyle style=FontStyle.Regular,Color? color=null){return new Label{Text=text,ForeColor=color??Ink,Font=new Font("Segoe UI",size,style),AutoSize=false,TextAlign=ContentAlignment.MiddleLeft};}
        static TableLayoutPanel Stack(){return new TableLayoutPanel{Dock=DockStyle.Top,AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,ColumnCount=1,RowCount=0,Margin=new Padding(0),Padding=new Padding(0)};}
        static void Add(TableLayoutPanel parent,Control c,int height=0,int bottom=7){int i=parent.RowCount++;parent.RowStyles.Add(new RowStyle(height>0?SizeType.Absolute:SizeType.AutoSize,height));c.Dock=DockStyle.Fill;c.Margin=new Padding(0,0,0,bottom);parent.Controls.Add(c,0,i);}
        static Panel Page(){return new Panel{AutoScroll=true,BackColor=Canvas,Margin=new Padding(0)};}
        static Panel Card(TableLayoutPanel contents){var p=new SoftPanel{BackColor=White,Padding=new Padding(19,14,19,10),AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,Margin=new Padding(0,0,0,12)};p.Controls.Add(contents);return p;}
        static void Heading(TableLayoutPanel g,string text){Add(g,LabelText(text,13,FontStyle.Bold),32);}
        static void Hint(TableLayoutPanel g,string text,int height=38){var l=LabelText(text,9,FontStyle.Regular,Muted);l.Padding=new Padding(0,0,4,0);Add(g,l,height);}
        static Button Btn(string text,Action action,bool primary=false){var b=new SoftButton{Text=text,AutoSize=true,MinimumSize=new Size(100,38),Padding=new Padding(11,0,11,0),Margin=new Padding(0,0,8,7),BackColor=primary?Accent:White,ForeColor=primary?White:Ink,Outline=primary?Accent:Line,Font=new Font("Segoe UI",10,primary?FontStyle.Bold:FontStyle.Regular),Cursor=Cursors.Hand};b.Click+=(o,e)=>action();return b;}
        static TableLayoutPanel TabStrip(string[] names,Action<int> onSelect,out Button[] buttons){var p=new TableLayoutPanel{ColumnCount=names.Length,RowCount=1,Margin=new Padding(0),Padding=new Padding(0),Dock=DockStyle.Fill,Height=46};buttons=new Button[names.Length];for(int i=0;i<names.Length;i++){int index=i;p.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100f/names.Length));var b=Btn(names[i],()=>onSelect(index));b.AutoSize=false;b.MinimumSize=Size.Empty;b.Dock=DockStyle.Fill;b.Margin=new Padding(0,0,i==names.Length-1?0:6,5);buttons[i]=b;p.Controls.Add(b,i,0);}return p;}
        static void SetTabs(Button[] buttons,int index){if(buttons==null)return;for(int i=0;i<buttons.Length;i++){buttons[i].BackColor=i==index?Accent:White;buttons[i].ForeColor=i==index?White:Ink;((SoftButton)buttons[i]).Outline=i==index?Accent:Line;buttons[i].Invalidate();}}
        static FlowLayoutPanel Actions(params Button[] bs){var p=new FlowLayoutPanel{AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,WrapContents=true,Margin=new Padding(0),Padding=new Padding(0)};p.Controls.AddRange(bs);return p;}
        static void Row(TableLayoutPanel g,string title,Control field,Button action=null){var line=new TableLayoutPanel{ColumnCount=action==null?2:3,RowCount=1,Margin=new Padding(0),Padding=new Padding(0)};line.RowStyles.Add(new RowStyle(SizeType.Percent,100));line.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,146));line.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));if(action!=null)line.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,116));var l=LabelText(title);l.Dock=DockStyle.Fill;line.Controls.Add(l,0,0);field.Anchor=AnchorStyles.Left|AnchorStyles.Right;field.Margin=new Padding(0,1,0,1);if(field is TextBox)((TextBox)field).BorderStyle=BorderStyle.FixedSingle;line.Controls.Add(field,1,0);if(action!=null){action.AutoSize=false;action.MinimumSize=Size.Empty;action.Dock=DockStyle.Fill;action.Margin=new Padding(8,2,0,2);line.Controls.Add(action,2,0);}Add(g,line,38,3);}
        static void Toggle(TableLayoutPanel g,CheckBox c,string text){c.Text=text;c.Font=new Font("Segoe UI",11,FontStyle.Bold);c.ForeColor=Accent;c.AutoSize=false;Add(g,c,35);}
        void SelectPage(int n){if(setupMode==3&&selected==1&&n!=1){EndRecovery();}selected=n;for(int i=0;i<pages.Count;i++){pages[i].Visible=i==n;nav[i].BackColor=i==n?Color.FromArgb(42,91,88):Sidebar;nav[i].ForeColor=i==n?Color.White:Color.FromArgb(221,235,233);}pages[n].BringToFront();header.Text=titles[n];subheader.Text=captions[n];applyHeader.Visible=false;if(n==1)RenderSetup();UpdateFields();if(n==0){PresentOverview();if(IsHandleCreated)RefreshStatus();}if(n==2&&IsHandleCreated)TryListArchives();if(n==3)ReadJournal();}
        void OpenUrl(string url){if(!String.IsNullOrEmpty(url))try{Process.Start(new ProcessStartInfo(url){UseShellExecute=true});}catch(Exception e){MessageBox.Show(e.Message);}}
        void SetupAt(int step){
            bool recovery=selected==2&&step==1;
            if(recovery){recoveryBefore=Input();setupMode=3;setupStep=1;loading=true;try{if(recoveryAccess!=null){bucket.Text=recoveryAccess.Bucket;access.Text=recoveryAccess.Access;secret.Text=recoveryAccess.Secret;provider.SelectedIndex=recoveryAccess.Endpoint=="https://storage.yandexcloud.net"?0:1;endpoint.Text=recoveryAccess.Endpoint;region.Text=recoveryAccess.Region;}cloud.Checked=true;}finally{loading=false;}}
            else if(configured){setupMode=2;setupStep=step;}
            else {StartWizard();return;}
            SelectPage(1);RenderSetup();
        }
        void StartWizard(){
            setupMode=1;setupStep=0;if(!configured&&String.IsNullOrWhiteSpace(terminal.Text))terminal.Text=Environment.MachineName;
            SelectPage(1);RenderSetup();
            if(String.IsNullOrWhiteSpace(source.Text))BeginInvoke((Action)(()=>{if(!busy&&setupMode==1&&setupStep==0)Detect();}));
            else CheckSource();
        }
        void SelectStep(int n){setupStep=n;RenderSetup();}
        void RenderSetup(){
            if(setupSummary==null||steps.Count!=3)return;
            bool editing=setupMode!=0;setupSummary.Visible=!editing;setupFooter.Visible=editing;setupStage.Visible=editing&&setupMode!=2;editTabStrip.Visible=setupMode==2;SetTabs(editTabs,setupStep);if(localStorageCard!=null)localStorageCard.Visible=setupMode!=3;cloud.Enabled=setupMode!=3;
            foreach(var p in steps)p.Visible=false;
            if(editing){
                steps[setupStep].Visible=true;steps[setupStep].BringToFront();
                setupStage.Text=setupMode==1?"Шаг "+(setupStep+1)+" из 3  ·  "+stepTitles[setupStep]:setupMode==3?"Доступ к архивам на новом компьютере":stepTitles[setupStep];
                stepBack.Visible=setupMode==1&&setupStep>0;
                stepCancel.Text=setupMode==1?"Закрыть мастер":"Отмена";
                stepNext.Text=setupMode==3?"К списку копий":setupMode==2?"Сохранить изменения":setupStep==2?"Включить копирование":"Далее";
                subheader.Text=setupMode==1?"Мастер настройки":setupMode==3?"Восстановление из облака":"Редактирование параметров";
            } else {
                setupSummary.BringToFront();summaryIntro.Visible=!configured;summaryConfigured.Visible=configured;
                subheader.Text=configured?"Действующие параметры":"Начало работы";
                var c=configured?saved:Input();if(c==null)return;
                summaryCash.Text=c.Client+"  /  "+c.Terminal+"\nЕжедневно в "+c.Time+"\n"+c.Source;
                summaryStorage.Text=c.Keep+" копий  ·  "+(c.CloudEnabled?"Диск и облако S3":"Только на диске")+"\n"+Core.LocalBase(c)+(c.CloudEnabled?"  ·  Бакет: "+c.Bucket:"")+"\nАрхивы ПРОСТОР: "+(c.NativeMode==0?"не импортируются":c.NativeMode==1?"только локально":"диск и облако");
                if(cloudReminder!=null)cloudReminder.Visible=!c.CloudEnabled;
                summaryMax.Text=c.MaxEnabled?"МАХ включён  ·  "+(c.NotifySuccess&&c.NotifyError?"об успехе и об ошибках":c.NotifySuccess?"об успехе":c.NotifyError?"об ошибках":"типы сообщений не выбраны"):"Уведомления не настроены";
                startWizard.Text=Dirty()?"Продолжить настройку":"Запустить мастер";
            }
        }
        void CancelSetup(){
            if(setupMode==3){EndRecovery();SelectPage(2);return;}
            if(Dirty()&&MessageBox.Show("Отменить несохранённые изменения? Действующее расписание не изменится.",Product,MessageBoxButtons.YesNo,MessageBoxIcon.Question)!=DialogResult.Yes)return;
            LoadSettings();setupMode=0;RenderSetup();UpdateFields();
        }
        void EndRecovery(){if(recoveryBefore!=null){bool oldAll=allCash.Checked;loading=true;Apply(recoveryBefore);allCash.Checked=oldAll;loading=false;recoveryBefore=null;}setupMode=0;ClearArchives();UpdateFields();}
        void NextSetup(){
            if(setupMode==3){TryUi(()=>{Settings s=Input();s.Client=s.Terminal="";Core.ValidateCloud(s,false);recoveryAccess=s;EndRecovery();allCash.Checked=true;SetRestoreTab(1,false);SelectPage(2);});return;}
            if(setupMode==2){SaveNotifications();return;}
            if(setupStep==0){CheckSource();if(sourceCheck.ForeColor!=ToneInk[1])return;TryUi(()=>{Core.ValidateScope(Input(),true);SelectStep(1);});}
            else if(setupStep==1){TryUi(()=>{Settings s=Input();Core.LocalBase(s);if(s.CloudEnabled)Core.ValidateCloud(s,true);SelectStep(2);});}
            else Install();
        }
        Panel Dashboard(){var page=Page();var stack=Stack();page.Controls.Add(stack);
            var hero=Stack();heroPanel.BackColor=ToneFill[0];heroPanel.Padding=new Padding(17,10,17,6);heroPanel.AutoSize=true;heroPanel.AutoSizeMode=AutoSizeMode.GrowAndShrink;heroPanel.Controls.Add(hero);
            heroTitle.Font=new Font("Segoe UI",19,FontStyle.Bold);heroTitle.ForeColor=ToneInk[0];heroTitle.TextAlign=ContentAlignment.MiddleLeft;Add(hero,heroTitle,42,1);heroDetail.Font=new Font("Segoe UI",10);heroDetail.ForeColor=Ink;heroDetail.TextAlign=ContentAlignment.MiddleLeft;Add(hero,heroDetail,45,3);
            mainAction=Btn("Настроить сейчас",MainAction,true);Add(hero,Actions(mainAction,Btn("Восстановить",()=>SelectPage(2)),Btn("Обновить",RefreshStatus)));Add(stack,heroPanel,0,8);
            var cards=new TableLayoutPanel{ColumnCount=3,RowCount=1,Dock=DockStyle.Fill,Margin=new Padding(0)};for(int i=0;i<3;i++)cards.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100f/3));cards.RowStyles.Add(new RowStyle(SizeType.Percent,100));
            cards.Controls.Add(Metric("НА ДИСКЕ",localTitle,localDetail,()=>SetupAt(1)),0,0);cards.Controls.Add(Metric("В ОБЛАКЕ",cloudTitle,cloudDetail,()=>SetupAt(1)),1,0);cards.Controls.Add(Metric("АВТОМАТИЧЕСКИ",taskTitle,taskDetail,()=>SetupAt(0)),2,0);Add(stack,cards,138,8);
            var history=Stack();var historyLabel=LabelText("Наличие архивов на диске · 7 дней",11,FontStyle.Bold);Add(history,historyLabel,26,2);timeline.Click+=(s,e)=>SelectPage(2);tips.SetToolTip(timeline,"Отмечено наличие ZIP-файла, а не проверка содержимого. Нажмите для просмотра копий.");Add(history,timeline,47,0);var historyCard=Card(history);historyCard.Padding=new Padding(12,5,12,5);Add(stack,historyCard,0,8);
            var context=Stack();Heading(context,"Параметры резервирования");dashboardContext.Font=new Font("Segoe UI",10);dashboardContext.ForeColor=Ink;dashboardContext.TextAlign=ContentAlignment.MiddleLeft;Add(context,dashboardContext,39,3);taskAction=Btn("Проверить расписание",TaskAction);Add(context,Actions(taskAction,Btn("Создать и проверить",ManualBackup),Btn("Папка копий",OpenLocal)));Add(stack,Card(context));return page;
        }
        Panel Metric(string heading,Label value,Label detail,Action click){var p=new SoftPanel{BackColor=White,Padding=new Padding(14,8,14,5),Margin=new Padding(0,0,7,0),Dock=DockStyle.Fill,Cursor=Cursors.Hand};var inner=Stack();p.Controls.Add(inner);Add(inner,LabelText(heading,9,FontStyle.Bold,Muted),22,4);value.Font=new Font("Segoe UI",12,FontStyle.Bold);value.TextAlign=ContentAlignment.MiddleLeft;Add(inner,value,42,2);detail.Font=new Font("Segoe UI",9);detail.ForeColor=Muted;detail.TextAlign=ContentAlignment.TopLeft;Add(inner,detail,46,0);p.Click+=(s,e)=>click();inner.Click+=(s,e)=>click();foreach(Control c in inner.Controls){c.Cursor=Cursors.Hand;c.Click+=(s,e)=>click();}tips.SetToolTip(p,"Открыть настройки");return p;}
        void MainAction(){if(!configured||Dirty()){if(!configured)StartWizard();else SelectPage(1);return;}if(current!=null&&current.Tone==3){SelectPage(3);return;}if(taskState!="enabled"){SetupAt(0);return;}if(current!=null&&current.Headline=="Копирование запущено"){RefreshStatus();return;}RunTask();}
        void TaskAction(){if(taskState=="enabled")DisableTask();else SetupAt(0);}
        Panel SetupPage(){
            var outer=new Panel{BackColor=Canvas,Margin=new Padding(0)};
            var layout=new TableLayoutPanel{Dock=DockStyle.Fill,RowCount=5,ColumnCount=1,Margin=new Padding(0)};
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));layout.RowStyles.Add(new RowStyle(SizeType.Absolute,30));layout.RowStyles.Add(new RowStyle(SizeType.Percent,100));layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));outer.Controls.Add(layout);
            setupStage.AutoSize=true;setupStage.Padding=new Padding(0,0,0,6);setupStage.Dock=DockStyle.Top;layout.Controls.Add(setupStage,0,0);editTabStrip=TabStrip(stepTitles,SelectStep,out editTabs);editTabStrip.AutoSize=false;editTabStrip.Height=49;editTabStrip.Visible=false;layout.Controls.Add(editTabStrip,0,1);
            setupInfo.ForeColor=Muted;setupInfo.Dock=DockStyle.Fill;setupInfo.TextAlign=ContentAlignment.MiddleLeft;layout.Controls.Add(setupInfo,0,2);
            setupContent.Dock=DockStyle.Fill;layout.Controls.Add(setupContent,0,3);
            setupSummary=Page();var summary=Stack();setupSummary.Controls.Add(summary);
            var intro=Stack();Heading(intro,"Настроим резервное копирование");Hint(intro,"Мастер найдёт кассу, поможет выбрать место для копий и включит ежедневное резервирование. Уведомления — по желанию.",58);
            startWizard=Btn("Запустить мастер",StartWizard,true);Add(intro,Actions(startWizard,Btn("Восстановить из копии",()=>SelectPage(2))));summaryIntro=Card(intro);Add(summary,summaryIntro);
            var configuredStack=Stack();
            var job=Stack();var jobHead=new TableLayoutPanel{ColumnCount=2,RowCount=1,Dock=DockStyle.Fill,Margin=new Padding(0)};jobHead.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));jobHead.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,158));jobHead.RowStyles.Add(new RowStyle(SizeType.Percent,100));var jobName=LabelText("Задание резервирования",16,FontStyle.Bold);jobName.Dock=DockStyle.Fill;jobHead.Controls.Add(jobName,0,0);var edit=Btn("Редактировать",()=>SetupAt(0),true);edit.AutoSize=false;edit.Dock=DockStyle.Fill;edit.Margin=new Padding(0,0,0,0);jobHead.Controls.Add(edit,1,0);Add(job,jobHead,48,8);
            Add(job,SummaryRow("\uE823","Касса и расписание",summaryCash,()=>SetupAt(0)),106,5);
            Add(job,SummaryRow("\uE7B8","Хранение",summaryStorage,()=>SetupAt(1)),106,5);
            Add(job,SummaryRow("\uE7E7","Уведомления",summaryMax,()=>SetupAt(2)),74,3);
            Add(configuredStack,Card(job));
            var note=Stack();Heading(note,"Облачное хранение не подключено");Hint(note,"Храните копию вне компьютера, чтобы восстановить кассу даже при потере диска.",36);Add(note,Actions(Btn("Подключить облако",()=>{SetupAt(1);cloud.Checked=true;},true),Btn("Перейти к копиям",()=>SelectPage(2))));cloudReminder=Card(note);((SoftPanel)cloudReminder).Outline=Color.FromArgb(230,205,149);cloudReminder.BackColor=Color.FromArgb(255,249,235);Add(configuredStack,cloudReminder);
            summaryConfigured=new Panel{Dock=DockStyle.Top,AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink};summaryConfigured.Controls.Add(configuredStack);Add(summary,summaryConfigured);
            setupSummary.Dock=DockStyle.Fill;setupContent.Controls.Add(setupSummary);
            steps.Add(CashStep());steps.Add(StorageStep());steps.Add(MaxStep());foreach(var page in steps){page.Dock=DockStyle.Fill;page.Visible=false;setupContent.Controls.Add(page);}
            stepBack=Btn("Назад",()=>SelectStep(setupStep-1));stepNext=Btn("Далее",NextSetup,true);stepCancel=Btn("Отмена",CancelSetup);
            setupFooter=Actions(stepBack,stepNext,stepCancel);setupFooter.Dock=DockStyle.Fill;setupFooter.Padding=new Padding(0,8,0,0);layout.Controls.Add(setupFooter,0,4);
            return outer;
        }
        Control SummaryRow(string glyph,string title,Label details,Action click){
            var row=new TableLayoutPanel{ColumnCount=3,RowCount=1,Margin=new Padding(0),Padding=new Padding(10,6,10,6),BackColor=Color.FromArgb(244,249,247)};
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,46));row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));row.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,102));row.RowStyles.Add(new RowStyle(SizeType.Percent,100));
            var icon=new Label{Text=glyph,Font=new Font("Segoe MDL2 Assets",17),ForeColor=Accent,TextAlign=ContentAlignment.MiddleCenter,Dock=DockStyle.Top,Height=38,Margin=new Padding(0,6,7,0),BackColor=Color.FromArgb(225,241,235)};row.Controls.Add(icon,0,0);
            var info=new Panel{Dock=DockStyle.Fill,Margin=new Padding(0)};var label=LabelText(title,11,FontStyle.Bold);label.Dock=DockStyle.Top;label.Height=25;details.Dock=DockStyle.Fill;details.ForeColor=Muted;details.TextAlign=ContentAlignment.TopLeft;details.AutoEllipsis=true;info.Controls.Add(details);info.Controls.Add(label);row.Controls.Add(info,1,0);
            var action=Btn("Изменить",click);action.AutoSize=false;action.MinimumSize=Size.Empty;action.Height=34;action.Dock=DockStyle.Top;action.Margin=new Padding(4,8,0,0);row.Controls.Add(action,2,0);return row;
        }
        Panel CashStep(){var page=Page();var stack=Stack();page.Controls.Add(stack);
            var a=Stack();Heading(a,"Где находится база кассы");Row(a,"Папка базы",source,Btn("Выбрать",()=>{BrowseFolder(source);CheckSource();}));sourceCheck.Text="Найдём кассу автоматически или укажите её папку.";sourceCheck.ForeColor=Muted;Add(a,sourceCheck,46);
            Add(a,Actions(Btn("Найти кассу",Detect,true),Btn("Проверить",CheckSource)));
            sourceAdvanced.CheckedChanged+=(o,e)=>{sqliteFields.Visible=sourceAdvanced.Checked;};Add(a,sourceAdvanced,32,1);
            var sf=Stack();Row(sf,"Файл SQLite",sqlite,Btn("Выбрать",()=>{BrowseSqlite();CheckSource();}));Hint(sf,"Компонент резервирования. Обычно выбирать его не нужно.",31);sqliteFields.AutoSize=true;sqliteFields.AutoSizeMode=AutoSizeMode.GrowAndShrink;sqliteFields.Controls.Add(sf);Add(a,sqliteFields);sqliteFields.Visible=false;Add(stack,Card(a));
            var b=Stack();Heading(b,"Как назвать кассу");
            Hint(b,"Чтобы в хранилище легко различать копии разных торговых точек и касс.",29);
            Row(b,"Торговая точка",client);tips.SetToolTip(client,"Например: Магазин на Ленина");
            Row(b,"Название кассы",terminal,Btn("Имя ПК",()=>terminal.Text=Environment.MachineName));tips.SetToolTip(terminal,"Например: Касса 1 или Касса в отделе.");
            Hint(b,"Например: «Магазин на Ленина» / «Касса 1». Названия определяют папки копий.",34);
            Row(b,"Ежедневно в",time);Hint(b,"Копирование работает без входа пользователя в Windows.",29);Add(stack,Card(b));return page;
        }
        Panel StorageStep(){var page=Page();var stack=Stack();page.Controls.Add(stack);var a=Stack();Heading(a,"Хранить на диске");Row(a,"Папка копий",localDir,Btn("Выбрать",()=>BrowseFolder(localDir)));Row(a,"Количество копий",keep);Hint(a,"Общий лимит для диска и S3; каждый источник архивов хранится отдельно.",27);
            nativeMode.Items.AddRange(new object[]{"Не импортировать","Только локально","Локально и в облаке S3"});nativeMode.SelectedIndex=0;
            Row(a,"Архивы ПРОСТОР",nativeMode);
            Hint(a,"Штатные ZIP помечаются «ПРОСТОР»; оригиналы ARHIV не удаляются.",29);
            localStorageCard=Card(a);Add(stack,localStorageCard);
            var b=Stack();Heading(b,"Защитить от потери компьютера");Toggle(b,cloud,"Дополнительно хранить в облаке S3");Hint(b,"Копии доступны и на новом компьютере.",26);
            var fields=Stack();provider.Items.AddRange(new object[]{"Яндекс Object Storage","Другое S3-хранилище"});provider.SelectedIndexChanged+=(o,e)=>{if(!loading&&provider.SelectedIndex==0){endpoint.Text="https://storage.yandexcloud.net";region.Text="ru-central1";}if(!loading)UpdateFields();};
            Row(fields,"Провайдер",provider);advanced.CheckedChanged+=(o,e)=>UpdateFields();Add(fields,advanced,34,2);var extra=Stack();Row(extra,"Endpoint",endpoint);Row(extra,"Регион",region);advancedS3.AutoSize=true;advancedS3.AutoSizeMode=AutoSizeMode.GrowAndShrink;advancedS3.Controls.Add(extra);Add(fields,advancedS3);Row(fields,"Бакет",bucket);Row(fields,"Access Key ID",access);Row(fields,"Secret Access Key",secret);secret.UseSystemPasswordChar=true;var show=new CheckBox{Text="Показать секретный ключ",AutoSize=true};show.CheckedChanged+=(o,e)=>secret.UseSystemPasswordChar=!show.Checked;Add(fields,show,34,2);cloudCheck.ForeColor=Muted;cloudCheck.Text="Проверьте доступ к хранилищу";Add(fields,cloudCheck,28);Add(fields,Actions(Btn("Проверить доступ",CheckCloud,true),Btn("Как получить ключи",()=>OpenUrl("https://yandex.cloud/ru/docs/storage/quickstart"))));cloudFields.AutoSize=true;cloudFields.AutoSizeMode=AutoSizeMode.GrowAndShrink;cloudFields.Controls.Add(fields);Add(b,cloudFields);Add(stack,Card(b));return page;}
        Panel MaxStep(){var page=Page();var stack=Stack();page.Controls.Add(stack);var a=Stack();Heading(a,"Сообщения в МАХ");Toggle(a,maxEnabled,"Получать уведомления");Hint(a,"Необязательный шаг. Программа сообщает о результате копирования, если компьютер и интернет работают.",42);var fields=Stack();Row(fields,"Chat ID",maxChat);Row(fields,"Токен бота",maxToken);maxToken.UseSystemPasswordChar=true;var show=new CheckBox{Text="Показать токен",AutoSize=true};show.CheckedChanged+=(o,e)=>maxToken.UseSystemPasswordChar=!show.Checked;Add(fields,show,34,2);notifySuccess.Text="Об успешном копировании";notifyError.Text="Об ошибках";Add(fields,notifySuccess,30);Add(fields,notifyError,30);maxCheck.ForeColor=Muted;maxCheck.Text="Тест с текущими параметрами ещё не отправлен";Add(fields,maxCheck,28);Add(fields,Actions(Btn("Отправить тест",CheckMax,true),Btn("Документация МАХ",()=>OpenUrl("https://dev.max.ru/docs-api"))));maxFields.AutoSize=true;maxFields.AutoSizeMode=AutoSizeMode.GrowAndShrink;maxFields.Controls.Add(fields);Add(a,maxFields);Add(stack,Card(a));
            return page;}
        Panel RestorePage(){var page=Page();var stack=Stack();page.Controls.Add(stack);var a=Stack();
            var tabs=TabStrip(new[]{"На компьютере","В облаке S3"},i=>SetRestoreTab(i,true),out restoreTabs);Add(a,tabs,48,7);SetTabs(restoreTabs,0);
            restoreInfo.ForeColor=Muted;Add(a,restoreInfo,46,3);// Изменение фильтра само запускает загрузку. При чтении настроек не обращаемся к хранилищу.
            allCash.CheckedChanged+=(o,e)=>{if(loading)return;ClearArchives();UpdateRestoreInfo();if(selected==2&&IsHandleCreated)TryListArchives();};Add(a,allCash,32,4);
            accessRestore=Btn("Настроить доступ к S3",()=>SetupAt(1));restoreAccessRow=Actions(accessRestore);Add(a,restoreAccessRow,0,0);
            archiveCount=LabelText("Архивы",11,FontStyle.Bold);tips.SetToolTip(archiveCount,"Список обновляется автоматически. F5 — обновить вручную.");Add(a,archiveCount,29,2);
            archives.Columns.Add("Дата и время",151);archives.Columns.Add("Источник",130);archives.Columns.Add("Размер",80);archives.Columns.Add("Архив / касса",340);archives.Font=new Font("Segoe UI",10);archives.BorderStyle=BorderStyle.None;archives.BackColor=White;archives.ForeColor=Ink;archives.SelectedIndexChanged+=(s,e)=>{if(restoreButton!=null)restoreButton.Enabled=archives.SelectedIndices.Count==1;};
            restoreListHost=new Panel{BackColor=Color.FromArgb(244,249,247),Margin=new Padding(0)};archives.Dock=DockStyle.Fill;restoreListHost.Controls.Add(archives);restoreEmpty=LabelText("Выберите хранилище",11,FontStyle.Regular,Muted);restoreEmpty.Dock=DockStyle.Fill;restoreEmpty.TextAlign=ContentAlignment.MiddleCenter;restoreListHost.Controls.Add(restoreEmpty);restoreEmpty.BringToFront();archives.Visible=false;Add(a,restoreListHost,294,7);
            restoreButton=Btn("Восстановить в папку",Restore,true);restoreButton.Enabled=false;Add(a,Actions(restoreButton));Hint(a,"Выберите пустую папку. Проверяем контрольные суммы и не перезаписываем существующие базы.",30);Add(stack,Card(a));return page;}
        void SetRestoreTab(int index,bool list){if(busy)return;restoreIndex=index;SetTabs(restoreTabs,index);ClearArchives();UpdateRestoreInfo();if(list)TryListArchives();}
        Settings RestoreSettings(){Settings s=configured&&saved!=null?new JavaScriptSerializer().Deserialize<Settings>(Signature(saved)):Input();if(restoreIndex==1&&recoveryAccess!=null){s.Bucket=recoveryAccess.Bucket;s.Access=recoveryAccess.Access;s.Secret=recoveryAccess.Secret;s.Endpoint=recoveryAccess.Endpoint;s.Region=recoveryAccess.Region;}if(allCash.Checked)s.Client=s.Terminal="";return s;}
        void TryListArchives(){
            if(busy||archiveListing)return;
            ClearArchives();var s=RestoreSettings();bool local=restoreIndex==0;
            if(!local){try{Core.ValidateCloud(s,false);}catch{ShowEmpty("Подключите S3, чтобы увидеть облачные копии.");return;}}
            else{try{if(!Directory.Exists(Core.LocalBase(s))){ShowEmpty("Локальных архивов пока нет.");return;}}catch{ShowEmpty("Проверьте папку хранения в настройках.");return;}}
            ListArchives(s,local);
        }
        // Повторная загрузка нужна только если архив появился, пока раздел уже открыт.
        protected override bool ProcessCmdKey(ref Message msg,Keys keyData){
            if(keyData==Keys.F5&&selected==2){TryListArchives();return true;}
            return base.ProcessCmdKey(ref msg,keyData);
        }
        void ShowEmpty(string text){if(restoreEmpty==null)return;restoreEmpty.Text=text;archives.Visible=false;restoreEmpty.Visible=true;restoreEmpty.BringToFront();archiveCount.Text="Архивы";}
        Panel JournalPage(){var page=Page();var stack=Stack();page.Controls.Add(stack);var a=Stack();Heading(a,"Последние операции");journalInfo.ForeColor=Muted;Add(a,journalInfo,46);activity.Font=new Font("Segoe UI",10);activity.BackColor=Color.FromArgb(248,251,250);activity.BorderStyle=BorderStyle.None;Add(a,activity,355);Add(a,Actions(Btn("Обновить журнал",ReadJournal,true),Btn("Открыть полный журнал",OpenLog),Btn("Скопировать видимый текст",()=>{if(activity.Text.Length>0)Clipboard.SetText(activity.Text);footer.Text="Журнал скопирован";})));Add(stack,Card(a));return page;}
        Panel AboutPage(){var page=Page();var stack=Stack();page.Controls.Add(stack);var a=Stack();Heading(a,Product+" "+Version);Hint(a,"Независимое бесплатное приложение для резервного копирования SQLite-баз ПРОСТОР Касса. Не является официальным модулем разработчика кассы.",56);var repo=Btn("Исходный код",()=>OpenUrl(ProjectUrl),true);repo.Enabled=!String.IsNullOrEmpty(ProjectUrl);Add(a,Actions(repo,Btn("Поддержать проект · СБП",()=>OpenUrl(SupportUrl)),Btn("Обратная связь · ПИП.онлайн",()=>OpenUrl(HelpUrl))));Hint(a,"Донат добровольный. В чат передаются только название и версия программы, без настроек и данных кассы.",45);Add(stack,Card(a));var b=Stack();Heading(b,"Что резервируется");Hint(b,"Снимки SQLite-баз и ZIP с контролем целостности. Не резервируются драйверы, УТМ, лицензии и настройки Windows. Архивы не зашифрованы на уровне клиента.",72);Add(stack,Card(b));return page;}
        void LoadSettings(){loading=true;try{configured=File.Exists(Core.Config);var loaded=Core.Load();Apply(loaded);saved=configured?loaded:Input();savedSignature=Signature(Input());}catch(Exception e){configured=false;Apply(new Settings());saved=Input();savedSignature=Signature(saved);footer.Text="Настройки не прочитаны: "+e.Message;}finally{loading=false;}}
        void Apply(Settings s){bucket.Text=s.Bucket;client.Text=s.Client;terminal.Text=s.Terminal;source.Text=String.IsNullOrEmpty(s.Source)?Core.FindSource():s.Source;sqlite.Text=String.IsNullOrEmpty(s.Sqlite)?Core.FindSqlite():s.Sqlite;allCash.Checked=!configured;TimeSpan when;if(TimeSpan.TryParse(s.Time,out when))time.Value=DateTime.Today.Add(when);access.Text=s.Access;secret.Text=s.Secret;endpoint.Text=s.Endpoint;region.Text=s.Region;provider.SelectedIndex=s.Endpoint=="https://storage.yandexcloud.net"?0:1;advanced.Checked=provider.SelectedIndex==1||s.Region!="ru-central1";localDir.Text=Core.LocalBase(s);keep.Value=Math.Max(1,Math.Min(365,s.Keep));cloud.Checked=s.CloudEnabled;nativeMode.SelectedIndex=Math.Max(0,Math.Min(2,s.NativeMode));maxEnabled.Checked=s.MaxEnabled;maxChat.Text=s.MaxChat;maxToken.Text=s.MaxToken;notifySuccess.Checked=s.NotifySuccess;notifyError.Checked=s.NotifyError;}
        Settings Input(){return new Settings{Bucket=bucket.Text.Trim(),Client=client.Text.Trim(),Terminal=terminal.Text.Trim(),Source=source.Text.Trim(),Sqlite=sqlite.Text.Trim(),Access=access.Text.Trim(),Secret=secret.Text.Trim(),Time=time.Value.ToString("HH:mm"),Endpoint=endpoint.Text.Trim(),Region=region.Text.Trim(),LocalDir=localDir.Text.Trim(),Keep=(int)keep.Value,NativeMode=Math.Max(0,nativeMode.SelectedIndex),CloudEnabled=cloud.Checked,MaxEnabled=maxEnabled.Checked,MaxChat=maxChat.Text.Trim(),MaxToken=maxToken.Text.Trim(),NotifySuccess=notifySuccess.Checked,NotifyError=notifyError.Checked};}
        static string Signature(Settings s){return new JavaScriptSerializer().Serialize(s);}
        bool Dirty(){return saved!=null&&Signature(Input())!=savedSignature;}
        void HookChanges(){
            foreach(var f in new[]{source,sqlite})f.TextChanged+=(s,e)=>Changed(true,false,false);
            foreach(var f in new[]{bucket,access,secret,endpoint,region,client,terminal})f.TextChanged+=(s,e)=>Changed(false,true,false);
            foreach(var f in new[]{maxChat,maxToken})f.TextChanged+=(s,e)=>Changed(false,false,true);
            localDir.TextChanged+=(s,e)=>Changed();
            cloud.CheckedChanged+=(s,e)=>{if(!loading&&!cloud.Checked&&nativeMode.SelectedIndex==2)nativeMode.SelectedIndex=1;Changed(false,true,false);};
            nativeMode.SelectedIndexChanged+=(s,e)=>{if(!loading&&nativeMode.SelectedIndex==2&&!cloud.Checked)cloud.Checked=true;Changed();};maxEnabled.CheckedChanged+=(s,e)=>Changed(false,false,true);
            foreach(var c in new[]{notifySuccess,notifyError})c.CheckedChanged+=(s,e)=>Changed();
            keep.ValueChanged+=(s,e)=>Changed();time.ValueChanged+=(s,e)=>Changed();
        }
        void Changed(bool sourceChanged=false,bool cloudChanged=false,bool maxChanged=false){
            if(loading)return;statusRevision++;
            if(sourceChanged){sourceCheck.Text="Проверьте выбранную папку";sourceCheck.ForeColor=Muted;}
            if(cloudChanged){cloudCheck.Text="Доступ ещё не проверен с этими параметрами";cloudCheck.ForeColor=Muted;}
            if(maxChanged){maxCheck.Text="Тест с текущими параметрами ещё не отправлен";maxCheck.ForeColor=Muted;}
            ClearArchives();UpdateFields();if(selected==0)PresentOverview();
        }
        void UpdateFields(){cloudFields.Enabled=cloud.Checked;cloudFields.Visible=cloud.Checked;advancedS3.Visible=cloud.Checked&&(advanced.Checked||provider.SelectedIndex==1);maxFields.Enabled=maxEnabled.Checked;maxFields.Visible=maxEnabled.Checked;setupInfo.Text=Dirty()?"Изменения не применены":configured?"Настройки сохранены":"";sqliteFields.Visible=sourceAdvanced.Checked;applyHeader.Enabled=!busy;UpdateRestoreInfo();if(selected==1&&setupMode==0)RenderSetup();}
        void PresentOverview(){
            var s=configured?saved:Input();if(s==null)return;try{var h=Health.Read(s);bool exists=false;try{if(!String.IsNullOrEmpty(h.LocalArchive)&&Path.GetFileName(h.LocalArchive)==h.LocalArchive){var file=new FileInfo(Path.Combine(Core.LocalScope(s),h.LocalArchive));exists=file.Exists&&file.Length==h.LocalSize&&h.LocalSize>0;}}catch{}current=Health.Evaluate(s,h,taskState,configured,Dirty(),DateTime.UtcNow,exists);}catch{current=new BackupOverview{Headline="Состояние не подтверждено",Detail="Проверьте настройки хранения и журнал.",Tone=2,LocalTitle="Не подтверждена",CloudTitle="Не подтверждена",TaskTitle="Не подтверждено"};}
            timeline.SetDays(Health.LocalDays(s,DateTime.Today));RenderOverview(s);
        }
        void RenderOverview(Settings s){
            heroPanel.BackColor=ToneFill[current.Tone];heroTitle.Text=current.Headline;heroTitle.ForeColor=ToneInk[current.Tone];heroDetail.Text=current.Detail;localTitle.Text=current.LocalTitle;localTitle.ForeColor=ToneInk[current.LocalTone];localDetail.Text=current.LocalDetail;cloudTitle.Text=current.CloudTitle;cloudTitle.ForeColor=ToneInk[current.CloudTone];cloudDetail.Text=current.CloudDetail;taskTitle.Text=current.TaskTitle;taskTitle.ForeColor=ToneInk[current.TaskTone];taskDetail.Text=current.TaskDetail;
            mainAction.Text=!configured?"Настроить сейчас":Dirty()?"Применить":current.Tone==3?"Посмотреть ошибку":current.Task!="enabled"?"Настроить расписание":current.Headline=="Копирование запущено"?"Проверить":"Запустить задание";taskAction.Text=current.Task=="enabled"?"Пауза расписания":"Расписание";dashboardContext.Text=(String.IsNullOrWhiteSpace(s.Client)?"Касса не выбрана":s.Client+" / "+s.Terminal)+"  •  "+s.Keep+" копий  •  "+(s.MaxEnabled?"МАХ включён":"МАХ не настроен")+"\n"+(s.CloudEnabled?"Диск + облако S3":"Только локальный диск");
        }
        async void RefreshStatus(){if(checking||busy||IsDisposed)return;checking=true;int revision=statusRevision;var s=configured?saved:Input();try{var result=await Task.Run(()=>Health.Schedule(s));if(!IsDisposed&&revision==statusRevision)taskState=result;}catch{}finally{checking=false;if(!IsDisposed){PresentOverview();if(revision!=statusRevision&&!busy)RefreshStatus();}}}
        void Detect(){
            var result=SourceDiscovery.Find();if(result.Postgres){sourceCheck.Text="В настройках ПРОСТОР включён PostgreSQL. Автоматический поиск SQLite остановлен.";sourceCheck.ForeColor=ToneInk[2];return;}
            if(result.Folders.Count==0){sourceCheck.Text="База не найдена в стандартных папках ПРОСТОР и профилях Windows ("+result.Checked+" путей). Выберите папку с KassaDB.db.";sourceCheck.ForeColor=ToneInk[2];return;}
            string found=result.Folders.Count==1?result.Folders[0]:ChooseSource(result.Folders);
            if(String.IsNullOrEmpty(found)){sourceCheck.Text="Найдено несколько папок с базами. Нужно выбрать рабочую кассу.";sourceCheck.ForeColor=ToneInk[2];return;}
            source.Text=found;
            // Пробуем поставляемый компонент, затем установленный; произвольные EXE из PATH не запускаем.
            foreach(string exe in Core.SqliteCandidates()){try{Core.Run(exe,new[]{"-version"},null,5000);sqlite.Text=exe;break;}catch{}}
            CheckSource();
        }
        string ChooseSource(List<string> folders){
            using(var form=new Form{Text="Найдено несколько касс",Size=new Size(780,330),StartPosition=FormStartPosition.CenterParent,Font=Font,MinimizeBox=false,MaximizeBox=false}){
                var text=LabelText("Выберите папку рабочей кассы. Архивы из другой папки не будут использоваться.",10);text.Dock=DockStyle.Top;text.Height=42;
                var list=new ListBox{Dock=DockStyle.Fill,HorizontalScrollbar=true};list.Items.AddRange(folders.Cast<object>().ToArray());
                var bottom=new FlowLayoutPanel{Dock=DockStyle.Bottom,Height=50};var choose=Btn("Выбрать",()=>{if(list.SelectedIndex>=0)form.DialogResult=DialogResult.OK;},true);choose.Enabled=false;list.SelectedIndexChanged+=(o,e)=>choose.Enabled=list.SelectedIndex>=0;bottom.Controls.Add(choose);bottom.Controls.Add(Btn("Отмена",()=>form.DialogResult=DialogResult.Cancel));
                form.Controls.Add(list);form.Controls.Add(bottom);form.Controls.Add(text);return form.ShowDialog(this)==DialogResult.OK?list.SelectedItem.ToString():"";
            }
        }
        void CheckSource(){
            try{
                Settings s=Input();
                if(!Directory.Exists(s.Source)||!File.Exists(Path.Combine(s.Source,"KassaDB.db")))throw new Exception("Кассовая база в выбранной папке не найдена. Нажмите «Найти кассу».");
                int count=Core.DbNames.Count(n=>File.Exists(Path.Combine(s.Source,n)));
                try{Core.Run(s.Sqlite,new[]{"-version"},null,5000);}catch{sourceAdvanced.Checked=true;throw new Exception("Касса найдена ("+count+" файлов). Не запускается SQLite: распакуйте весь комплект программы или выберите рабочий sqlite3.exe.");}
                sourceCheck.Text="Касса найдена · баз: "+count+(File.Exists(Path.Combine(s.Source,Core.OptionsFile))?" + настройки":"")+" · SQLite работает";
                tips.SetToolTip(sourceCheck,String.Join(", ",Core.SourceFiles(s)));sourceCheck.ForeColor=ToneInk[1];
            }catch(Exception e){sourceCheck.Text=e.Message;sourceCheck.ForeColor=ToneInk[2];}
        }
        void CheckCloud(){TryUi(()=>{Settings s=Input();if(setupMode==3)s.Client=s.Terminal="";Core.ValidateCloud(s,false);Work(()=>{var list=Core.List(s);Core.Message("Доступ установлен. Архивов: "+list.Length);},()=>{cloudCheck.Text="Доступ на чтение работает. Загрузку проверит реальное копирование.";cloudCheck.ForeColor=ToneInk[1];});});}
        void CheckMax(){TryUi(()=>{Settings s=Input();Work(()=>Core.MaxSend(s,"🔔 Тест ProStoreBackup: "+s.Client+" / "+s.Terminal+" • "+Environment.MachineName),()=>{maxCheck.Text="Тестовое сообщение отправлено.";maxCheck.ForeColor=ToneInk[1];});});}
        void BrowseFolder(TextBox field){using(var d=new FolderBrowserDialog{Description="Выберите папку",ShowNewFolderButton=true}){if(Directory.Exists(field.Text))d.SelectedPath=field.Text;if(d.ShowDialog()==DialogResult.OK)field.Text=d.SelectedPath;}}
        void BrowseSqlite(){using(var d=new OpenFileDialog{Filter="sqlite3.exe|sqlite3.exe|Executable|*.exe",CheckFileExists=true}){if(d.ShowDialog()==DialogResult.OK)sqlite.Text=d.FileName;}}
        void TryUi(Action action){try{action();}catch(Exception e){MessageBox.Show(e.Message,"Проверьте параметры",MessageBoxButtons.OK,MessageBoxIcon.Warning);}}
        void SaveNotifications(){
            TryUi(()=>{
                Settings s=Input();long id;
                if(s.MaxEnabled&&(String.IsNullOrWhiteSpace(s.MaxToken)||!Int64.TryParse(s.MaxChat,out id)))throw new Exception("Укажите токен бота и числовой Chat ID или выключите уведомления.");
                // Изменение только уведомлений не переустанавливает расписание и не требует проверки базы.
                Settings comparison=new JavaScriptSerializer().Deserialize<Settings>(savedSignature);
                comparison.MaxEnabled=s.MaxEnabled;comparison.MaxToken=s.MaxToken;comparison.MaxChat=s.MaxChat;comparison.NotifySuccess=s.NotifySuccess;comparison.NotifyError=s.NotifyError;
                if(Signature(comparison)!=Signature(s)||!Dirty()){Install();return;}
                Work(()=>{Settings actual=Core.Load();actual.MaxEnabled=s.MaxEnabled;actual.MaxToken=s.MaxToken;actual.MaxChat=s.MaxChat;actual.NotifySuccess=s.NotifySuccess;actual.NotifyError=s.NotifyError;Core.Save(actual);},()=>{
                    LoadSettings();setupMode=0;RenderSetup();footer.Text="Уведомления сохранены. Расписание не изменено.";
                });
            });
        }
        void Install(){TryUi(()=>{Settings s=Input();Core.ValidateScope(s,true);if(s.CloudEnabled)Core.ValidateCloud(s,true);Core.SourceFiles(s).ToArray();if(configured&&saved!=null&&(s.Client!=saved.Client||s.Terminal!=saved.Terminal)){if((s.Client!=saved.Client&&String.Equals(s.Client,saved.Client,StringComparison.OrdinalIgnoreCase))||(s.Terminal!=saved.Terminal&&String.Equals(s.Terminal,saved.Terminal,StringComparison.OrdinalIgnoreCase)))throw new Exception("Не меняйте только регистр букв в названии существующей кассы или точки.");if(MessageBox.Show("Изменены названия точки или кассы. Новые копии будут в другой папке, прежние останутся по старому адресу. Продолжить?",Product,MessageBoxButtons.YesNo,MessageBoxIcon.Warning)!=DialogResult.Yes)return;}if(s.MaxEnabled){long id;if(String.IsNullOrEmpty(s.MaxToken)||!Int64.TryParse(s.MaxChat,out id))throw new Exception("Настройте токен и Chat ID либо отключите уведомления.");}if(MessageBox.Show("Применить настройки и включить ежедневное задание от SYSTEM в "+s.Time+"?\n\nПри последующих запусках старые архивы этой кассы будут удаляться по выбранному лимиту.",Product,MessageBoxButtons.YesNo,MessageBoxIcon.Question)==DialogResult.Yes)Work(()=>Core.Install(s),()=>{LoadSettings();setupMode=0;taskState="unknown";statusRevision++;SelectPage(0);footer.Text="Настройки применены. Запустите копирование для первой проверки.";});});}
        void RunTask(){if(Dirty()){SetupAt(0);MessageBox.Show("Сначала примените изменения. Автоматическое задание использует сохранённые настройки.");return;}if(current!=null&&current.Headline=="Копирование запущено"){RefreshStatus();return;}Work(()=>Core.Run("schtasks.exe",new[]{"/Run","/TN",Core.TaskName}),()=>footer.Text="Задание запущено в фоне. Результат появится на главной.");}
        void ManualBackup(){TryUi(()=>{if(configured&&Dirty()){SetupAt(0);throw new Exception("Сначала примените изменения, чтобы проверка соответствовала действующему заданию.");}Settings s=Input();Core.ValidateScope(s,true);if(s.CloudEnabled)Core.ValidateCloud(s,true);Core.SourceFiles(s).ToArray();if(MessageBox.Show(s.CloudEnabled?"Создать новую копию и проверить S3 полным скачиванием? Будет применён лимит хранения.":"Создать новую локальную копию? Будет применён лимит хранения.",Product,MessageBoxButtons.YesNo,MessageBoxIcon.Question)==DialogResult.Yes)Work(()=>Core.Backup(s,true));});}
        void DisableTask(){if(MessageBox.Show("Приостановить ежедневное копирование? Уже созданные архивы останутся.",Product,MessageBoxButtons.YesNo,MessageBoxIcon.Question)==DialogResult.Yes)Work(()=>Core.Run("schtasks.exe",new[]{"/Change","/TN",Core.TaskName,"/Disable"}));}
        void UpdateRestoreInfo(){if(restoreAccessRow!=null)restoreAccessRow.Visible=restoreIndex==1;Settings s=configured&&saved!=null?saved:Input();restoreInfo.Text=(restoreIndex==1?"Облачное хранилище · "+(recoveryAccess!=null?recoveryAccess.Bucket:String.IsNullOrWhiteSpace(s.Bucket)?"доступ не настроен":s.Bucket):"Локальная папка · "+s.LocalDir)+"\n"+(allCash.Checked?"Все торговые точки и кассы":"Касса: "+s.Client+" / "+s.Terminal);}
        void ClearArchives(){files=new RemoteFile[0];listedSettings=null;archives.Items.Clear();ShowEmpty("Загружаем список архивов…");if(restoreButton!=null)restoreButton.Enabled=false;}
        void ListArchives(Settings s,bool local){archiveListing=true;ShowEmpty("Загружаем список архивов…");Work(()=>{var fetched=readArchives(s,local);Invoke((Action)(()=>{listedSettings=s;files=fetched;archives.BeginUpdate();archives.Items.Clear();foreach(var f in files){bool native=NativeArchives.IsName(Path.GetFileName(f.Path));DateTime dt;string name=Path.GetFileName(f.Path);string date=name.Length>=23&&DateTime.TryParseExact(name.Substring(7,16),"yyyyMMdd-HHmmss'Z'",System.Globalization.CultureInfo.InvariantCulture,System.Globalization.DateTimeStyles.AssumeUniversal|System.Globalization.DateTimeStyles.AdjustToUniversal,out dt)?dt.ToLocalTime().ToString("dd.MM.yyyy HH:mm"):DateTime.TryParse(f.ModTime,out dt)?dt.ToLocalTime().ToString("dd.MM.yyyy HH:mm"):f.ModTime;var item=new ListViewItem(date);item.SubItems.Add(native?"ПРОСТОР":"ProStoreBackup");item.SubItems.Add((f.Size/1048576.0).ToString("0.0")+" МБ");item.SubItems.Add(f.Path);item.BackColor=archives.Items.Count%2==0?White:Color.FromArgb(244,249,247);archives.Items.Add(item);}archives.EndUpdate();if(fetched.Length==0)ShowEmpty("Архивов пока нет в этом хранилище.");else{restoreEmpty.Visible=false;archives.Visible=true;archiveCount.Text="Найдено архивов: "+fetched.Length;}}));Core.Message("Найдено архивов: "+fetched.Length);});}
        void Restore(){if(archives.SelectedIndices.Count==0||listedSettings==null)return;var f=files[archives.SelectedIndices[0]];var s=listedSettings;using(var d=new FolderBrowserDialog{Description="Выберите пустую папку восстановления",ShowNewFolderButton=true}){if(d.ShowDialog()!=DialogResult.OK)return;string dest=d.SelectedPath;Work(()=>{string result=Core.Recover(s,f,dest);Core.Message(result);Invoke((Action)(()=>{if(MessageBox.Show(result+"\n\nОткрыть папку восстановления?","Восстановление завершено",MessageBoxButtons.YesNo,MessageBoxIcon.Information)==DialogResult.Yes)Process.Start("explorer.exe",Core.Q(dest));}));});}}
        void OpenLocal(){TryUi(()=>{string p=Core.LocalBase(configured?saved:Input());if(Directory.Exists(p))Process.Start("explorer.exe",Core.Q(p));else MessageBox.Show("Папка появится после создания первой копии.");});}
        void OpenLog(){if(File.Exists(Core.LogPath))Process.Start("notepad.exe",Core.Q(Core.LogPath));else MessageBox.Show("Журнал пока пуст.");}
        void AppendJournal(string text){activity.SelectionStart=activity.TextLength;activity.SelectionLength=0;activity.SelectionColor=text.IndexOf("Ошибка",StringComparison.OrdinalIgnoreCase)>=0?ToneInk[3]:Ink;activity.SelectedText=text;activity.SelectionStart=activity.TextLength;activity.ScrollToCaret();}
        void ReadJournal(){try{if(!File.Exists(Core.LogPath)){journalInfo.Text=activity.TextLength>0?"События текущего сеанса · файл журнала ещё не создан.":"Пока нет записей. Результаты операций появятся здесь.";return;}using(var fs=new FileStream(Core.LogPath,FileMode.Open,FileAccess.Read,FileShare.ReadWrite)){if(fs.Length>100000)fs.Seek(-100000,SeekOrigin.End);using(var reader=new StreamReader(fs,Encoding.UTF8)){string text=reader.ReadToEnd();activity.Clear();foreach(var line in text.Split(new[]{"\r\n","\n"},StringSplitOptions.None))if(line.Length>0)AppendJournal(line+Environment.NewLine);}}activity.SelectionStart=activity.Text.Length;activity.ScrollToCaret();journalInfo.Text="Последние записи • полный журнал можно открыть отдельно.";}catch(Exception e){journalInfo.Text="Журнал не прочитан: "+e.Message;}}
        async void Work(Action action,Action onSuccess=null){if(busy)return;busy=true;statusRevision++;content.Enabled=false;applyHeader.Enabled=false;foreach(var n in nav)n.Enabled=false;busyProgress.Visible=true;busyProgress.MarqueeAnimationSpeed=30;footer.Text="Выполняется…";try{await Task.Run(action);footer.Text="Операция завершена";if(onSuccess!=null)onSuccess();}catch(Exception e){footer.Text="Операция не завершена";Core.Log("Ошибка: "+e.Message);if(archiveListing)ShowEmpty("Не удалось получить список архивов. Проверьте доступ и журнал. F5 — повторить.");else MessageBox.Show(e.Message,"Ошибка",MessageBoxButtons.OK,MessageBoxIcon.Error);}finally{content.Enabled=true;applyHeader.Enabled=true;foreach(var n in nav)n.Enabled=true;busyProgress.MarqueeAnimationSpeed=0;busyProgress.Visible=false;archiveListing=false;busy=false;UpdateFields();PresentOverview();RefreshStatus();if(selected==3)ReadJournal();}}
        protected override void OnFormClosing(FormClosingEventArgs e){if(busy){e.Cancel=true;MessageBox.Show("Дождитесь завершения текущей операции.");}else if(Dirty()&&MessageBox.Show("Есть несохранённые изменения. Закрыть программу без применения?",Product,MessageBoxButtons.YesNo,MessageBoxIcon.Question)!=DialogResult.Yes)e.Cancel=true;if(!e.Cancel)refreshTimer.Stop();base.OnFormClosing(e);}
    }
}
