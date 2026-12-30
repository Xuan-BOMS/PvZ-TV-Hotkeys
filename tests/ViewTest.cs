using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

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
            ShowPage(false);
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
            TestCalibration();
            cfg.Game=@"D:\Games\PvZ TV\Lawn.exe";
            cfg.Keypad=cfg.Zombie=false;
            foreach(float s in new[]{1f,1.25f,1.5f,1.75f,2f}) {
                ScaleView(s,new Size(2560,1440));
                Check(ClientSize==canvas.Size,"Initial window height");
                Controls.Remove(canvas);
                ShowPage(false);
                cfg.Zombie=armed=false;
                note=null;
                RefreshStatus();
                Check(state.Text=="未启用" && arm.Enabled && plant.Selected,"Initial state");
                Snapshot("settings");
                armed=true;
                RefreshStatus();
                Check(state.Text=="已启用" && arm.Text=="暂停快捷键","Active state");
                Snapshot("active");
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
