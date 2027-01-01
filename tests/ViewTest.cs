using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using System.Runtime.InteropServices;

namespace TVHotkeys {
    sealed partial class MainForm {
        static void Check(bool ok,string what) { if(!ok) throw new InvalidDataException(what); }
        void Inspect(Control group) {
            foreach(Control c in group.Controls) {
                if(!c.Visible) continue;
                Check(group.ClientRectangle.Contains(c.Bounds),"Bounds: "+c.Text);
                if(c is Label) {
                    var measured=TextRenderer.MeasureText(c.Text,c.Font,new Size(c.Width,999),TextFormatFlags.WordBreak|TextFormatFlags.NoPrefix);
                    Check(measured.Height<=c.Height,"Clipped: "+c.Text+" at "+unit);
                }
                var b=c as ActionButton;
                if(b!=null && b.FaceType!=Face.Path) {
                    int width=TextRenderer.MeasureText(b.Text,b.Font,Size.Empty,TextFormatFlags.NoPadding).Width;
                    if(b.Symbol!=null || b.FaceType==Face.Tick) width+=Px(25);
                    Check(width<=b.Width,"Button: "+b.Text);
                }
                Inspect(c);
            }
        }
        void Snapshot(string name) {
            canvas.CreateControl();
            canvas.PerformLayout();
            Inspect(canvas);
            using(var bmp=new Bitmap(canvas.Width,canvas.Height)) {
                canvas.DrawToBitmap(bmp,canvas.ClientRectangle);
                bmp.Save(Path.Combine("build",name+"-"+Px(100)+".png"),System.Drawing.Imaging.ImageFormat.Png);
            }
        }
        void TestF7() {
            var msg=Message.Create(Handle,0x100,(IntPtr)Keys.F7,IntPtr.Zero);
            cfg.Game=null;
            ShowPage(settings);
            RefreshStatus();
            Check(!armed && state.Text=="未启用" && plant.Selected,"F7 setup");
            Check(ProcessCmdKey(ref msg,Keys.F7) && cfg.Zombie && zombie.Selected && !plant.Selected,
                "F7 works without a game or hook");
            msg.LParam=(IntPtr)(1<<30);
            Check(ProcessCmdKey(ref msg,Keys.F7) && cfg.Zombie,"held F7 does not toggle twice");
            msg.LParam=IntPtr.Zero;
            Check(ProcessCmdKey(ref msg,Keys.F7) && !cfg.Zombie && plant.Selected,"F7 toggles back");
            Check(!ProcessCmdKey(ref msg,Keys.Control|Keys.F7) && !cfg.Zombie,"modified F7 is untouched");
            Console.WriteLine("Offline F7 and settings refresh passed");
        }
        [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr hwnd,int index);
        void TestSideTip() {
            var desktop=SystemInformation.VirtualScreen;
            var area=new Rectangle(desktop.Left-1600,desktop.Top,1280,720);
            foreach(bool zombieSide in new[]{false,true}) {
                sideTip.Flash(area,zombieSide);
                const int flags=0x08000000|0x80000|0x80|0x20;
                Check(sideTip.Visible && area.Contains(sideTip.Bounds),"Side tip placement");
                Check((GetWindowLong(sideTip.Handle,-20)&flags)==flags,"Side tip window styles");
                Check(Win.GetForegroundWindow()!=sideTip.Handle,"Side tip stole focus");
            }
            var elapsed=System.Diagnostics.Stopwatch.StartNew();
            while(sideTip.Visible && elapsed.ElapsedMilliseconds<2200) {
                Application.DoEvents();
                System.Threading.Thread.Sleep(10);
            }
            Check(!sideTip.Visible && elapsed.ElapsedMilliseconds>=1000,"Side tip auto hide");
            Console.WriteLine("Offscreen side tip, focus, click-through styles and timer passed");
        }
        void TestKeyEvents() {
            int hits=0;
            using(var input=new Keyboard(Interested,key=>{hits++;return key!=(int)Keys.Q;})) {
                int side=(int)Keys.F7;
                Check(input.Consume(side,0x100) && input.Consume(side,0x100) && hits==1,"Held switch key");
                Check(input.Consume(side,0x101) && !input.Consume(side,0x101),"Key up consumed once");
                Check(input.Consume(side,0x104) && input.Consume(side,0x105) && hits==2,"System key press");
                foreach(int digit in new[]{5,6,7,6,5,6,7}) {
                    int key=(int)Keys.D0+digit;
                    Check(input.Consume(key,0x100) && input.Consume(key,0x101),"Rapid last slots");
                }
                Check(hits==9,"All presses dispatched once");
                Check(input.Consume(side,0x100),"Key held when game loses focus");
                input.Detach();
                Check(input.Consume(side,0x100) && hits==11,"Key state cleared on focus loss");
                Check(!input.Consume((int)Keys.Q,0x100) && !input.Consume((int)Keys.Q,0x101),"Pass through unhandled key");
            }
            ShowPage(bindings);
            foreach(Keys key in new[]{Keys.F9,Keys.A,Keys.Space,Keys.Enter,Keys.Tab,Keys.Left,Keys.NumPad3}) {
                int action=Bindings.Side;
                var button=keyButtons[action];
                Controls.Remove(canvas);
                button.PerformClick();
                Controls.Add(canvas);
                Check(editing==action,"Button opened capture");
                var message=Message.Create(button.Handle,0x100,(IntPtr)key,IntPtr.Zero);
                Check(button.PreProcessMessage(ref message) && editing==-1 && cfg.ActionFor(key)==action,
                    "Key button capture: "+key);
                Check(!cfg.Zombie,"Recording should not run the assigned action");
            }
            Controls.Remove(canvas);
            resetKeys.PerformClick();
            Controls.Add(canvas);
            ShowPage(settings);
            Console.WriteLine("Held keys, quick presses and Windows Forms key capture passed");
        }
        void TestBindings() {
            var msg=Message.Create(Handle,0x100,IntPtr.Zero,IntPtr.Zero);
            keysTab.PerformClick();
            Check(keysTab.Selected && bindings.Visible,"Binding page");
            var side=Keys.Control|Keys.K;
            keyButtons[Bindings.Side].PerformClick();
            Check(editing==Bindings.Side,"Start capturing");
            Check(ProcessCmdKey(ref msg,Keys.ControlKey|Keys.Control) && editing==Bindings.Side,"Wait for non-modifier");
            Check(ProcessCmdKey(ref msg,side) && editing==-1 && !cfg.Zombie,"Capture does not switch side");
            Check(guideSide.Text=="Ctrl+K" && cfg.ActionFor(side)==Bindings.Side && cfg.ActionFor(Keys.F7)==-1,"Rebound switch key");
            Check(ProcessCmdKey(ref msg,side) && cfg.Zombie && zombie.Selected,"Custom side shortcut in helper");
            Check(!OnKey((int)Keys.K),"Not a game window");
            armed=ready=everEnabled=false;
            Check(AcceptsGameAction(cfg.ActionFor(side)) && !AcceptsGameAction(0),"Game menu before enabling");
            RunGameAction(cfg.ActionFor(side));
            Check(plant.Selected && !cfg.Zombie && tray.Text.Contains("植物"),"Side and tray synchronized");
            armed=everEnabled=true;
            Check(AcceptsGameAction(Bindings.Side) && !AcceptsGameAction(4),"Game menu with no HUD");
            RunGameAction(Bindings.Side);
            Check(cfg.Zombie && zombie.Selected,"Game menu switch");
            armed=false;
            Check(AcceptsGameAction(Bindings.Side) && AcceptsGameAction(Bindings.Pause) && !AcceptsGameAction(5),"Paused");
            ready=armed=true;
            Check(AcceptsGameAction(6),"Battle actions enabled");
            keyButtons[Bindings.Pause].PerformClick();
            Check(ProcessCmdKey(ref msg,Keys.F7) && cfg.ActionFor(Keys.F7)==Bindings.Pause,"Pause remap");
            keyButtons[0].PerformClick();
            Check(ProcessCmdKey(ref msg,Keys.D6) && cfg.ActionFor(Keys.D6)==0 && cfg.ActionFor(Keys.D1)==5,"Conflict swapped");
            keyButtons[5].PerformClick();
            Check(ProcessCmdKey(ref msg,Keys.Q) && cfg.ActionFor(Keys.Q)==5 && Interested((int)Keys.Q),"Custom sixth");
            Check(CalibrationText(5,true).Contains("再按 Q") && calibrationGuide.Text.Contains("按 Q"),"Calibration follows remap");
            keyButtons[0].PerformClick();
            keyButtons[0].PerformClick();
            Check(editing==-1 && cfg.ActionFor(Keys.D6)==0,"Cancel recording");
            keyButtons[Bindings.Side].PerformClick();
            Check(ProcessCmdKey(ref msg,Keys.Alt|Keys.F4) && editing==Bindings.Side,"Reserved shortcut refused");
            mainTab.PerformClick();
            Check(editing==-1 && cfg.ActionFor(side)==Bindings.Side,"Leaving cancels recording");
            keysTab.PerformClick();
            resetKeys.PerformClick();
            Check(cfg.ActionFor(Keys.F7)==Bindings.Side && cfg.ActionFor(Keys.F8)==Bindings.Pause && cfg.ActionFor(Keys.Q)<0,"Defaults restored");
            armed=ready=everEnabled=cfg.Zombie=false;
            ShowPage(settings);
            Console.WriteLine("Game menu, pause, custom shortcuts, swap, guide and reset passed");
        }
        void TestCalibration() {
            var size=new Size(1280,720);
            Layout six,seven;
            using(var b=Probe.Fixture(6,6)) Check(TVHotkeys.Layout.Detect(b,size,out six),"six slots");
            using(var b=Probe.Fixture(7,7)) Check(TVHotkeys.Layout.Detect(b,size,out seven),"seven slots");
            foreach(bool side in new[]{false,true}) {
                cfg.Zombie=side;
                foreach(var map in new[]{six,seven}) {
                    calibrating=1;
                    CaptureSlot(0,map,map.Slot(side,0),size);
                    Check(calibrating==2 && note.Contains("第 6"),"capture first slot");
                    CaptureSlot(5,map,map.Slot(side,4),size);
                    Check(calibrating==2 && note.Contains("再按 6"),"incorrect sixth point has retry hint");
                    CaptureSlot(5,map,map.Slot(side,5),size);
                    Check(calibrating==0 && note=="校准完成。" && cfg.Points(map.Count(side))!=null,
                        "capture sixth slot completes calibration");
                }
            }
            calibrating=1;
            CaptureSlot(0,six,six.Slot(true,0),size);
            CaptureSlot(5,seven,seven.Slot(true,5),size);
            Check(calibrating==1 && note.Contains("重新"),"layout change restarts calibration");
            CancelCalibration();
            Console.WriteLine("Two-step calibration and retry UI passed for both sides");
        }
        void TestViews() {
            tray.Visible=false;
            TestF7();
            TestSideTip();
            TestKeyEvents();
            Controls.Remove(canvas);
            TestBindings();
            Controls.Add(canvas);
            TestCalibration();
            cfg.Game=@"D:\Games\PvZ TV\Lawn.exe";
            cfg.Keypad=cfg.Zombie=false;
            foreach(float s in new[]{1f,1.25f,1.5f,1.75f,2f}) {
                ScaleView(s,new Size(2560,1440));
                Check(ClientSize==canvas.Size,"Initial window height");
                Controls.Remove(canvas);
                ShowPage(settings);
                cfg.Zombie=armed=false;
                note=null;
                RefreshStatus();
                Check(state.Text=="未启用" && arm.Enabled && plant.Selected,"Initial state");
                Snapshot("settings");
                armed=true;
                RefreshStatus();
                Check(state.Text=="已启用" && arm.Text=="暂停快捷键","Active state");
                Snapshot("active");
                keysTab.PerformClick();
                Snapshot("keys");
                keyButtons[Bindings.Side].PerformClick();
                Snapshot("capture");
                resetKeys.PerformClick();
                for(int i=0;i<Bindings.Count;i++)
                    cfg.Hotkeys[i]=(int)(Keys.Control|Keys.Shift|Keys.Alt)|(int)(i<8?Keys.NumPad0+i:Keys.Capital);
                EndCapture();
                Inspect(canvas);
                guideTab.PerformClick();
                Inspect(canvas);
                keysTab.PerformClick();
                resetKeys.PerformClick();
                guideTab.PerformClick();
                Check(help.Visible && !settings.Visible,"Help navigation");
                Snapshot("guide");
                mainTab.PerformClick();
                Check(!help.Visible && settings.Visible,"Settings navigation");
                cfg.Zombie=true;
                string original=cfg.Game;
                cfg.Game=@"D:\Games\Example edition for Windows\A very long directory with spaces\bin\Lawn.exe";
                note="鼠标移到本方第 6 张卡片中心，按 6。";
                RefreshStatus();
                Check(zombie.Selected && !plant.Selected,"Team selection");
                Snapshot("long");
                cfg.Game=original;
                Controls.Add(canvas);
                Console.WriteLine("Settings, help, active state, long paths and last rows at {0}% passed",Px(100));
            }
            ScaleView(2f,new Size(1280,720));
            Check(Height<=720 && AutoScroll,"Small work area fallback");
        }
        internal static int VerifyViews() {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            try { using(var form=new MainForm(new Settings(),()=>true)) form.TestViews();return 0; }
            catch(Exception ex) { Console.Error.WriteLine(ex);return 1; }
        }
    }
    static class ViewProbe {
        [STAThread] static int Main() {return MainForm.VerifyViews();}
    }
}
