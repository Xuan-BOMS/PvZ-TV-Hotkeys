using System;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace TVHotkeys {
    static class Program {
        [STAThread] static void Main() {
            bool fresh;
            using (var guard = new Mutex(true,@"Local\PvZTVHotkeys.Desktop",out fresh)) {
                if(!fresh) {
                    MessageBox.Show("快捷键助手已运行。双击系统托盘里的图标打开设置。","PvZ TV Hotkeys");
                    return;
                }
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                using(var form=new MainForm()) Application.Run(form);
            }
        }
    }

    sealed partial class MainForm : Form {
        readonly Settings cfg;
        readonly Func<bool> saveSettings;
        readonly NotifyIcon tray;
        readonly System.Windows.Forms.Timer timer=new System.Windows.Forms.Timer { Interval=125 };
        readonly Keyboard keyboard;
        bool armed, everEnabled, loading, exiting, ready;
        readonly SideTip sideTip=new SideTip();
        int pid, otherPid, calibrating, firstCount;
        Point first;
        Size firstSize;
        IntPtr gameWindow, firstWindow;
        long lastCheck;
        string note;
        bool stored=true;

        internal MainForm(Settings settings=null,Func<bool> persist=null) {
            cfg=settings??Settings.Load();
            saveSettings=persist??cfg.Save;
            BuildView();
            keyboard=new Keyboard(Interested,OnKey);
            tray=new NotifyIcon { Icon=Icon,Text=Text,Visible=true };
            var menu=new ContextMenuStrip();
            menu.Items.Add("打开设置",null,(s,e)=>Open());
            menu.Items.Add("启用或暂停",null,(s,e)=>Toggle());
            menu.Items.Add("退出",null,(s,e)=>Close());
            tray.ContextMenuStrip=menu;
            tray.DoubleClick+=(s,e)=>Open();
            Resize+=(s,e)=>{if(WindowState==FormWindowState.Minimized) Hide();};
            timer.Tick+=(s,e)=>Sample();
            Shown+=(s,e)=>Scan();
            RefreshStatus();
        }
        protected override void Dispose(bool disposing) {
            if(disposing && !exiting) {
                exiting=true;
                timer.Dispose();
                sideTip.Dispose();
                keyboard.Dispose();
                tray.ContextMenuStrip.Dispose();
                tray.Dispose();
                DisposeView();
            }
            base.Dispose(disposing);
        }
        void Open() { ShowPage(settings);Show();WindowState=FormWindowState.Normal;Activate(); }
        void Save() { stored=saveSettings(); }
        async void Scan() {
            if(loading || exiting) return;
            loading=true;
            RefreshStatus();
            try {
                var selected=cfg.Game;
                var results=await Task.Run(()=>Games.Find(selected));
                if(exiting) return;
                paths.Clear();
                paths.AddRange(results);
                string next=paths.Find(x=>Games.Same(x,selected));
                if(next==null && paths.Count==1) next=paths[0];
                if(!Games.Same(cfg.Game,next)) Pick(next);
                if(calibrating==0) note=null;
            } catch(Exception) { note="查找失败，请浏览选择 Lawn.exe。"; }
            finally {
                loading=false;
                if(!exiting) {
                    if(cfg.Game!=null) { timer.Start();Sample(); }
                    RefreshStatus();
                }
            }
        }
        void Browse() {
            using(var dlg=new OpenFileDialog { Filter="游戏主程序 (Lawn.exe)|Lawn.exe",CheckFileExists=true }) {
                if(dlg.ShowDialog(this)!=DialogResult.OK) return;
                if(!Games.Valid(dlg.FileName)) {
                    MessageBox.Show(this,"游戏文件不完整或版本不兼容，请重新选择。","无法使用该程序",MessageBoxButtons.OK,MessageBoxIcon.Warning);
                    return;
                }
                if(!paths.Exists(x=>Games.Same(x,dlg.FileName))) paths.Add(dlg.FileName);
                Pick(dlg.FileName);
            }
        }
        void Pick(string file) {
            cfg.Game=file;
            if(file==null) { armed=false;timer.Stop(); }
            else timer.Start();
            keyboard.Detach();
            pid=otherPid=0;gameWindow=IntPtr.Zero;ready=false;
            Save();
            CancelCalibration();
        }
        void Toggle() {
            if(exiting || loading) return;
            if(string.IsNullOrEmpty(cfg.Game)) { Open();return; }
            if(armed) {
                armed=false;calibrating=0;ready=false;
                note=null;
            } else {
                armed=everEnabled=true;note=null;timer.Start();Sample();
            }
            RefreshStatus();
        }
        bool Active() {
            return gameWindow!=IntPtr.Zero && gameWindow==Win.GetForegroundWindow() &&
                Stopwatch.GetTimestamp()-lastCheck <= Stopwatch.Frequency/3;
        }
        void Sample() {
            if(exiting || loading || string.IsNullOrEmpty(cfg.Game)) {
                ready=false;
                return;
            }
            var foreground=Win.GetForegroundWindow();
            int owner;
            Win.GetWindowThreadProcessId(foreground,out owner);
            if(owner!=pid || foreground!=gameWindow) {
                if(gameWindow!=IntPtr.Zero) {
                    keyboard.Detach();
                    sideTip.Hide();
                    ready=false;pid=0;gameWindow=IntPtr.Zero;
                }
                if(owner<=0 || (owner==otherPid && Stopwatch.GetTimestamp()-lastCheck<Stopwatch.Frequency)) return;
                otherPid=owner;
                lastCheck=Stopwatch.GetTimestamp();
                try {
                    using(var p=Process.GetProcessById(owner)) {
                        if(!Games.Same(p.ProcessName,"Lawn") || !Games.Same(Games.ProcessFile(p),cfg.Game) || !Games.Valid(cfg.Game)) return;
                    }
                    if(Win.GetForegroundWindow()!=foreground) { otherPid=0;return; }
                    if(!keyboard.Attach()) {
                        armed=false;calibrating=0;
                        note="键盘监听失败，请重开助手。";RefreshStatus();return;
                    }
                    otherPid=0;
                    pid=owner;
                    gameWindow=foreground;
                } catch(Exception) { return; }
            }
            ready=false;
            if(armed) try {
                Rectangle bounds;
                Layout layout;
                ready=Win.Bounds(gameWindow,out bounds) && Win.ReadHud(bounds,out layout);
            } catch(Exception) { ready=false; }
            lastCheck=Stopwatch.GetTimestamp();
        }

        protected override bool ProcessCmdKey(ref Message msg,Keys keyData) {
            if(Win.WindowsKey()) return base.ProcessCmdKey(ref msg,keyData);
            bool repeat=(msg.LParam.ToInt64() & (1L<<30))!=0;
            if(editing>=0) {
                if(!repeat) CaptureBinding(keyData);
                return true;
            }
            if((int)keyData==cfg.Hotkeys[Bindings.Side]) {
                if(!repeat) SelectSide(!cfg.Zombie);
                return true;
            }
            return base.ProcessCmdKey(ref msg,keyData);
        }
        bool Interested(int key) {
            if(cfg.Keypad && key>=(int)Keys.NumPad1 && key<=(int)Keys.NumPad7) return true;
            foreach(int binding in cfg.Hotkeys) if((binding & 255)==key) return true;
            return false;
        }
        bool OnKey(int key) {
            if(loading || exiting || !Active() || Win.WindowsKey()) return false;
            int action=cfg.ActionFor((Keys)key|Win.Modifiers());
            if(action<0 || (action<Bindings.Side && Win.Busy())) return false;
            return RouteGameKey(action);
        }
        bool RouteGameKey(int action) {
            if(!AcceptsGameAction(action)) return false;
            if(action<Bindings.Side && calibrating>0 && action!=(calibrating==1?0:5)) return true;
            var target=gameWindow;
            BeginInvoke(new Action(()=>{
                if(!exiting && !loading && gameWindow==target && Active()) RunGameAction(action);
            }));
            return true;
        }
        bool AcceptsGameAction(int action) {
            if(action==Bindings.Side) return true;
            if(action==Bindings.Pause) return everEnabled;
            return action>=0 && action<Bindings.Side && armed && (ready || calibrating>0);
        }
        void RunGameAction(int action) {
            if(action==Bindings.Side) {
                SelectSide(!cfg.Zombie);
                Rectangle area;
                if(Win.Bounds(gameWindow,out area)) sideTip.Flash(area,cfg.Zombie);
            } else if(action==Bindings.Pause) Toggle();
            else HandleSlot(action);
        }
        void HandleSlot(int digit) {
            if(!armed || !Active()) return;
            try {
                Rectangle live;
                Layout map;
                if(!Win.Bounds(gameWindow,out live) || !Win.ReadHud(live,out map,cfg.Zombie)) {
                    if(calibrating>0) CalibrationHint("未识别到本方卡栏，请回到对战画面后重试。");
                    return;
                }
                if(calibrating>0) {
                    var p=Cursor.Position;
                    p.Offset(-live.Left,-live.Top);
                    CaptureSlot(digit,map,p,live.Size);
                    return;
                }
                if(digit>=map.Count(cfg.Zombie)) return;
                if(Win.Select(gameWindow,pid,live,map.Target(digit,cfg,live.Size))) {
                    if(note==null) return;
                    note=null;
                } else note="选卡失败，请检查鼠标位置和窗口权限。";
            } catch(Exception) { note="本次没有选卡。无法读取当前窗口。"; }
            RefreshStatus();
        }
        void StartCalibration() {
            if(!armed) Toggle();
            if(!armed) return;
            calibrating=1;
            note=CalibrationText(0,false);
            RefreshStatus();
        }
        string CalibrationText(int digit,bool retry) {
            return "移到本方第 "+(digit+1)+" 张卡中心，"+(retry?"再按 ":"按 ")+cfg.KeyName(digit)+"。";
        }
        void CalibrationHint(string message) {
            note=message;
            if(tray.Visible) tray.ShowBalloonTip(2800,"PvZ TV 快捷键",message,ToolTipIcon.Info);
            RefreshStatus();
        }
        void CaptureSlot(int digit,Layout map,Point p,Size size) {
            if(calibrating==0 || digit!=(calibrating==1?0:5)) return;
            int count=map.Count(cfg.Zombie);
            if(calibrating==2 && (firstWindow!=gameWindow || firstSize!=size || firstCount!=count)) {
                calibrating=1;
                CalibrationHint("卡栏或窗口有变化，请重新从第 1 张卡开始。");
                return;
            }
            if(!map.NearSlot(cfg.Zombie,digit,p)) {
                CalibrationHint(CalibrationText(digit,true));
                return;
            }
            if(calibrating==1) {
                first=p;firstSize=size;firstWindow=gameWindow;firstCount=count;calibrating=2;
                CalibrationHint(CalibrationText(5,false));
                return;
            }
            int[] points={size.Width,size.Height,first.X,first.Y,p.X,p.Y};
            if(!map.Calibrated(points,cfg.Zombie,size)) {
                calibrating=1;
                CalibrationHint("两次落点偏差较大，请从第 1 张卡重新校准。");
                return;
            }
            cfg.SetPoints(count,points);
            Save();
            calibrating=0;
            CalibrationHint(stored?"校准完成。":"校准仅本次有效，设置无法保存。");
        }
    }

    sealed class Keyboard : IDisposable {
        delegate IntPtr Hook(int code,IntPtr wp,IntPtr lp);
        [DllImport("user32.dll",SetLastError=true)] static extern IntPtr SetWindowsHookEx(int id,Hook callback,IntPtr module,uint threadId);
        [DllImport("user32.dll")] static extern IntPtr CallNextHookEx(IntPtr h,int code,IntPtr wp,IntPtr lp);
        [DllImport("user32.dll")] static extern bool UnhookWindowsHookEx(IntPtr h);
        [DllImport("kernel32.dll",CharSet=CharSet.Unicode)] static extern IntPtr GetModuleHandle(string name);
        readonly Func<int,bool> interested,onKey;
        readonly Hook callback;
        readonly bool[] down=new bool[256], eaten=new bool[256];
        IntPtr hook;
        internal Keyboard(Func<int,bool> filter,Func<int,bool> handler) {
            interested=filter;onKey=handler;callback=OnEvent;
        }
        internal bool Attach() {
            if(hook==IntPtr.Zero) hook=SetWindowsHookEx(13,callback,GetModuleHandle(null),0);
            return hook!=IntPtr.Zero;
        }
        IntPtr OnEvent(int code,IntPtr wp,IntPtr lp) {
            if(code==0 && (Marshal.ReadInt32(lp,8)&0x10)==0) {
                int k=Marshal.ReadInt32(lp), message=wp.ToInt32();
                if(k>=0 && k<down.Length && (down[k] || interested(k)) && Consume(k,message)) return (IntPtr)1;
            }
            return CallNextHookEx(hook,code,wp,lp);
        }
        internal bool Consume(int k,int message) {
            if(message==0x101 || message==0x105) {
                bool handled=eaten[k];
                down[k]=eaten[k]=false;
                return handled;
            }
            if(message!=0x100 && message!=0x104) return false;
            if(!down[k]) {
                down[k]=true;
                eaten[k]=onKey(k);
            }
            return eaten[k];
        }
        internal void Detach() {
            if(hook!=IntPtr.Zero) { UnhookWindowsHookEx(hook);hook=IntPtr.Zero; }
            Array.Clear(down,0,down.Length);
            Array.Clear(eaten,0,eaten.Length);
        }
        public void Dispose() { Detach(); }
    }
}
