using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace TVHotkeys {
    sealed partial class MainForm {
        readonly Panel canvas=new Panel {BackColor=Color.White};
        readonly Panel settings=new Panel(), help=new Panel();
        readonly ActionButton mainTab=new ActionButton("设置",Face.Tab);
        readonly ActionButton guideTab=new ActionButton("使用说明",Face.Tab);
        readonly ActionButton state=new ActionButton("未启用",Face.Badge);
        readonly ActionButton path=new ActionButton("",Face.Path);
        readonly ActionButton find=new ActionButton("自动查找",Face.Link,"search");
        readonly ActionButton choose=new ActionButton("浏览",Face.Default,"folder");
        readonly ActionButton plant=new ActionButton("P1  植物",Face.Choice,"plant");
        readonly ActionButton zombie=new ActionButton("P2  僵尸",Face.Choice,"zombie");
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
            Add(canvas,guideTab,98,73,76,40,-15);
            Add(canvas,settings,0,114,PageWidth,PageHeight-114);
            Add(canvas,help,0,114,PageWidth,PageHeight-114);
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
            KeyRow(57,"1 – 6","从左到右选择本方卡片，鼠标左键放置。");
            KeyRow(100,"F7","切换植物和僵尸阵营。");
            KeyRow(143,"F8","暂停或恢复快捷键。");
            Rule(help,194);
            Caption(help,"选卡有偏移？",28,204,465,29,-14,Theme.Ink);
            Caption(help,"在「卡槽校准」中选择「开始校准」。\r\n鼠标移到第一张卡中心按 1，再移到第六张卡中心按 6。",28,234,466,47,14,Theme.Sub);
            Caption(help,"最小化后可从托盘打开。关闭窗口会退出助手。",28,281,466,31,13,Theme.Sub);
            mainTab.Click+=(s,e)=>ShowPage(false);
            guideTab.Click+=(s,e)=>ShowPage(true);
            path.Click+=(s,e)=>ChoosePath();
            find.Click+=(s,e)=>Scan();
            choose.Click+=(s,e)=>Browse();
            plant.Click+=(s,e)=>SelectSide(false);
            zombie.Click+=(s,e)=>SelectSide(true);
            arm.Click+=(s,e)=>Toggle();
            keypad.Click+=(s,e)=>{cfg.Keypad=!cfg.Keypad;Save();RefreshStatus();};
            calibrateMenu.Items.Add("开始校准",null,(s,e)=>StartCalibration());
            calibrateMenu.Items.Add("恢复本方默认位置",null,(s,e)=>{cfg.Points=null;Save();CancelCalibration();});
            calibrate.Click+=(s,e)=>{
                if(calibrating!=0) CancelCalibration();
                else calibrateMenu.Show(calibrate,new Point(0,calibrate.Height));
            };
            ShowPage(false);
            using(var g=CreateGraphics()) ScaleView(g.DpiX/96f,Screen.FromControl(this).WorkingArea.Size);
        }
        void KeyRow(int y,string key,string text) {
            Add(help,new ActionButton(key,Face.Key),28,y,72,33,-14);
            Caption(help,text,115,y,382,33,14,Theme.Ink);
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
        void ShowPage(bool guide) {
            settings.Visible=mainTab.Selected=!guide;
            help.Visible=guideTab.Selected=guide;
            mainTab.Invalidate();
            guideTab.Invalidate();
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
            state.Text=armed?"已启用":keyboard.Attached?"已暂停":"未启用";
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
            tray.Text="PvZ TV Hotkeys · "+(armed?(cfg.Zombie?"P2 僵尸":"P1 植物"):state.Text);
            foreach(var b in new[]{plant,zombie,keypad,arm,state,path}) b.Invalidate();
        }
        void DisposeView() {
            pathsMenu.Dispose();
            calibrateMenu.Dispose();
            tips.Dispose();
            foreach(var f in fonts.Values) f.Dispose();
        }
    }
}
