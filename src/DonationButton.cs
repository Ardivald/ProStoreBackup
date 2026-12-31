using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using System.IO;
using System.Linq;

namespace ProStoreBackup {
    // Вариант выбирается один раз при открытии окна; ночное задание не затрагивается.
    sealed class DonationButton : Button {
        // Все прежние фразы сохранены; у каждой пиктограммы несколько подходящих подписей.
        static readonly string[] captions={
            "От души душевно в душу!",
            "На мороженку",
            "На кофеёк",
            "На подкрепиться!",
            "На ночную смену",
            "Через тернии к звёздам!",
            "У Курского вокзала...",
            "Взбодрить!",
            "Коллеге",
            "Держи краба!",
            "На борьбу с багами",
            "На топливо для ракеты",
            "Подкинуть уголька",
            "На подзарядку!",
            "За труды праведные",
            "На плюшку к чаю",
            "Чтоб код компилился!",
            "На профилактику выгорания",
            "На следующую версию",
            "Работает? И то хлеб!",
            "На развитие энтузиазма",
            "За идею!",
            "С меня кофе!",
            "Наш человек!",
            "Копейка код бережёт",
            "На маленькие радости",
            "Чтоб запал не иссяк",
            "Добро возвращается",
            "Почему бы и да?",
            "Просто по-человечески",
            "Чтоб иссяк не запал",
            "Чтоб баги не баговались!",
            "Да прибудет кофе!",
            "Взлёт разрешаю!",
            "Дать импульс!",
            "На пару байтов вдохновения",
            "Добрый коммит",
            "На обнову!",
            "Чтоб всё было ровно",
            "На мегабайт счастья",
            "Держи, мастер!",
            "На свет в серверной",
            "Пусть трудится труженик!",
            "Да не прервётся поток!",
            "Бодрости духа, коду чистоты!",
            "Во славу стабильности!",
            "На безаварийный полёт",
            "За всё хорошее",
            "От хорошего человека",
            "Кофе в продакшен!"
        };
        static readonly Color Ink=Color.FromArgb(251,235,209), Gold=Color.FromArgb(232,188,121), Coral=Color.FromArgb(239,96,81);
        readonly int variant, captionIndex;
        bool hovering;
        internal bool ShowCaption { get; set; }
        internal int Variant { get { return variant; } }
        internal string Caption { get { return captions[captionIndex]; } }
        internal string DonationTip { get { return Caption+"\nДобровольная поддержка проекта через СБП"; } }
        internal const int Count=15;
        static readonly int[][] matching={
            new[]{2,4,22,32,49,17}, new[]{2,22,49,17,28}, new[]{0,21,25,27,28,29,47,48},
            new[]{5,11,18,33,46}, new[]{7,13,17,20,26,30,34,44}, new[]{8,9,23,40,47},
            new[]{1,25,28}, new[]{3,15,19,14}, new[]{4,41,44,43}, new[]{10,16,24,31,45},
            new[]{20,21,35,39,34}, new[]{24,28,14,47,48}, new[]{12,26,30,42,44},
            new[]{16,35,36,37,38,43,45}, new[]{6,3,28,29}
        };
        internal static int CaptionCount { get { return captions.Length; } }
        internal struct Choice {
            public readonly int Icon, CaptionIndex;
            public Choice(int icon,int captionIndex) { Icon=icon;CaptionIndex=captionIndex; }
            public override string ToString() { return Icon+"|"+CaptionIndex; }
        }
        public DonationButton() : this(ChooseNext()) {}
        internal DonationButton(int icon) : this(new Choice(icon,0)) {}
        internal DonationButton(Choice choice) {
            if(choice.Icon<0||choice.Icon>=Count)throw new ArgumentOutOfRangeException("icon");
            if(choice.CaptionIndex<0||choice.CaptionIndex>=CaptionCount)throw new ArgumentOutOfRangeException("captionIndex");
            variant=choice.Icon;captionIndex=choice.CaptionIndex;
            AccessibleName="Добровольная поддержка проекта через СБП — "+Caption;
            SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);
            FlatStyle=FlatStyle.Flat;FlatAppearance.BorderSize=0;
        }
        // В локальном профиле хранятся только два номера последних вариантов.
        static Choice ChooseNext() {
            string local=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string stateFile=String.IsNullOrEmpty(local)?null:Path.Combine(local,"ProStoreBackup","donation-icon.txt");
            return ChooseNext(stateFile,new Random(Guid.NewGuid().GetHashCode()));
        }
        internal static Choice ChooseNext(string stateFile,Random random) {
            int lastIcon=-1,lastCaption=-1,parsed;
            if(!String.IsNullOrEmpty(stateFile)) {
                try {
                    if(File.Exists(stateFile)) {
                        string[] parts=File.ReadAllText(stateFile).Split('|');
                        // Одно число — формат версии 0.2.5.
                        if(parts.Length>0&&Int32.TryParse(parts[0],out parsed))lastIcon=parsed;
                        if(parts.Length>1&&Int32.TryParse(parts[1],out parsed))lastCaption=parsed;
                    }
                } catch { }
            }
            int icon=NextIndex(Count,lastIcon,random);var choices=matching[icon].Where(i=>i!=lastCaption).ToArray();
            var next=new Choice(icon,choices[random.Next(choices.Length)]);
            if(!String.IsNullOrEmpty(stateFile)) {
                try { Directory.CreateDirectory(Path.GetDirectoryName(stateFile));File.WriteAllText(stateFile,next.ToString()); }
                catch { }
            }
            return next;
        }
        internal static int NextIndex(int count,int last,Random random) {
            if(count<=1)return 0;
            if(last<0||last>=count)return random.Next(count);
            int next=random.Next(count-1);
            return next>=last?next+1:next;
        }
        internal static void SelfTest(string root) {
            var random=new Random(21);
            foreach(int count in new[]{Count,CaptionCount})for(int last=-1;last<count;last++) {
                var seen=new bool[count];
                for(int i=0;i<2000;i++) {
                    int next=NextIndex(count,last,random);
                    if(next<0||next>=count||next==last)throw new Exception("Donation rotation failed");
                    seen[next]=true;
                }
                for(int i=0;i<count;i++)if(i!=last&&!seen[i])throw new Exception("Donation rotation cannot reach variant");
            }
            if(matching.Length!=Count||matching.Any(x=>x.Distinct().Count()<2)||!matching.SelectMany(x=>x).Distinct().OrderBy(x=>x).SequenceEqual(Enumerable.Range(0,CaptionCount)))throw new Exception("Donation caption mapping incomplete");
            var unique=new System.Collections.Generic.HashSet<string>();
            foreach(string caption in captions)if(String.IsNullOrWhiteSpace(caption)||!unique.Add(caption))throw new Exception("Donation caption missing or repeated");
            string stateFile=Path.Combine(root,"donation-test","last.txt");
            Directory.CreateDirectory(Path.GetDirectoryName(stateFile));File.WriteAllText(stateFile,"2");
            var prev=ChooseNext(stateFile,new Random(0));
            if(prev.Icon==2)throw new Exception("Donation state migration failed");
            for(int i=0;i<100;i++) {
                var next=ChooseNext(stateFile,new Random(i));
                if(next.Icon==prev.Icon||next.CaptionIndex==prev.CaptionIndex||!matching[next.Icon].Contains(next.CaptionIndex)||File.ReadAllText(stateFile)!=next.ToString())throw new Exception("Donation state failed");
                prev=next;
            }
            File.WriteAllText(stateFile,"invalid|999999");
            var recovered=ChooseNext(stateFile,new Random(0));
            if(recovered.Icon<0||recovered.Icon>=Count||recovered.CaptionIndex<0||recovered.CaptionIndex>=CaptionCount)throw new Exception("Donation invalid state failed");
            for(int icon=0;icon<Count;icon++) {
                using(var bitmap=new Bitmap(32,32))using(var g=Graphics.FromImage(bitmap)) {
                    g.Clear(Color.Black);DrawIcon(g,icon);
                    int colored=0;
                    for(int x=0;x<32;x++)for(int y=0;y<32;y++)if(bitmap.GetPixel(x,y).ToArgb()!=Color.Black.ToArgb())colored++;
                    if(colored<20)throw new Exception("Donation icon rendered empty");
                }
            }
        }
        protected override void OnPaint(PaintEventArgs e) {
            var g=e.Graphics;g.Clear(Parent==null?SystemColors.Control:Parent.BackColor);
            g.SmoothingMode=SmoothingMode.AntiAlias;
            g.PixelOffsetMode=PixelOffsetMode.HighQuality;
            float w=Width-1,h=Height-1,r=ShowCaption?10f:Math.Min(w,h)*0.19f,d=r*2;
            using(var shape=new GraphicsPath()) {
                shape.AddArc(.5f,.5f,d,d,180,90);shape.AddArc(w-d-.5f,.5f,d,d,270,90);shape.AddArc(w-d-.5f,h-d-.5f,d,d,0,90);shape.AddArc(.5f,h-d-.5f,d,d,90,90);shape.CloseFigure();
                using(var fill=new SolidBrush(hovering?Color.FromArgb(45,76,80):Color.FromArgb(24,49,54)))g.FillPath(fill,shape);
                using(var edge=new Pen(hovering?Gold:Color.FromArgb(69,99,102),1))g.DrawPath(edge,shape);
            }
            // В широкой кнопке иконка слева, подпись и назначение кнопки — справа.
            float iconSize=ShowCaption?Height*.52f:Math.Min(Width,Height);
            float scale=iconSize/32f;
            var state=g.Save();g.TranslateTransform(ShowCaption?Height*.10f:(Width-iconSize)/2,(Height-iconSize)/2);g.ScaleTransform(scale,scale);
            DrawIcon(g,variant);g.Restore(state);
            if(ShowCaption)DrawCaption(g);
            if(Focused&&ShowFocusCues)ControlPaint.DrawFocusRectangle(g,new Rectangle(2,2,Width-4,Height-4),Ink,Color.FromArgb(24,49,54));
        }
        void DrawCaption(Graphics g) {
            int left=(int)(Height*.68f),width=Math.Max(1,Width-left-7);
            var flags=TextFormatFlags.WordBreak|TextFormatFlags.NoPadding|TextFormatFlags.NoPrefix;
            using(var hintFont=new Font(Font.FontFamily,Font.Size*.87f,FontStyle.Regular)) {
                int captionHeight=TextRenderer.MeasureText(g,Caption,Font,new Size(width,Int32.MaxValue),flags).Height;
                int hintHeight=TextRenderer.MeasureText(g,"Поддержать проект",hintFont,new Size(width,Int32.MaxValue),flags).Height;
                int top=Math.Max(3,(Height-captionHeight-hintHeight-3)/2);
                TextRenderer.DrawText(g,Caption,Font,new Rectangle(left,top,width,captionHeight),Ink,flags);
                TextRenderer.DrawText(g,"Поддержать проект",hintFont,new Rectangle(left,top+captionHeight+3,width,hintHeight),Color.FromArgb(217,201,173),flags);
            }
        }
        // Все пиктограммы рисуются в координатах 32×32 без внешних изображений.
        static Pen Stroke(Color color,float width=1.65f) {
            return new Pen(color,width){StartCap=LineCap.Round,EndCap=LineCap.Round,LineJoin=LineJoin.Round};
        }
        static void DrawPath(Graphics g,Pen pen,Action<GraphicsPath> make) {
            using(var p=new GraphicsPath()){make(p);g.DrawPath(pen,p);}
        }
        static void Heart(Graphics g,float x,float y,float s,Color color,bool filled) {
            using(var p=new GraphicsPath()) {
                p.StartFigure();p.AddBezier(x,y+3*s,x-5*s,y-1*s,x-5*s,y-5*s,x-2.5f*s,y-5*s);
                p.AddBezier(x-2.5f*s,y-5*s,x-1*s,y-5*s,x-.3f*s,y-4*s,x,y-3*s);
                p.AddBezier(x,y-3*s,x+.3f*s,y-4*s,x+1*s,y-5*s,x+2.5f*s,y-5*s);
                p.AddBezier(x+2.5f*s,y-5*s,x+5*s,y-5*s,x+5*s,y-1*s,x,y+3*s);p.CloseFigure();
                if(filled)using(var b=new SolidBrush(color))g.FillPath(b,p);else using(var p2=Stroke(color,1.45f))g.DrawPath(p2,p);
            }
        }
        static void RoundRect(Graphics g,Pen pen,float x,float y,float w,float h,float r) {
            DrawPath(g,pen,p=>{float d=2*r;p.AddArc(x,y,d,d,180,90);p.AddArc(x+w-d,y,d,d,270,90);p.AddArc(x+w-d,y+h-d,d,d,0,90);p.AddArc(x,y+h-d,d,d,90,90);p.CloseFigure();});
        }
        internal static void DrawIcon(Graphics g,int icon) {
            using(var line=Stroke(Ink))using(var accent=Stroke(Gold)) {
                switch(icon) {
                case 0: // Чашка и сердечко из пара.
                    DrawPath(g,line,p=>{p.AddLine(7,15,22,15);p.AddBezier(22,15,22,21,19,24,14.5f,24);p.AddBezier(14.5f,24,10,24,7,21,7,15);});
                    DrawPath(g,line,p=>{p.AddBezier(22,16,28,14.5f,28,21,21,21);});
                    DrawPath(g,line,p=>{p.AddBezier(5,25,11,30,20,30,25,25);p.AddLine(25,25,5,25);});
                    DrawPath(g,accent,p=>{p.AddBezier(14,11,15,8,7.5f,8,10.5f,4.6f);p.AddBezier(10.5f,4.6f,12,2.4f,14.2f,4,15,5.2f);p.AddBezier(15,5.2f,18,1.1f,22,4.2f,19,7.2f);p.AddBezier(19,7.2f,17.5f,8.5f,15.2f,9.5f,14,11);});
                    break;
                case 1: // Стаканчик кофе с красным сердцем.
                    DrawPath(g,line,p=>{p.AddLine(8,11,10,26);p.AddBezier(10,26,10.3f,28,11,28,13,28);p.AddLine(13,28,19,28);p.AddBezier(19,28,21,28,21.7f,28,22,26);p.AddLine(22,26,24,11);});
                    RoundRect(g,line,6,7,20,4,1.5f);
                    DrawPath(g,line,p=>{p.AddLine(10,7,11,4);p.AddLine(11,4,21,4);p.AddLine(21,4,22,7);});
                    Heart(g,16,20,1.05f,Coral,true);break;
                case 2: // Открытая ладонь и сердце.
                    Heart(g,16,10.4f,1.2f,Coral,true);
                    DrawPath(g,line,p=>{p.AddLine(4.5f,20,8.5f,17.4f);p.AddBezier(8.5f,17.4f,12,15.5f,15,19,18.3f,19);p.AddBezier(18.3f,19,21.5f,19,21.5f,22,18.2f,22);p.AddLine(18.2f,22,12.5f,22);p.StartFigure();p.AddLine(21,20,25.5f,16.9f);p.AddBezier(25.5f,16.9f,28.5f,15.4f,30,18.1f,27.4f,20.2f);p.AddLine(27.4f,20.2f,20.1f,26);p.AddBezier(20.1f,26,17.5f,28.2f,15,27.8f,10.9f,26.8f);p.AddBezier(10.9f,26.8f,8.1f,25.8f,6.6f,26.1f,4.5f,27.5f);p.AddLine(4.5f,27.5f,4.5f,20);});break;
                case 3: // Ракета, окно и след старта.
                    DrawPath(g,line,p=>{p.AddBezier(10,19,11,10,17,5,27,5);p.AddBezier(27,5,27,15,22,21,13,23);p.AddLine(13,23,10,19);p.CloseFigure();});
                    DrawPath(g,line,p=>{p.AddLines(new[]{new PointF(10.8f,15),new PointF(6.5f,15.5f),new PointF(4,21),new PointF(10,19)});p.StartFigure();p.AddLines(new[]{new PointF(17.2f,22),new PointF(17,26),new PointF(11.5f,28),new PointF(13,23)});});
                    g.DrawEllipse(accent,17.6f,9.2f,5.2f,5.2f);g.DrawLine(accent,8.5f,23,5,26.5f);g.DrawLine(accent,7,21,4,24);g.DrawLine(accent,11,25,8,28);break;
                case 4: // Зарядка проекта.
                    RoundRect(g,line,4,9,23,14,2);DrawPath(g,line,p=>{p.AddLine(27,13,29,13);p.AddLine(29,13,29,19);p.AddLine(29,19,27,19);});
                    using(var b=new SolidBrush(Gold))g.FillPolygon(b,new[]{new PointF(16,11),new PointF(11,17),new PointF(15,17),new PointF(13.5f,22),new PointF(20,15),new PointF(16,15)});break;
                case 5: // Рукопожатие: простые манжеты и соединённые кисти.
                    DrawPath(g,line,p=>{p.AddPolygon(new[]{new PointF(4,9),new PointF(10,12),new PointF(6.5f,20),new PointF(1.7f,17)});p.AddPolygon(new[]{new PointF(28,9),new PointF(22,12),new PointF(25.5f,20),new PointF(30.3f,17)});});
                    DrawPath(g,line,p=>{p.AddLine(10,13,13,12);p.AddLine(13,12,16,13);p.StartFigure();p.AddLine(22.5f,13,19,11.8f);p.AddBezier(19,11.8f,17.5f,11.4f,16.9f,11.8f,15.5f,13);p.AddLine(15.5f,13,12.4f,16);p.AddBezier(12.4f,16,11,17.8f,13.3f,18.7f,14.7f,17.8f);p.AddLine(14.7f,17.8f,17,16.1f);p.AddLine(17,16.1f,23.5f,21.2f);p.AddBezier(23.5f,21.2f,25.4f,22.9f,23.6f,24.5f,22,23.3f);p.AddLine(22,23.3f,18.3f,20.5f);});
                    DrawPath(g,line,p=>{p.AddLine(7,18.6f,10.2f,22.3f);p.AddBezier(10.2f,22.3f,13.3f,25,16.7f,28.2f,19,25.6f);p.AddLine(19,25.6f,15.7f,23);p.StartFigure();p.AddBezier(19,25.3f,21,27,23,25.1f,21.6f,23.5f);});
                    break;
                case 6: // Мороженое.
                    DrawPath(g,line,p=>{p.AddLine(8,15,16,29);p.AddLine(16,29,24,15);p.CloseFigure();});
                    DrawPath(g,accent,p=>{p.AddBezier(7,15,4,11,8,7,11,7);p.AddBezier(11,7,10,1,22,1,22,7);p.AddBezier(22,7,27,7,28,12,24,15);});
                    g.DrawLine(line,11,19,19,22);g.DrawLine(line,14,24,21,18);break;
                case 7: // Хлеб, плюшка к чаю.
                    DrawPath(g,line,p=>{p.AddBezier(4,21,5,8,18,4,26,13);p.AddBezier(26,13,31,19,25,25,19,26);p.AddBezier(19,26,9,29,3,26,4,21);p.CloseFigure();});
                    g.DrawLine(accent,11,12,13,17);g.DrawLine(accent,16,10,18,15);g.DrawLine(accent,21,12,23,17);break;
                case 8: // Ночная смена: месяц и звезда.
                    DrawPath(g,accent,p=>{p.AddBezier(22,5,9,1,3,11,6,20);p.AddBezier(6,20,10,30,24,29,28,19);p.AddBezier(28,19,16,22,11,11,22,5);p.CloseFigure();});
                    g.DrawLine(line,24,5,24,13);g.DrawLine(line,20,9,28,9);break;
                case 9: // Жучок — на борьбу с багами.
                    g.DrawEllipse(line,10,11,12,16);g.DrawEllipse(accent,12,5,8,6);g.DrawLine(line,16,13,16,26);
                    for(int i=0;i<3;i++){float y=14+4*i;g.DrawLine(line,10,y,6,y-2);g.DrawLine(line,22,y,26,y-2);}
                    g.DrawLine(accent,13,5,10,2.5f);g.DrawLine(accent,19,5,22,2.5f);break;
                case 10: // Идея, свет.
                    DrawPath(g,line,p=>{p.AddBezier(12,21,12,17,7,16,7,11);p.AddBezier(7,11,7,0,25,0,25,11);p.AddBezier(25,11,25,16,20,17,20,21);p.AddLine(20,21,12,21);p.CloseFigure();});
                    g.DrawLine(accent,12,24,20,24);g.DrawLine(accent,14,27,18,27);g.DrawLine(accent,16,13,16,20);g.DrawLine(accent,13,12,16,14);g.DrawLine(accent,19,12,16,14);break;
                case 11: // Монетка с сердцем.
                    g.DrawEllipse(accent,4,4,24,24);g.DrawEllipse(line,7.5f,7.5f,17,17);
                    Heart(g,16,16.5f,1.05f,Coral,true);break;
                case 12: // Запал.
                    DrawPath(g,accent,p=>{p.AddBezier(16,3,24,9,28,15,26,21);p.AddBezier(26,21,24,31,5,31,6,19);p.AddBezier(6,19,6,14,12,11,12,7);p.AddBezier(12,7,15,10,15,14,16,15);p.AddBezier(16,15,20,10,16,7,16,3);p.CloseFigure();});
                    using(var fill=new SolidBrush(Coral))g.FillEllipse(fill,13,19,6,7);break;
                case 13: // Коммит, код, терминал.
                    RoundRect(g,line,3,6,26,20,2);g.DrawLine(accent,9,12,13,16);g.DrawLine(accent,13,16,9,20);g.DrawLine(line,16,20,24,20);break;
                case 14: // Вокзал: условный силуэт поезда.
                    RoundRect(g,line,7,4,18,21,4);RoundRect(g,accent,10,7,12,8,1.5f);
                    g.DrawEllipse(line,10,18,3,3);g.DrawEllipse(line,19,18,3,3);
                    g.DrawLine(accent,12,25,8,29);g.DrawLine(accent,20,25,24,29);break;
                }
            }
        }
        protected override void OnMouseEnter(EventArgs e){base.OnMouseEnter(e);hovering=true;Invalidate();}
        protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);hovering=false;Invalidate();}
        protected override void OnGotFocus(EventArgs e){base.OnGotFocus(e);Invalidate();}
        protected override void OnLostFocus(EventArgs e){base.OnLostFocus(e);Invalidate();}
    }
}
