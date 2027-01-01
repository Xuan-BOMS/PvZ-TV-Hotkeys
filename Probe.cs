using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.Serialization.Json;
using System.Text;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using TVHotkeys;
class Probe {
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode)] static extern IntPtr LoadLibraryEx(string file,IntPtr reserved,uint flags);
    [DllImport("SDL3.dll")] static extern byte SDL_Init(uint flags);
    [DllImport("SDL3.dll")] static extern IntPtr SDL_CreateWindow(string title,int width,int height,ulong flags);
    [DllImport("SDL3.dll")] static extern uint SDL_GetWindowProperties(IntPtr window);
    [DllImport("SDL3.dll")] static extern IntPtr SDL_GetPointerProperty(uint id,string name,IntPtr def);
    [DllImport("SDL3.dll")] static extern byte SDL_PollEvent(IntPtr buffer);
    [DllImport("SDL3.dll")] static extern void SDL_Quit();
    static void Check(bool ok,string msg){if(!ok)throw new Exception(msg);}
    static readonly Size Native=new Size(1280,720);
    static readonly int[] Widths={600,640,800,960,1280,1366,1600,1920,2560,3840};
    static int First(bool zombie,int count) {return count==6?(zombie?688:304):(zombie?683:298);}
    static int Step(int count) {return count==6?59:51;}
    internal static Bitmap Fixture(int plants,int zombies) {
        var b=new Bitmap(1280,146);
        using(var g=Graphics.FromImage(b)) {
            g.Clear(Color.Black);
            using(var brown=new SolidBrush(Color.FromArgb(160,90,60))) g.FillRectangle(brown,196,59,444,85);
            using(var purple=new SolidBrush(Color.FromArgb(108,106,147))) g.FillRectangle(purple,651,59,443,85);
            for(int side=0;side<2;side++) {
                bool zombie=side==1;
                int count=zombie?zombies:plants;
                using(var seam=new SolidBrush(zombie?Color.FromArgb(68,69,104):Color.FromArgb(110,50,19))) {
                    int start=zombie?655:274;
                    g.FillRectangle(seam,start,67,357,70);
                }
                for(int i=0;i<count;i++) {
                    int step=Step(count),x=First(zombie,count)+i*step;
                    const int width=50;
                    g.FillRectangle(Brushes.DarkSlateGray,x-width/2,68,width,68);
                    g.FillRectangle(zombie?Brushes.MediumSlateBlue:Brushes.OliveDrab,x-width/2+3,72,width-6,60);
                    if(i%2==1) g.FillEllipse(Brushes.DarkOliveGreen,x-13,78,26,39);
                }
            }
        }
        return b;
    }
    static Layout Verified(Bitmap b,Size size,int plants,int zombies,Point origin,Size imageSize) {
        Layout layout;
        Check(Layout.Detect(b,size,out layout),"HUD detection "+size);
        for(int side=0;side<2;side++) {
            bool zombie=side==1;
            int count=zombie?zombies:plants;
            Check(layout.Count(zombie)==count,"HUD count "+size+" side "+side);
            for(int i=0;i<count;i++) {
                int x=origin.X+(int)Math.Round((First(zombie,count)+i*Step(count))*imageSize.Width/1280.0);
                int y=origin.Y+(int)Math.Round(102*imageSize.Height/720.0);
                var slot=layout.Slot(zombie,i);
                Check(Math.Abs(slot.X-x)<=1 && Math.Abs(slot.Y-y)<=1,"slot mapping "+size+" side "+side+" index "+i);
            }
        }
        return layout;
    }
    static void VerifyScales(Bitmap sample,int plants,int zombies) {
        foreach(int w in Widths) {
            var size=new Size(w,(int)Math.Round(w*9.0/16));
            using(var b=new Bitmap(sample,w,(int)Math.Ceiling(146*w/1280.0)))
                Verified(b,size,plants,zombies,Point.Empty,size);
        }
        foreach(var size in new[]{new Size(1280,800),new Size(1600,720),new Size(1200,720)}) {
            int w=Math.Min(size.Width,(int)Math.Round(size.Height*1280.0/720));
            int h=(int)Math.Round(w*720.0/1280);
            var origin=new Point((size.Width-w)/2,(size.Height-h)/2);
            var imageSize=new Size(w,h);
            using(var b=new Bitmap(size.Width,origin.Y+(int)Math.Ceiling(146*w/1280.0)+2))
            using(var g=Graphics.FromImage(b)) {
                g.Clear(Color.Black);
                g.InterpolationMode=InterpolationMode.HighQualityBilinear;
                g.DrawImage(sample,origin.X,origin.Y,w,(int)Math.Ceiling(146*w/1280.0));
                Verified(b,size,plants,zombies,origin,imageSize);
            }
        }
    }
    static void ProbeCalibration(Layout a,Layout b) {
        var cfg=new Settings();
        for(int side=0;side<2;side++) {
            cfg.Zombie=side==1;
            foreach(var m in new[]{a,b}) {
                int count=m.Count(cfg.Zombie);
                var first=m.Slot(cfg.Zombie,0);
                var sixth=m.Slot(cfg.Zombie,5);
                var points=new[]{1280,720,first.X+2,first.Y+3,sixth.X+4,sixth.Y+3};
                Check(m.Calibrated(points,cfg.Zombie,Native),"correct endpoints");
                Check(!m.NearSlot(cfg.Zombie,5,m.Slot(cfg.Zombie,4)),"wrong card rejected");
                Check(!m.Calibrated(points,cfg.Zombie,new Size(1280,800)),"calibration resized");
                var other=count==6?b:a;
                Check(!other.Calibrated(points,cfg.Zombie,Native),"wrong slot layout rejected");
                Check(m.Target(5,cfg,Native)==sixth,"no calibration borrowed between sides or layouts");
                cfg.SetPoints(count,points);
                Check(m.Target(5,cfg,Native)==new Point(sixth.X+4,sixth.Y+3),"calibrated sixth card");
                if(count==7) Check(m.Target(6,cfg,Native).X==m.Slot(cfg.Zombie,6).X+4,"calibrated seventh card");
                var bad=points.ToArray();
                bad[2]-=19;bad[4]+=14;
                if(count==7) Check(!m.Calibrated(bad,cfg.Zombie,Native),"unsafe seventh card extrapolation rejected");
            }
        }
        var json=new DataContractJsonSerializer(typeof(Settings));
        using(var stream=new MemoryStream()) {
            json.WriteObject(stream,cfg);
            stream.Position=0;
            var copy=(Settings)json.ReadObject(stream);
            Check(copy.PlantSix!=null && copy.PlantSeven!=null && copy.ZombieSix!=null && copy.ZombieSeven!=null,"calibration persistence");
            copy.ResetPoints();
            Check(copy.PlantSix!=null && copy.PlantSeven!=null && copy.ZombieSix==null && copy.ZombieSeven==null,"reset selected side only");
        }
        using(var stream=new MemoryStream(Encoding.UTF8.GetBytes("{\"Game\":\"Lawn.exe\",\"Zombie\":true,\"Keypad\":true,\"ZombiePoints\":[1280,720,686,102,981,102]}"))) {
            var old=(Settings)json.ReadObject(stream);
            Check(old.Game=="Lawn.exe" && old.Zombie && old.Keypad && old.Points(6)==null && old.Points(7)==null,"old calibration ignored, settings kept");
        }
    }
    static void ProbeBindings() {
        var cfg=new Settings();
        Check(cfg.ActionFor(Keys.F7)==Bindings.Side && cfg.ActionFor(Keys.F8)==Bindings.Pause,"default game shortcuts");
        Check(cfg.ActionFor(Keys.NumPad6)<0 && cfg.ActionFor(Keys.Control|Keys.D6)<0,"unbound key");
        cfg.Keypad=true;
        Check(cfg.ActionFor(Keys.NumPad7)==6,"numpad alias");
        cfg.Hotkeys[Bindings.Pause]=(int)Keys.NumPad7;
        cfg.Hotkeys[Bindings.Side]=(int)(Keys.Alt|Keys.S);
        cfg.Hotkeys[6]=(int)(Keys.Control|Keys.Shift|Keys.J);
        Check(cfg.ActionFor(Keys.NumPad7)==Bindings.Pause && cfg.ActionFor(Keys.D7)<0,"explicit binding wins");
        Check(cfg.ActionFor(Keys.S)<0 && cfg.ActionFor(Keys.Alt|Keys.S)==Bindings.Side,"exact modifiers");
        Check(!Bindings.Allowed(Keys.ControlKey) && !Bindings.Allowed(Keys.Alt|Keys.Tab) &&
            Bindings.Allowed(Keys.Space) && Bindings.Allowed(Keys.OemPeriod) && Bindings.Allowed(Keys.F12),"valid combinations");
        var json=new DataContractJsonSerializer(typeof(Settings));
        using(var stream=new MemoryStream()) {
            json.WriteObject(stream,cfg);
            stream.Position=0;
            var copy=(Settings)json.ReadObject(stream);
            Check(copy.Hotkeys.SequenceEqual(cfg.Hotkeys) && copy.ActionFor(Keys.Control|Keys.Shift|Keys.J)==6,"keybinding persistence");
        }
        foreach(string data in new[]{"{}","{\"Hotkeys\":null}","{\"Hotkeys\":[2]}","{\"Hotkeys\":[65,65,67,68,69,70,71,72,73]}"}){
            using(var stream=new MemoryStream(Encoding.UTF8.GetBytes(data))) {
                var copy=(Settings)json.ReadObject(stream);
                Check(copy.Hotkeys.SequenceEqual(Bindings.Defaults()),"old or invalid settings use defaults");
            }
        }
        Console.WriteLine("Shortcut routing, numpad aliases and settings migration passed");
    }
    static void ProbeCoveredSlots(Bitmap source,int count) {
        for(int i=4;i<count;i++) using(var sample=(Bitmap)source.Clone()) {
            int x=First(true,count)+Step(count)*i;
            using(var g=Graphics.FromImage(sample)) {
                g.FillRectangle(Brushes.Black,x-36,55,72,91);
                g.DrawRectangle(Pens.Cyan,x-33,58,66,85);
            }
            foreach(int w in new[]{640,960,1280,1920}) {
                var size=new Size(w,(int)Math.Round(w*9.0/16));
                using(var b=new Bitmap(sample,w,(int)Math.Ceiling(146*w/1280.0))) {
                    Layout map;
                    Check(Layout.HasHud(b,size),"covered HUD frame");
                    Check(Layout.Detect(b,size,out map,true) && map.Count(true)==count,
                        "zombie selection overlay, slot "+(i+1)+", count "+count+", width "+w);
                    var target=map.Target(i,new Settings {Zombie=true},size);
                    Check(Math.Abs(target.X-x*w/1280.0)<=1 && Math.Abs(target.Y-102*w/1280.0)<=1,
                        "covered zombie target");
                }
            }
        }
        using(var blank=(Bitmap)source.Clone()) {
            using(var g=Graphics.FromImage(blank))
            using(var fill=new SolidBrush(Color.FromArgb(68,69,104))) g.FillRectangle(fill,650,70,369,65);
            Layout map;
            Check(!Layout.Detect(blank,Native,out map,true),"blank zombie panel rejected");
        }
    }
    static void ProbeSdl(string dll,params Layout[] layouts){
        Check(Games.Matches(dll,Games.Sdl) && LoadLibraryEx(dll,IntPtr.Zero,0x900)!=IntPtr.Zero,"dll");
        Check(SDL_Init(0x20)!=0,"init");
        var window=SDL_CreateWindow("Private SDL input test",1280,720,8);
        Check(window!=IntPtr.Zero,"create");
        var hwnd=SDL_GetPointerProperty(SDL_GetWindowProperties(window),"SDL.window.win32.hwnd",IntPtr.Zero);
        Check(hwnd!=IntPtr.Zero,"hwnd");
        var ev=Marshal.AllocHGlobal(256);
        try {
            foreach(var layout in layouts) for(int side=0;side<2;side++) {
                bool zombie=side==1;
                int count=layout.Count(zombie);
                var original=new Point(475,350);
                while(SDL_PollEvent(ev)!=0) {}
                var rapid=count==6?new[]{4,5,4,5,5}:new[]{4,5,6,5,4,6,6};
                var digits=Enumerable.Range(0,count).Concat(rapid).ToArray();
                foreach(int digit in digits)
                    Check(Win.SendSlot(hwnd,layout.Slot(zombie,digit),original),"send");
                int events=0;
                for(int k=0;k<4;k++) while(SDL_PollEvent(ev)!=0) {
                    int t=Marshal.ReadInt32(ev);
                    if(t<0x400 || t>0x402) continue;
                    if(events>=4*digits.Length) {
                        Check(t==0x400,"unexpected SDL button event");
                        continue;
                    }
                    int phase=events%4;
                    var point=phase==3?original:layout.Slot(zombie,digits[events/4]);
                    float[] xy=new float[2];Marshal.Copy(IntPtr.Add(ev,28),xy,0,2);
                    Check(t==0x400+(phase==3?0:phase) && xy[0]==point.X && xy[1]==point.Y &&
                        (phase==0 || phase==3 || Marshal.ReadByte(ev,24)==1),"SDL event sequence at "+events);
                    events++;
                }
                Check(events==4*digits.Length,"missing SDL click or cursor restore: "+events);
                Console.WriteLine("SDL3 {0} slots, side {1}: all cards and rapid end-slot selection passed",count,side);
            }
        } finally { Marshal.FreeHGlobal(ev);SDL_Quit(); }
    }
    [STAThread] static int Main(string[] args) {
        try {
            Check(args.Length<=1,"Usage: Probe.exe [game folder]");
            ProbeBindings();
            Layout six,seven;
            using(var sample=Fixture(6,6)) {
                VerifyScales(sample,6,6);
                ProbeCoveredSlots(sample,6);
                six=Verified(sample,Native,6,6,Point.Empty,Native);
                using(var g=Graphics.FromImage(sample)) g.FillRectangle(Brushes.Black,267,75,358,56);
                Verified(sample,Native,0,6,Point.Empty,Native);
                using(var g=Graphics.FromImage(sample)) g.FillRectangle(Brushes.Black,650,75,370,56);
                Layout ignored;
                Check(!Layout.Detect(sample,Native,out ignored),"no recognizable slots");
            }
            using(var sample=Fixture(7,7)) {
                VerifyScales(sample,7,7);
                ProbeCoveredSlots(sample,7);
                seven=Verified(sample,Native,7,7,Point.Empty,Native);
            }
            using(var sample=Fixture(6,7)) VerifyScales(sample,6,7);
            using(var sample=Fixture(7,6)) VerifyScales(sample,7,6);
            ProbeCalibration(six,seven);
            Console.WriteLine("Synthetic HUD and calibration checks passed");
            foreach(var shot in Directory.Exists(@"tests\fixtures")?Directory.GetFiles(@"tests\fixtures","*-hud.png"):new string[0]) using(var sample=new Bitmap(shot)) {
                int count=Path.GetFileName(shot).StartsWith("7-")?7:6;
                VerifyScales(sample,count,count);
                ProbeCoveredSlots(sample,count);
                Console.WriteLine("Local HUD fixture passed: "+Path.GetFileName(shot));
            }
            if(args.Length==1) {
                string dir=Path.GetFullPath(args[0]), game=Path.Combine(dir,"Lawn.exe");
                Check(Games.Valid(game),"release game hashes");
                Check(Games.Find(game).Contains(game,StringComparer.OrdinalIgnoreCase),"local game discovery");
                Check(!Games.Valid(Path.Combine(dir,"SDL3.dll")),"invalid game rejection");
                ProbeSdl(Path.Combine(dir,"SDL3.dll"),six,seven);
            }
            return 0;
        } catch(Exception ex) { Console.Error.WriteLine(ex);return 1; }
    }
}
