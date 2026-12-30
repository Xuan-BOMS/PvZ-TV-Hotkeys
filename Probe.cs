using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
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
    static void ProbeSdl(string dll){
        Check(Games.Matches(dll,Games.Sdl) && LoadLibraryEx(dll,IntPtr.Zero,0x900)!=IntPtr.Zero,"dll");
        Check(SDL_Init(0x20)!=0,"init");
        var window=SDL_CreateWindow("Private SDL input test",1280,720,8);
        Check(window!=IntPtr.Zero,"create");
        var hwnd=SDL_GetPointerProperty(SDL_GetWindowProperties(window),"SDL.window.win32.hwnd",IntPtr.Zero);
        Check(hwnd!=IntPtr.Zero,"hwnd");
        var ev=Marshal.AllocHGlobal(256);
        try {
            for (int i=0;i<12;i++){
                var point=new Layout(0,0,1,1).Slot(i>=6,i%6);
                Check(Win.SendSlot(hwnd,point,new Point(475,350)),"send");
                int clicks=0,restores=0;
                for (int k=0;k<4;k++) while(SDL_PollEvent(ev)!=0){
                    int t=Marshal.ReadInt32(ev);
                    if(t<0x400 || t>0x402)continue;
                    float[] xy=new float[2];Marshal.Copy(IntPtr.Add(ev,28),xy,0,2);
                    if(t==0x400) { if(xy[0]==475 && xy[1]==350 && clicks==2)restores++;continue; }
                    Check(t==0x401+clicks && xy[0]==point.X && xy[1]==point.Y && Marshal.ReadByte(ev,24)==1,"SDL click mismatch");
                    clicks++;
                }
                Check(clicks==2 && restores==1,"SDL event sequence");
            }
            Console.WriteLine("12 SDL3 plant/zombie card selections passed");
        } finally { Marshal.FreeHGlobal(ev);SDL_Quit(); }
    }
    [STAThread] static int Main(string[] args) {
        try {
            Check(args.Length<=1,"Usage: Probe.exe [game folder]");
            using(var sample=new Bitmap(1280,146)) {
                using(var g=Graphics.FromImage(sample)) {
                    g.Clear(Color.Black);
                    using(var brown=new SolidBrush(Color.FromArgb(160,90,60))) g.FillRectangle(brown,197,60,430,84);
                    using(var purple=new SolidBrush(Color.FromArgb(108,106,147))) g.FillRectangle(purple,666,60,427,84);
                    for(int i=0;i<6;i++) {
                        g.FillRectangle(Brushes.Olive,279+59*i,70,48,65);
                        g.FillRectangle(Brushes.SlateGray,662+59*i,70,48,65);
                    }
                }
                Check(sample.Size==new Size(1280,146),"HUD fixture size");
                Console.WriteLine("Synthetic HUD layout");
                foreach(int w in new[]{640,960,1280,1366,1600,1920,2560,3840}){
                    var size=new Size(w,(int)Math.Round(w*9.0/16));
                    using (var b=new Bitmap(sample,w,(int)Math.Round(sample.Height*w/1280.0))) {
                        Layout m;
                        Check(Layout.Detect(b,size,out m),"HUD detection "+w);
                        for(int side=0;side<2;side++) for(int i=0;i<6;i++) {
                            var expected=m.At((side==1?686:303)+59*i,102);
                            var actual=m.Slot(side==1,i);
                            Check(Math.Abs(expected.X-actual.X)<=1 && Math.Abs(expected.Y-actual.Y)<=1,"slot mapping");
                        }
                        Console.WriteLine("  {0}px window passed",w);
                    }
                }
            }
            Check(!new Layout(0,0,1,1).Calibrated(null,false,new Size(1280,720)),"missing calibration rejected");
            foreach(var shot in Directory.Exists(@"tests\fixtures")?Directory.GetFiles(@"tests\fixtures","*-hud.png"):new string[0]) using(var sample=new Bitmap(shot)) {
                Layout layout;
                foreach(int w in new[]{640,960,1280,1366,1600,1920,2560,3840})
                    using(var bmp=new Bitmap(sample,w,(int)Math.Round(146*w/1280.0)))
                        Check(Layout.Detect(bmp,new Size(w,(int)Math.Round(w*9.0/16)),out layout),"Local HUD fixture "+w);
                Console.WriteLine("Local HUD fixture passed: "+Path.GetFileName(shot));
            }
            if(args.Length==1) {
                string dir=Path.GetFullPath(args[0]), game=Path.Combine(dir,"Lawn.exe");
                Check(Games.Valid(game),"release game hashes");
                Check(Games.Find(game).Contains(game,StringComparer.OrdinalIgnoreCase),"local game discovery");
                Check(!Games.Valid(Path.Combine(dir,"SDL3.dll")),"invalid game rejection");
                ProbeSdl(Path.Combine(dir,"SDL3.dll"));
            }
            return 0;
        } catch(Exception ex) { Console.Error.WriteLine(ex);return 1; }
    }
}
