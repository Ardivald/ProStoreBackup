using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Windows.Forms;

namespace ProStoreBackup {
    // Полоска наличия архивов: это история файлов, а не утверждение о проверке содержимого.
    sealed class ArchiveTimeline : Control {
        bool[] days=new bool[7];bool available;
        public ArchiveTimeline(){SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);BackColor=Color.White;Cursor=Cursors.Hand;AccessibleName="Архивы на диске за последние семь дней";}
        public void SetDays(bool[] values){available=values!=null&&values.Length==7;days=available?values:new bool[7];Invalidate();}
        protected override void OnPaint(PaintEventArgs e){var g=e.Graphics;g.Clear(BackColor);g.SmoothingMode=SmoothingMode.AntiAlias;float stride=Width/7f;var dayFont=new Font("Segoe UI",9,FontStyle.Bold);var leftFont=new Font("Segoe UI",11,FontStyle.Bold);using(dayFont)using(leftFont)using(var on=new SolidBrush(Color.FromArgb(224,243,232)))using(var off=new SolidBrush(Color.FromArgb(235,240,240)))using(var muted=new SolidBrush(Color.FromArgb(93,109,113))){
            for(int i=0;i<7;i++){var date=DateTime.Today.AddDays(i-6);var rr=new RectangleF(i*stride+3,1,stride-6,Height-3);g.FillRectangle(available&&days[i]?on:off,rr);if(i==6)using(var p=new Pen(Color.FromArgb(65,118,111),1))g.DrawRectangle(p,rr.X,rr.Y,rr.Width,rr.Height);var x=rr.X+6;g.DrawString(date.ToString("ddd dd",CultureInfo.GetCultureInfo("ru-RU")),dayFont,muted,x,rr.Y+3);if(available&&days[i]){
                    // Галочка означает только наличие архива в этот день, не проверку его целостности.
                    using(var mark=new Pen(Color.FromArgb(27,104,75),2.1f)){mark.StartCap=LineCap.Round;mark.EndCap=LineCap.Round;mark.LineJoin=LineJoin.Round;g.DrawLines(mark,new[]{new PointF(x+2,rr.Y+29),new PointF(x+6,rr.Y+33),new PointF(x+14,rr.Y+24)});}
                }else g.DrawString("—",leftFont,muted,x,rr.Y+20);}
        }}
    }
}
