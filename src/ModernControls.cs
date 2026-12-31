using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace ProStoreBackup {
    // Единый стиль поверх WinForms: сохраняем штатные фокус, клавиатуру и события Button.
    internal static class Surface {
        internal static GraphicsPath Round(RectangleF r,float radius){
            var p=new GraphicsPath(); float d=Math.Min(radius*2,Math.Min(r.Width,r.Height));
            if(d<=0){p.AddRectangle(r);return p;}
            p.AddArc(r.X,r.Y,d,d,180,90);p.AddArc(r.Right-d,r.Y,d,d,270,90);p.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);p.AddArc(r.X,r.Bottom-d,d,d,90,90);p.CloseFigure();return p;
        }
        internal static Color Mix(Color a,Color b,float t){return Color.FromArgb((int)(a.R+(b.R-a.R)*t),(int)(a.G+(b.G-a.G)*t),(int)(a.B+(b.B-a.B)*t));}
    }
    internal sealed class SoftButton:Button {
        internal Color Outline=Color.FromArgb(207,221,218);
        internal string Glyph="";
        internal bool Navigation;
        bool over,pressed;
        public SoftButton(){SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);UseVisualStyleBackColor=false;FlatStyle=FlatStyle.Flat;FlatAppearance.BorderSize=0;}
        protected override void OnMouseEnter(EventArgs e){over=true;Invalidate();base.OnMouseEnter(e);}
        protected override void OnMouseLeave(EventArgs e){over=pressed=false;Invalidate();base.OnMouseLeave(e);}
        protected override void OnMouseDown(MouseEventArgs e){pressed=true;Invalidate();base.OnMouseDown(e);}
        protected override void OnMouseUp(MouseEventArgs e){pressed=false;Invalidate();base.OnMouseUp(e);}
        protected override void OnGotFocus(EventArgs e){Invalidate();base.OnGotFocus(e);}
        protected override void OnLostFocus(EventArgs e){Invalidate();base.OnLostFocus(e);}
        protected override void OnEnabledChanged(EventArgs e){Invalidate();base.OnEnabledChanged(e);}
        protected override void OnPaint(PaintEventArgs e){
            var g=e.Graphics;g.Clear(Parent==null?SystemColors.Control:Parent.BackColor);g.SmoothingMode=SmoothingMode.AntiAlias;
            var fill=Enabled?(pressed?Surface.Mix(BackColor,Color.Black,.14f):over?Surface.Mix(BackColor,ForeColor,.09f):BackColor):Color.FromArgb(228,235,234);
            var ink=Enabled?ForeColor:Color.FromArgb(126,143,141);
            using(var path=Surface.Round(new RectangleF(.6f,.6f,Width-1.6f,Height-1.6f),8f))using(var br=new SolidBrush(fill)){g.FillPath(br,path);if(!Navigation)using(var pen=new Pen(Enabled?Outline:fill,1)){g.DrawPath(pen,path);}}
            int x=Navigation?12:Padding.Left;var rect=new Rectangle(x,0,Math.Max(1,Width-x-Padding.Right),Height);
            if(Glyph.Length>0){using(var iconFont=new Font("Segoe MDL2 Assets",14f))TextRenderer.DrawText(g,Glyph,iconFont,new Rectangle(x,0,25,Height),ink,TextFormatFlags.VerticalCenter|TextFormatFlags.HorizontalCenter|TextFormatFlags.NoPadding);rect.X+=34;rect.Width=Math.Max(1,rect.Width-34);}
            var flags=TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis|(Navigation?TextFormatFlags.Left:TextFormatFlags.HorizontalCenter);
            TextRenderer.DrawText(g,Text,Font,rect,ink,flags);
            if(Focused&&ShowFocusCues)using(var path=Surface.Round(new RectangleF(3,3,Width-7,Height-7),6f))using(var pen=new Pen(ink,1)){pen.DashStyle=DashStyle.Dot;g.DrawPath(pen,path);}
        }
    }
    internal sealed class SoftPanel:Panel {
        internal Color Outline=Color.FromArgb(213,225,222);
        internal int Radius=12;
        public SoftPanel(){SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);}
        protected override void OnPaintBackground(PaintEventArgs e){
            var g=e.Graphics;g.Clear(Parent==null?BackColor:Parent.BackColor);g.SmoothingMode=SmoothingMode.AntiAlias;
            using(var p=Surface.Round(new RectangleF(.6f,.6f,Width-1.6f,Height-1.6f),Radius))using(var b=new SolidBrush(BackColor))using(var pen=new Pen(Outline,1)){g.FillPath(b,p);g.DrawPath(pen,p);}
        }
    }
}
