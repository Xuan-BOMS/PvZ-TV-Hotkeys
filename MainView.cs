using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace TVHotkeys {
    sealed partial class MainForm {
        readonly Panel canvas=new Panel {BackColor=Color.White};
        readonly Panel settings=new Panel(), help=new Panel(), bindings=new Panel();
        readonly ActionButton keysTab=new ActionButton("键位",Face.Tab);
        readonly ActionButton[] keyButtons=new ActionButton[Bindings.Count];
        readonly ActionButton resetKeys=new ActionButton("恢复默认键位",Face.Default);
        readonly ActionButton guideSlots=new ActionButton("",Face.Key);
        readonly ActionButton guideSide=new ActionButton("",Face.Key);
        readonly ActionButton guidePause=new ActionButton("",Face.Key);
        readonly Label keyHint=new Label {TextAlign=ContentAlignment.MiddleLeft,ForeColor=Theme.Sub,UseMnemonic=false};
        readonly Label calibrationGuide=new Label {TextAlign=ContentAlignment.MiddleLeft,ForeColor=Theme.Sub,UseMnemonic=false};
        int editing=-1;
        readonly ActionButton mainTab=new ActionButton("设置",Face.Tab);
        readonly ActionButton guideTab=new ActionButton("使用说明",Face.Tab);
        readonly ActionButton state=new ActionButton("未启用",Face.Badge);
        readonly ActionButton path=new ActionButton("",Face.Path);
        readonly ActionButton find=new ActionButton("自动查找",Face.Link,"search");
        readonly ActionButton choose=new ActionButton("浏览",Face.Default,"folder");
        readonly ActionButton plant=new ActionButton("植物",Face.Choice,"plant");
        readonly ActionButton zombie=new ActionButton("僵尸",Face.Choice,"zombie");
        readonly ActionButton keypad=new ActionButton("启用数字小键盘",Face.Tick);
        readonly ActionButton calibrate=new ActionButton("卡槽校准",Face.Default,"locate");
        readonly ActionButton arm=new ActionButton("启用快捷键",Face.Primary,"play");
        readonly ToolTip tips=new ToolTip {AutoPopDelay=12000};
        readonly ContextMenuStrip pathsMenu=new ContextMenuStrip(), calibrateMenu=new ContextMenuStrip();
        readonly List<string> paths=new List<string>();
        readonly Label status=new Label {UseMnemonic=false,TextAlign=ContentAlignment.MiddleLeft,ForeColor=Theme.Pine};
        readonly Dictionary<Control,Rectangle> rects=new Dictionary<Control,Rectangle>();
        readonly Dictionary<Control,int> typography=new Dictionary<Control,int>();
        readonly Dictionary<int,Font> fonts=new Dictionary<int,Font>();
        float unit;
        const int PageWidth=524, PageHeight=434;

        void Add(Control parent,Control child,int x,int y,int width,int height,int type=0) {
            rects.Add(child,new Rectangle(x,y,width,height));
            if(type!=0) typography.Add(child,type);
            parent.Controls.Add(child);
        }
        void Caption(Control parent,string text,int x,int y,int width,int height,int type,Color color) {
            Add(parent,new Label {Text=text,ForeColor=color,TextAlign=ContentAlignment.MiddleLeft,
                UseMnemonic=false,BackColor=Color.White},x,y,width,height,type);
        }
        void Rule(Control parent,int y) {
            Add(parent,new Panel {BackColor=Theme.Edge},28,y,468,1);
        }
        void BuildView() {
            Text="PvZ TV Hotkeys";
            Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            BackColor=Color.White;
            AutoScaleMode=AutoScaleMode.None;
            AutoScroll=true;
            StartPosition=FormStartPosition.CenterScreen;
            MaximizeBox=false;
            FormBorderStyle=FormBorderStyle.FixedSingle;
            Controls.Add(canvas);
            canvas.Paint+=(s,e)=>Theme.Mark(e.Graphics,28*unit,22*unit,39*unit);
            Caption(canvas,"PvZ TV 快捷键",78,20,270,42,-21,Theme.Ink);
            Add(canvas,state,401,26,95,31,-13);
            Rule(canvas,112);
            Add(canvas,mainTab,28,73,48,40,-15);
            Add(canvas,keysTab,98,73,48,40,-15);
            Add(canvas,guideTab,168,73,76,40,-15);
            Add(canvas,settings,0,114,PageWidth,PageHeight-114);
            Add(canvas,help,0,114,PageWidth,PageHeight-114);
            Add(canvas,bindings,0,114,PageWidth,PageHeight-114);
            BuildBindings();
            Caption(settings,"游戏程序",28,16,180,32,-14,Theme.Ink);
            Add(settings,find,395,14,104,36,14);
            Add(settings,path,28,54,365,42,14);
            Add(settings,choose,401,54,95,42,14);
            Caption(settings,"对战阵营",28,111,180,32,-14,Theme.Ink);
            Add(settings,plant,28,149,229,44,-15);
            Add(settings,zombie,267,149,229,44,-15);
            Add(settings,keypad,28,202,180,34,14);
            Add(settings,status,211,197,285,45,13);
            Rule(settings,245);
            Add(settings,calibrate,28,262,152,42,14);
            Add(settings,arm,191,262,305,42,-15);
            Caption(help,"选好游戏程序和阵营，点击「启用快捷键」后切回对战。",28,13,472,34,15,Theme.Ink);
            KeyRow(57,guideSlots,"按位置选卡，鼠标左键放置。");
            KeyRow(100,guideSide,"切换阵营，游戏菜单中也可用。");
            KeyRow(143,guidePause,"在游戏中暂停或恢复选卡。");
            Rule(help,194);
            Caption(help,"选卡有偏移？",28,204,465,29,-14,Theme.Ink);
            Add(help,calibrationGuide,28,234,466,47,14);
            Caption(help,"最小化后可从托盘打开。关闭窗口会退出助手。",28,281,466,31,13,Theme.Sub);
            mainTab.Click+=(s,e)=>ShowPage(settings);
            guideTab.Click+=(s,e)=>ShowPage(help);
            path.Click+=(s,e)=>ChoosePath();
            find.Click+=(s,e)=>Scan();
            choose.Click+=(s,e)=>Browse();
            plant.Click+=(s,e)=>SelectSide(false);
            zombie.Click+=(s,e)=>SelectSide(true);
            arm.Click+=(s,e)=>Toggle();
            keypad.Click+=(s,e)=>{cfg.Keypad=!cfg.Keypad;Save();RefreshStatus();};
            calibrateMenu.Items.Add("开始校准",null,(s,e)=>StartCalibration());
            calibrateMenu.Items.Add("恢复本方默认位置",null,(s,e)=>{cfg.ResetPoints();Save();CancelCalibration();});
            calibrate.Click+=(s,e)=>{
                if(calibrating!=0) CancelCalibration();
                else calibrateMenu.Show(calibrate,new Point(0,calibrate.Height));
            };
            ShowPage(settings);
            using(var g=CreateGraphics()) ScaleView(g.DpiX/96f,Screen.FromControl(this).WorkingArea.Size);
        }
        void KeyRow(int y,ActionButton key,string text) {
            Add(help,key,28,y,182,33,-13);
            Caption(help,text,226,y,270,33,14,Theme.Ink);
        }
        internal void ScaleView(float scale,Size area) {
            SuspendLayout();
            canvas.SuspendLayout();
            unit=scale;
            var old=new List<Font>(fonts.Values);
            fonts.Clear();
            foreach(var item in rects) {
                var c=item.Key;
                var r=item.Value;
                c.SetBounds(Px(r.X),Px(r.Y),Px(r.Width),Px(r.Height));
                if(c is ActionButton) ((ActionButton)c).Unit=unit;
                int type;
                if(!typography.TryGetValue(c,out type)) continue;
                if(!fonts.ContainsKey(type)) fonts[type]=new Font("Microsoft YaHei UI",Math.Abs(type)*unit,
                    type<0?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel);
                c.Font=fonts[type];
            }
            FitKeys();
            canvas.Size=new Size(Px(PageWidth),Px(PageHeight));
            var frame=SizeFromClientSize(Size.Empty);
            int w=area.Width-frame.Width, h=area.Height-frame.Height;
            ClientSize=new Size(Math.Min(w,canvas.Width+(h<canvas.Height?SystemInformation.VerticalScrollBarWidth:0)),
                Math.Min(h,canvas.Height));
            canvas.ResumeLayout();
            ResumeLayout(true);
            foreach(var f in old) f.Dispose();
            canvas.Invalidate(true);
        }
        int Px(int logical) { return (int)Math.Round(logical*unit); }
        protected override void WndProc(ref Message m) {
            base.WndProc(ref m);
            if(m.Msg==0x02e0 && unit>0 && !exiting)
                ScaleView((m.WParam.ToInt64() & 65535)/96f,Screen.FromControl(this).WorkingArea.Size);
        }
        void ShowPage(Panel page) {
            EndCapture();
            settings.Visible=mainTab.Selected=page==settings;
            help.Visible=guideTab.Selected=page==help;
            bindings.Visible=keysTab.Selected=page==bindings;
            mainTab.Invalidate();
            guideTab.Invalidate();
            keysTab.Invalidate();
        }
        void BuildBindings() {
            keysTab.Click+=(s,e)=>ShowPage(bindings);
            for(int i=0;i<Bindings.Count;i++) {
                int action=i,x=28+160*(i%3),y=11+76*(i/3);
                Caption(bindings,Bindings.Title(i),x+2,y,144,28,-13,Theme.Ink);
                var button=new ActionButton("",Face.Choice);
                keyButtons[i]=button;
                Add(bindings,button,x,y+30,148,38,-14);
                button.Click+=(s,e)=> {
                    int next=editing==action?-1:action;
                    EndCapture();
                    if(next<0) return;
                    editing=next;
                    button.Selected=true;
                    button.Text="请按键…";
                    keyHint.Text="按下新键或组合键，再点一次取消。";
                };
            }
            Rule(bindings,245);
            Add(bindings,keyHint,28,257,305,52,13);
            Add(bindings,resetKeys,348,262,148,42,14);
            resetKeys.Click+=(s,e)=> {
                cfg.Hotkeys=Bindings.Defaults();
                Save();
                EndCapture();
                RefreshStatus();
                keyHint.Text=stored?"已恢复默认键位。":"无法保存，改动仅本次有效。";
            };
            Deactivate+=(s,e)=>{ if(editing>=0) EndCapture(); };
        }
        void FitKeys() {
            if(unit==0) return;
            foreach(var key in keyButtons) FitKey(key);
            FitKey(guidePause);
            FitKey(guideSide);
        }
        void FitKey(ActionButton button) {
            for(int type=typography[button];type<=-8;type++) {
                if(!fonts.ContainsKey(type))
                    fonts[type]=new Font("Microsoft YaHei UI",-type*unit,FontStyle.Bold,GraphicsUnit.Pixel);
                button.Font=fonts[type];
                int needed=TextRenderer.MeasureText(button.Text,button.Font,Size.Empty,TextFormatFlags.NoPadding).Width;
                if(needed<=button.Width-Px(12)) break;
            }
        }
        void EndCapture() {
            editing=-1;
            for(int i=0;i<keyButtons.Length;i++) {
                var button=keyButtons[i];
                button.Selected=false;
                button.Text=cfg.KeyName(i);
                button.AccessibleName=Bindings.Title(i)+" "+button.Text;
                button.Invalidate();
            }
            keyHint.Text="点击键位再按新键。重复键位会互换。";
            bool defaults=true;
            for(int i=0;i<7;i++) defaults &= cfg.Hotkeys[i]==(int)Keys.D1+i;
            guideSlots.Text=defaults?"1 – 7":"见「键位」";
            guideSide.Text=cfg.KeyName(Bindings.Side);
            guidePause.Text=cfg.KeyName(Bindings.Pause);
            FitKeys();
            calibrationGuide.Text="开始校准后，移到第一张卡中心按 "+cfg.KeyName(0)+"。\r\n再移到第六张卡中心按 "+cfg.KeyName(5)+"。";
            if(calibrating>0) {
                note=CalibrationText(calibrating==1?0:5,false);
                RefreshStatus();
            }
        }
        void CaptureBinding(Keys data) {
            if(!Bindings.Allowed(data)) {
                keyHint.Text="请按普通键，可搭配 Ctrl、Alt 或 Shift。";
                return;
            }
            int index=editing,other=Array.IndexOf(cfg.Hotkeys,(int)data);
            bool swap=other>=0 && other!=index;
            if(swap) cfg.Hotkeys[other]=cfg.Hotkeys[index];
            cfg.Hotkeys[index]=(int)data;
            Save();
            EndCapture();
            keyHint.Text=!stored?"无法保存，改动仅本次有效。":
                swap?"已互换「"+Bindings.Title(index)+"」和「"+Bindings.Title(other)+"」。":
                "已保存「"+Bindings.Title(index)+"」的键位。";
            RefreshStatus();
        }
        void ChoosePath() {
            if(paths.Count<2) {Browse();return;}
            pathsMenu.Items.Clear();
            foreach(var item in paths) {
                var selected=item;
                var option=new ToolStripMenuItem(item.Replace("&","&&")) {Checked=Games.Same(item,cfg.Game)};
                option.Click+=(s,e)=>Pick(selected);
                pathsMenu.Items.Add(option);
            }
            pathsMenu.Show(path,new Point(0,path.Height));
        }
        void SelectSide(bool second) {
            if(cfg.Zombie==second) return;
            cfg.Zombie=second;
            Save();
            CancelCalibration();
        }
        void CancelCalibration() {calibrating=0;note=null;RefreshStatus();}
        void RefreshStatus() {
            if(exiting) return;
            arm.Enabled=calibrate.Enabled=!loading && cfg.Game!=null;
            find.Enabled=choose.Enabled=path.Enabled=!loading;
            find.Text=loading?"查找中…":"自动查找";
            state.Selected=armed;
            state.Text=armed?"已启用":everEnabled?"已暂停":"未启用";
            arm.Symbol=armed?"pause":"play";
            arm.Text=armed?"暂停快捷键":"启用快捷键";
            plant.Selected=!cfg.Zombie;
            zombie.Selected=cfg.Zombie;
            keypad.Selected=cfg.Keypad;
            keypad.AccessibleDescription=cfg.Keypad?"已勾选":"未勾选";
            path.Drop=paths.Count>1;
            path.Text=cfg.Game??(loading?"正在查找 Lawn.exe…":path.Drop?"选择游戏程序":"请选择 Lawn.exe");
            tips.SetToolTip(path,cfg.Game);
            calibrate.Text=calibrating>0?"取消校准":"卡槽校准";
            status.Text=!stored?"设置仅本次有效，无法保存。":note??"";
            status.Visible=status.Text.Length>0;
            tray.Text="PvZ TV Hotkeys · "+(cfg.Zombie?"僵尸":"植物")+" · "+state.Text;
            foreach(var b in new[]{plant,zombie,keypad,arm,state,path}) b.Invalidate();
        }
        void DisposeView() {
            pathsMenu.Dispose();
            calibrateMenu.Dispose();
            tips.Dispose();
            foreach(var f in fonts.Values) f.Dispose();
        }
    }

    sealed class SideTip : Form {
        readonly Timer dismiss=new Timer {Interval=1100};
        bool zombie;
        internal SideTip() {
            FormBorderStyle=FormBorderStyle.None;
            StartPosition=FormStartPosition.Manual;
            AutoScaleMode=AutoScaleMode.None;
            ShowInTaskbar=false;
            TopMost=true;
            DoubleBuffered=true;
            Opacity=.94;
            dismiss.Tick+=(s,e)=>{ dismiss.Stop();Hide(); };
        }
        protected override bool ShowWithoutActivation { get { return true; } }
        protected override CreateParams CreateParams {
            get {
                var cp=base.CreateParams;
                cp.ExStyle|=0x08000000|0x80000|0x80|0x20; // No activation, layered, tool window, click-through.
                return cp;
            }
        }
        internal void Flash(Rectangle game,bool second) {
            zombie=second;
            int h=Math.Max(34,Math.Min(76,game.Height/17));
            Bounds=new Rectangle(game.Left+game.Width/2-2*h,game.Bottom-2*h,4*h,h);
            Invalidate();
            if(!Visible) Show();
            dismiss.Stop();
            dismiss.Start();
        }
        protected override void OnPaint(PaintEventArgs e) {
            var g=e.Graphics;
            g.Clear(zombie?Theme.Violet:Theme.Pine);
            g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            Theme.Symbol(g,zombie?"zombie":"plant",Height*.43f,Height*.25f,Height*.5f,Color.White);
            using(var f=new Font("Microsoft YaHei UI",Height*.36f,FontStyle.Bold,GraphicsUnit.Pixel))
                TextRenderer.DrawText(g,zombie?"僵尸阵营":"植物阵营",f,new Rectangle(Height,0,Width-Height,Height),
                    Color.White,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter);
        }
        protected override void Dispose(bool disposing) {
            if(disposing) dismiss.Dispose();
            base.Dispose(disposing);
        }
    }
}
