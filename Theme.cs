using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace TVHotkeys {
    static class Theme {
        internal static readonly Color Ink=Hex(0x172C27), Sub=Hex(0x516460), Edge=Hex(0xDBE4E1),
            Pine=Hex(0x09644E), Mint=Hex(0xE6F6ED), Mist=Hex(0xF3F6F5), Violet=Hex(0x694D92);
        internal static Color Hex(int rgb) { return Color.FromArgb(rgb | unchecked((int)0xff000000)); }
        internal static GraphicsPath Round(RectangleF r,float radius) {
            float d=radius*2;
            var p=new GraphicsPath();
            p.AddArc(r.X,r.Y,d,d,180,90);
            p.AddArc(r.Right-d,r.Y,d,d,270,90);
            p.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);
            p.AddArc(r.X,r.Bottom-d,d,d,90,90);
            p.CloseFigure();
            return p;
        }
        internal static void Box(Graphics g,RectangleF rect,float r,Color fill,Color border,float width) {
            using(var p=Round(rect,r))
            using(var b=new SolidBrush(fill))
            using(var pen=new Pen(border,width)) {
                g.FillPath(b,p);
                g.DrawPath(pen,p);
            }
        }
        internal static void Mark(Graphics g,float x,float y,float size) {
            var state=g.Save();
            g.SmoothingMode=SmoothingMode.AntiAlias;
            g.TranslateTransform(x,y);
            g.ScaleTransform(size/40,size/40);
            Box(g,new RectangleF(1,1,38,38),10,Pine,Pine,1);
            using(var p=new Pen(Color.White,2.5f) {StartCap=LineCap.Round,EndCap=LineCap.Round}) {
                g.DrawLine(p,10,30,30,30);
                g.DrawBezier(p,20,25,20,18,21,15,27,12);
            }
            using(var b=new SolidBrush(Hex(0xC8F694))) {
                g.FillClosedCurve(b,new[]{new Point(20,19),new Point(21,12),new Point(31,8),new Point(29,17)});
                g.FillClosedCurve(Brushes.White,new[]{new Point(18,22),new Point(11,20),new Point(9,13),new Point(17,15)});
            }
            g.Restore(state);
        }
        internal static void Symbol(Graphics g,string kind,float x,float y,float size,Color color) {
            var state=g.Save();
            g.TranslateTransform(x,y);
            g.ScaleTransform(size/20,size/20);
            using(var p=new Pen(color,1.65f) {StartCap=LineCap.Round, EndCap=LineCap.Round, LineJoin=LineJoin.Round})
            using(var b=new SolidBrush(color)) {
                switch(kind) {
                    case "search":
                        g.DrawEllipse(p,2,2,12,12);g.DrawLine(p,12.5f,12.5f,18,18);break;
                    case "plant":
                        g.DrawBezier(p,10,17,10,11,10,7,16,5);
                        g.FillClosedCurve(b,new[]{new Point(10,10),new Point(12,4),new Point(18,3),new Point(16,9)});
                        g.FillClosedCurve(b,new[]{new Point(9,13),new Point(4,12),new Point(2,6),new Point(8,8)});
                        g.DrawLine(p,6,17,14,17);break;
                    case "zombie":
                        g.DrawArc(p,2,2,16,15,145,250);
                        g.DrawLines(p,new[]{new PointF(3.45f,13.8f),new PointF(6,15),new PointF(6,18),new PointF(14,18),new PointF(14,15),new PointF(16.55f,13.8f)});
                        g.FillEllipse(b,5,8,3.8f,3.8f);g.FillEllipse(b,11,8,3.8f,3.8f);
                        g.DrawLine(p,10,16,10,18);break;
                    case "locate":
                        g.DrawEllipse(p,3,3,14,14);g.DrawEllipse(p,8,8,4,4);
                        g.DrawLine(p,10,1,10,4);g.DrawLine(p,10,16,10,19);
                        g.DrawLine(p,1,10,4,10);g.DrawLine(p,16,10,19,10);break;
                    case "folder":
                        g.DrawPolygon(p,new[]{new Point(2,5),new Point(2,16),new Point(18,16),new Point(18,6),new Point(10,6),new Point(8,4),new Point(2,4)});break;
                    case "down":
                        g.DrawLines(p,new[]{new Point(5,8),new Point(10,13),new Point(15,8)});break;
                    case "play":
                        g.FillPolygon(b,new[]{new Point(5,3),new Point(17,10),new Point(5,17)});break;
                    case "pause":
                        g.FillRectangle(b,5,4,3,12);g.FillRectangle(b,12,4,3,12);break;
                    case "check":
                        g.DrawLines(p,new[]{new Point(5,10),new Point(9,14),new Point(15,6)});break;
                }
            }
            g.Restore(state);
        }
    }

    enum Face { Default, Primary, Tab, Path, Link, Choice, Tick, Badge, Key }
    sealed class ActionButton : Button {
        internal readonly Face FaceType;
        internal bool Selected=false, Drop=false;
        internal string Symbol;
        internal float Unit=1;
        bool hover, pressed;
        internal ActionButton(string text,Face face=Face.Default,string symbol=null) {
            Text=text;
            FaceType=face;
            Symbol=symbol;
            FlatStyle=FlatStyle.Flat;
            FlatAppearance.BorderSize=0;
            DoubleBuffered=true;
            Cursor=Cursors.Hand;
            if(face==Face.Badge || face==Face.Key) { TabStop=false;Cursor=Cursors.Default;AccessibleRole=AccessibleRole.StaticText; }
            if(face==Face.Tab) AccessibleRole=AccessibleRole.PageTab;
            if(face==Face.Tick) AccessibleRole=AccessibleRole.CheckButton;
        }
        protected override void OnMouseEnter(EventArgs e) { hover=true;Invalidate();base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover=false;pressed=false;Invalidate();base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { pressed=true;Invalidate();base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { pressed=false;Invalidate();base.OnMouseUp(e); }
        protected override void OnPaint(PaintEventArgs e) {
            var g=e.Graphics;
            g.Clear(Parent.BackColor);
            g.SmoothingMode=SmoothingMode.AntiAlias;
            float s=Unit;
            int icon=(int)Math.Round(18*s), gap=(int)Math.Round(7*s);
            var fore=Theme.Ink;
            var border=Theme.Edge;
            var fill=Color.White;
            var accent=Symbol=="zombie"?Theme.Violet:Theme.Pine;
            bool box=true, over=hover && Enabled && TabStop;
            switch(FaceType) {
                case Face.Primary:
                    border=fill=Enabled?(pressed?Theme.Hex(0x054838):over?Theme.Hex(0x0B765B):Theme.Pine):Theme.Hex(0xDEE6E3);
                    fore=Color.White;break;
                case Face.Tab:
                    box=false;fore=Selected || over?Theme.Pine:Theme.Sub;
                    using(var b=new SolidBrush(Selected?Theme.Pine:Theme.Edge)) {
                        float line=Selected?3*s:s;
                        g.FillRectangle(b,0,Height-line,Width,line);
                    }
                    break;
                case Face.Link:
                    box=false;fore=over?Theme.Ink:Theme.Pine;break;
                case Face.Choice:
                    if(Selected) {
                        border=fore=accent;
                        fill=Symbol=="zombie"?Theme.Hex(0xF4EFFA):Theme.Mint;
                    } else if(over) {border=accent;fill=Theme.Mist;}
                    break;
                case Face.Badge:
                    fore=Selected?Theme.Pine:Theme.Sub;
                    fill=border=Selected?Theme.Mint:Theme.Mist;break;
                case Face.Tick: box=false;break;
                case Face.Key: fill=Theme.Mist;break;
                case Face.Path: if(over) border=Theme.Pine; break;
                default: if(over) fill=Theme.Mist;break;
            }
            if(!Enabled) fore=Theme.Hex(0x637672);
            if(box) Theme.Box(g,new RectangleF(s,s,Width-2*s,Height-2*s),
                FaceType==Face.Badge?Height/2-s:7*s,fill,border,s);
            const TextFormatFlags flags=TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter |
                TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix;
            int tw=TextRenderer.MeasureText(g,Text,Font,Size.Empty,flags).Width;
            int x=(Width-tw)/2;
            var textArea=ClientRectangle;
            var mode=flags|TextFormatFlags.HorizontalCenter;
            if(FaceType==Face.Tick || FaceType==Face.Path) {
                x=FaceType==Face.Tick?1:(int)(13*s);
                if(FaceType==Face.Tick) {
                    var c=Selected?Theme.Pine:Theme.Hex(0x94A8A1);
                    Theme.Box(g,new RectangleF(x+s,(Height-icon)/2+s,icon-2*s,icon-2*s),3*s,Selected?c:Color.White,c,s);
                    if(Selected) Theme.Symbol(g,"check",x,(Height-icon)/2,icon,Color.White);
                    x+=icon+gap;
                } else if(Drop) Theme.Symbol(g,"down",Width-icon-10*s,(Height-icon)/2,icon,Theme.Sub);
                textArea.X=x;
                textArea.Width=Width-x-(Drop?icon+gap*2:gap);
                mode=flags | TextFormatFlags.Left | TextFormatFlags.PathEllipsis;
            } else if(FaceType==Face.Badge) {
                using(var b=new SolidBrush(fore)) g.FillEllipse(b,x-11*s,Height/2-3.5f*s,7*s,7*s);
                textArea.X=(int)(7*s);
                textArea.Width-=textArea.X;
            } else if(Symbol!=null) {
                x-=(icon+gap)/2;
                Theme.Symbol(g,Symbol,x,(Height-icon)/2,icon,fore);
                textArea.X=icon+gap;
                textArea.Width-=textArea.X;
            }
            TextRenderer.DrawText(g,Text,Font,textArea,fore,mode);
            if(Focused && ShowFocusCues) ControlPaint.DrawFocusRectangle(g,Rectangle.Inflate(ClientRectangle,-4,-4),fore,fill);
        }
    }
}
