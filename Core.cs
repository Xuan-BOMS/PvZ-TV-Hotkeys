using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Security.Cryptography;
using System.Windows.Forms;

namespace TVHotkeys {
    internal static class Games {
        internal const string Hash = "AD0B60084999EAC14CF68D5BB17EEFEB33629E167984C9DE02030C091285B3D4";
        internal const string Sdl = "F3DA36B11207813C14FD8C290DFDB9172CF5FA7F350E4F8FCD15E5D687525023";
        internal const string MainPak = "278AAFC3077A72AC0DD5D8818B797040FC518DC08E59584314C16FB939F2958F";
        static readonly object HashLock=new object();
        static readonly System.Collections.Generic.Dictionary<string,Tuple<long,long,bool>> Cache=new System.Collections.Generic.Dictionary<string,Tuple<long,long,bool>>(StringComparer.OrdinalIgnoreCase);
        internal static bool Same(string a, string b) {
            return string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
        }
        internal static bool Local(string path) {
            if (string.IsNullOrEmpty(path) || !Path.IsPathRooted(path) || path.StartsWith(@"\\")) return false;
            var drive = new DriveInfo(Path.GetPathRoot(path));
            return drive.DriveType == DriveType.Fixed || drive.DriveType == DriveType.Removable;
        }
        internal static bool Matches(string path, string expected) {
            lock(HashLock) {
                var info=new FileInfo(path);
                if(!info.Exists) return false;
                long length=info.Length,ticks=info.LastWriteTimeUtc.Ticks;
                Tuple<long,long,bool> cached;
                if(Cache.TryGetValue(path,out cached) && cached.Item1==length && cached.Item2==ticks) return cached.Item3;
                bool valid;
                if((Same(expected,Hash) && length!=7525376) ||
                   (Same(expected,Sdl) && length!=2491904) ||
                   (Same(expected,MainPak) && length!=136815307)) {
                    Cache[path]=Tuple.Create(length,ticks,false);
                    return false;
                }
                using (var stream = File.OpenRead(path))
                using (var sha = SHA256.Create())
                    valid=BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "") == expected;
                info.Refresh();
                if(!info.Exists || info.Length!=length || info.LastWriteTimeUtc.Ticks!=ticks) return false;
                Cache[path]=Tuple.Create(length,ticks,valid);
                return valid;
            }
        }
        internal static bool Valid(string path) {
            try {
                if (!Local(path) || !Same(Path.GetFileName(path), "Lawn.exe")) return false;
                var dir = Path.GetDirectoryName(path);
                string dll = Path.Combine(dir, "SDL3.dll");
                return File.Exists(path) && new FileInfo(path).Length == 7525376 &&
                    File.Exists(Path.Combine(dir, @"assets\setup.env")) &&
                    File.Exists(Path.Combine(dir, @"assets\main.pak")) &&
                    Matches(Path.Combine(dir,@"assets\main.pak"),MainPak) &&
                    File.Exists(Path.Combine(dir, "SDL3_net.dll")) && File.Exists(dll) &&
                    Matches(path, Hash) && Matches(dll, Sdl);
            } catch (Exception) { return false; }
        }
        internal static string ProcessFile(Process process) {
            try { return process.MainModule.FileName; } catch (Exception) { return null; }
        }
        internal static List<string> Find(string saved) {
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var paths = new List<string>();
            Action<string> add = p => { if (!string.IsNullOrEmpty(p) && seen.Add(p) && Valid(p)) paths.Add(p); };
            foreach (var p in Process.GetProcessesByName("Lawn"))
                using (p) add(ProcessFile(p));
            add(saved);
            var folder = new DirectoryInfo(AppDomain.CurrentDomain.BaseDirectory);
            for (int i=0; folder != null && i<3; i++,folder=folder.Parent)
                add(Path.Combine(folder.FullName, "Lawn.exe"));
            foreach (var root in new [] {
                Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),"Downloads"),
                Path.Combine(Settings.Home,"Programs")
            }) {
                try {
                    if (!Local(root) || !Directory.Exists(root)) continue;
                    add(Path.Combine(root,"Lawn.exe"));
                    foreach (var d in new DirectoryInfo(root).EnumerateDirectories().Take(160)) {
                        if ((d.Attributes & FileAttributes.ReparsePoint) == 0)
                            add(Path.Combine(d.FullName,"Lawn.exe"));
                    }
                } catch (IOException) {} catch (UnauthorizedAccessException) {}
            }
            return paths;
        }
    }

    [DataContract]
    internal sealed class Settings {
        internal static readonly string Home = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        internal static readonly string Dir = Path.Combine(Home, "PvZTVHotkeys");
        static readonly string FileName = Path.Combine(Dir,"config.json");
        [DataMember] public string Game=null;
        [DataMember] public bool Zombie=false;
        [DataMember] public bool Keypad=false;
        [DataMember] public int[] Hotkeys=Bindings.Defaults();
        [OnDeserialized] void LoadBindings(StreamingContext context) {
            if(!Bindings.Valid(Hotkeys)) Hotkeys=Bindings.Defaults();
        }
        internal int ActionFor(Keys data) { return Bindings.Match(Hotkeys,Keypad,data); }
        internal string KeyName(int action) { return Bindings.Name(Hotkeys[action]); }
        [DataMember(EmitDefaultValue=false)] public int[] PlantSix, PlantSeven, ZombieSix, ZombieSeven;
        internal int[] Points(int count) {
            if(count==6) return Zombie?ZombieSix:PlantSix;
            return Zombie?ZombieSeven:PlantSeven;
        }
        internal void SetPoints(int count,int[] points) {
            if(Zombie) {
                if(count==6) ZombieSix=points; else ZombieSeven=points;
            } else {
                if(count==6) PlantSix=points; else PlantSeven=points;
            }
        }
        internal void ResetPoints() { SetPoints(6,null);SetPoints(7,null); }
        internal static Settings Load() {
            try {
                if (new FileInfo(FileName).Length < 16384)
                    using (var f=File.OpenRead(FileName))
                        return (Settings)new DataContractJsonSerializer(typeof(Settings)).ReadObject(f) ?? new Settings();
            } catch (Exception) {}
            return new Settings();
        }
        internal bool Save() {
            try {
                Directory.CreateDirectory(Dir);
                var temp=FileName+"."+Guid.NewGuid().ToString("N")+".tmp";
                using (var f=File.Open(temp,FileMode.CreateNew,FileAccess.Write))
                    new DataContractJsonSerializer(typeof(Settings)).WriteObject(f,this);
                if (File.Exists(FileName)) File.Replace(temp,FileName,null);
                else File.Move(temp,FileName);
                return true;
            } catch (Exception) { return false; }
        }
    }

    internal struct Layout {
        readonly double X,Y;
        readonly double Sx,Sy;
        int plants,zombies;
        static readonly int[] RailRows={78,96,113,134}, SeamRows={76,85,96,107,116,123,129};
        internal Layout(double x,double y,double sx,double sy) { X=x;Y=y;Sx=sx;Sy=sy;plants=zombies=0; }
        internal Point At(double x,double y) {
            return new Point((int)Math.Round(X+x*Sx), (int)Math.Round(Y+y*Sy));
        }
        internal int Count(bool zombie) { return zombie?zombies:plants; }
        static int Step(int count) { return count==6?59:51; }
        static int First(bool zombie,int count) { return count==6?(zombie?688:304):(zombie?683:298); }
        internal Point Slot(bool zombie,int index) {
            int count=Count(zombie);
            if(index<0 || index>=count) throw new ArgumentOutOfRangeException("index");
            return At(First(zombie,count)+Step(count)*index,102);
        }
        internal static IEnumerable<Layout> Options(Size size) {
            double w=size.Width/1280.0,h=size.Height/720.0,fit=Math.Min(w,h);
            yield return new Layout((size.Width-1280*fit)/2,(size.Height-720*fit)/2,fit,fit);
            if (Math.Abs(w-h)>0.002) {
                yield return new Layout(0,0,w,h);
                if (w<h) yield return new Layout((size.Width-1280*h)/2,0,h,h);
            }
        }
        static bool Brown(Color c) {
            return c.R>=83 && c.R<=247 && c.G>=32 && c.G<=137 && c.B<=82 &&
                c.R>1.52*c.G && c.G>1.36*c.B;
        }
        static bool Purple(Color c) {
            return c.R>=65 && c.R<=185 && Math.Abs(c.R-c.G)<=13 && c.B-c.G>=19 && c.B-c.G<=62;
        }
        static bool Near(Bitmap bit, Point p, bool purple) {
            for(int dy=-1;dy<=1;dy++) for(int dx=-1;dx<=1;dx++) {
                int x=p.X+dx,y=p.Y+dy;
                if(x<0 || y<0 || x>=bit.Width || y>=bit.Height) continue;
                var c=bit.GetPixel(x,y);
                if(purple ? Purple(c) : Brown(c)) return true;
            }
            return false;
        }
        bool HasRails(Bitmap bit) {
            int left=0,right=0,railsA=0,railsB=0;
            foreach(int y in RailRows) {
                if(Near(bit,At(201,y),false)) left++;
                if(Near(bit,At(1088,y),true)) right++;
            }
            if(left<3 || right<3) return false;
            for(int i=0;i<12;i++) {
                int a=288+29*i,b=672+29*i;
                if(Near(bit,At(a,64),false) && Near(bit,At(a,140),false)) railsA++;
                if(Near(bit,At(b,64),true) && Near(bit,At(b,140),true)) railsB++;
            }
            return railsA>=5 && railsB>=5;
        }
        static int Luma(Color c) { return (2*c.R+3*c.G+c.B)/6; }
        int Luma(Bitmap bit,double x,int y) {
            var p=At(x,y);
            return Luma(bit.GetPixel(p.X,p.Y));
        }
        bool Seam(Bitmap bit,bool zombie,double x) {
            int dark=0,c0=0,c1=0,c2=0;
            int r=zombie?68:110,g=zombie?69:50,b=zombie?104:19;
            foreach(int row in SeamRows) {
                var mid=At(x,row);
                var a=bit.GetPixel(At(x-2,row).X,mid.Y);
                var c=bit.GetPixel(mid.X,mid.Y);
                var d=bit.GetPixel(At(x+2,row).X,mid.Y);
                if(CloseColor(a,r,g,b)) c0++;
                if(CloseColor(c,r,g,b)) c1++;
                if(CloseColor(d,r,g,b)) c2++;
                int left=Math.Max(Luma(bit,x-8,row),Luma(bit,x-6,row));
                int right=Math.Max(Luma(bit,x+6,row),Luma(bit,x+8,row));
                if(Math.Min(left,right)-Math.Min(Luma(a),Math.Min(Luma(c),Luma(d)))>=9) dark++;
            }
            return c0>=5 || c1>=5 || c2>=5 || dark>=6;
        }
        static bool CloseColor(Color c,int r,int g,int b) {
            return Math.Abs(c.R-r)<=24 && Math.Abs(c.G-g)<=24 && Math.Abs(c.B-b)<=24;
        }
        // Six-slot zombie dividers are nine pixels wide. Seven-slot dividers are only one.
        bool WideDivider(Bitmap bit,int x) {
            int hits=0;
            foreach(int y in SeamRows) {
                var p=At(x,y);
                if(IsDivider(bit.GetPixel(p.X,p.Y)) && IsDivider(bit.GetPixel(At(x-2,y).X,p.Y)) &&
                   IsDivider(bit.GetPixel(At(x+2,y).X,p.Y))) hits++;
            }
            return hits>=5;
        }
        static bool IsDivider(Color c) {
            return Math.Abs(c.R-68)<=12 && Math.Abs(c.G-69)<=12 && Math.Abs(c.B-104)<=12;
        }
        int CountSeams(Bitmap bit,bool zombie,int count) {
            int x=count==6?(zombie?716:333):(zombie?708:323);
            int hits=0;
            for(int i=0;i<count-1;i++,x+=Step(count)) {
                if(zombie && count==6 ? WideDivider(bit,x) : Seam(bit,zombie,x)) hits++;
            }
            return hits;
        }
        int DetectCount(Bitmap bit,bool zombie) {
            var a=At(zombie?650:260,76);
            var b=At(zombie?1015:630,129);
            if(a.X<0 || a.Y<0 || b.X>=bit.Width || b.Y>=bit.Height) return 0;
            if(zombie) {
                int varied=0;
                foreach(int row in SeamRows) {
                    int low=255,high=0;
                    for(int x=677;x<1000;x+=15) {
                        int v=Luma(bit,x,row);
                        low=Math.Min(low,v);
                        high=Math.Max(high,v);
                    }
                    if(high-low>=18) varied++;
                }
                if(varied<3) return 0;
            }
            int six=CountSeams(bit,zombie,6);
            if(zombie && six>=2) return 6;
            int seven=CountSeams(bit,zombie,7);
            if(zombie) return six==0 && seven>=2?7:0;
            if(six>=3 && six>=seven+2) return 6;
            if(seven>=3 && seven>=six+2) return 7;
            return 0;
        }
        internal bool NearSlot(bool zombie,int index,Point p) {
            if(index<0 || index>=Count(zombie)) return false;
            var center=Slot(zombie,index);
            return Math.Abs((double)p.X-center.X)<=18*Sx && Math.Abs((double)p.Y-center.Y)<=26*Sy;
        }
        static Point Interpolate(int[] a,int index) {
            return new Point((int)Math.Round(a[2]+((double)a[4]-a[2])*index/5),
                             (int)Math.Round(a[3]+((double)a[5]-a[3])*index/5));
        }
        internal bool Calibrated(int[] points,bool zombie,Size size) {
            int count=Count(zombie);
            if(count==0 || points==null || points.Length!=6 || points[0]!=size.Width || points[1]!=size.Height) return false;
            if(!NearSlot(zombie,0,new Point(points[2],points[3])) || !NearSlot(zombie,5,new Point(points[4],points[5])) ||
               Math.Abs((double)points[3]-points[5])>20*Sy) return false;
            for(int i=1;i<count;i++)
                if(!NearSlot(zombie,i,Interpolate(points,i))) return false;
            return true;
        }
        internal Point Target(int index,Settings cfg,Size size) {
            var center=Slot(cfg.Zombie,index);
            var points=cfg.Points(Count(cfg.Zombie));
            return Calibrated(points,cfg.Zombie,size)?Interpolate(points,index):center;
        }
        internal static bool HasHud(Bitmap bit,Size size) {
            foreach(var option in Options(size)) if(option.HasRails(bit)) return true;
            return false;
        }
        internal static bool Detect(Bitmap bit,Size size,out Layout map,bool? onlySide=null) {
            map=new Layout();
            foreach(var option in Options(size)) {
                if(!option.HasRails(bit)) continue;
                var candidate=option;
                if(onlySide!=true) candidate.plants=option.DetectCount(bit,false);
                if(onlySide!=false) candidate.zombies=option.DetectCount(bit,true);
                if(onlySide.HasValue ? candidate.Count(onlySide.Value)!=0 : candidate.plants!=0 && candidate.zombies!=0) {
                    map=candidate;return true;
                }
                if(map.plants==0 && map.zombies==0 && (candidate.plants!=0 || candidate.zombies!=0)) map=candidate;
            }
            return map.plants!=0 || map.zombies!=0;
        }
    }

    internal static class Win {
        [StructLayout(LayoutKind.Sequential)] struct Rect { public int left,top,right,bottom; }
        [DllImport("user32.dll")] internal static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] internal static extern uint GetWindowThreadProcessId(IntPtr h,out int pid);
        [DllImport("user32.dll")] static extern bool GetClientRect(IntPtr h,out Rect rect);
        [DllImport("user32.dll")] static extern bool ClientToScreen(IntPtr h,ref Point point);
        [DllImport("user32.dll")] internal static extern IntPtr WindowFromPoint(Point p);
        [DllImport("user32.dll")] static extern short GetAsyncKeyState(int code);
        [DllImport("user32.dll",SetLastError=true)] static extern bool PostMessage(IntPtr h,uint msg,IntPtr w,IntPtr l);
        internal static bool Down(Keys key) { return GetAsyncKeyState((int)key)<0; }
        internal static Keys Modifiers() {
            return (Down(Keys.ControlKey)?Keys.Control:Keys.None) |
                   (Down(Keys.ShiftKey)?Keys.Shift:Keys.None) | (Down(Keys.Menu)?Keys.Alt:Keys.None);
        }
        internal static bool WindowsKey() { return Down(Keys.LWin) || Down(Keys.RWin); }
        internal static bool Busy() {
            return WindowsKey() || Down(Keys.LButton) || Down(Keys.RButton) || Down(Keys.MButton);
        }
        internal static bool Bounds(IntPtr h,out Rectangle bounds) {
            Rect r;
            var p=Point.Empty;
            bounds=Rectangle.Empty;
            if(!GetClientRect(h,out r) || !ClientToScreen(h,ref p) ||
               r.right<600 || r.bottom<330 || r.right>16384 || r.bottom>8192) return false;
            bounds = new Rectangle(p.X,p.Y,r.right,r.bottom);
            return true;
        }
        internal static bool ReadHud(Rectangle b,out Layout layout,bool? side=null) {
            int height=0;
            foreach(var m in Layout.Options(b.Size)) height=Math.Max(height,m.At(0,146).Y+2);
            using (var bit=new Bitmap(b.Width,height))
            using (var g=Graphics.FromImage(bit)) {
                g.CopyFromScreen(b.Location,Point.Empty,bit.Size);
                if(side.HasValue) return Layout.Detect(bit,b.Size,out layout,side);
                layout=new Layout();
                return Layout.HasHud(bit,b.Size);
            }
        }
        static IntPtr Coord(Point p) { return (IntPtr)((p.Y<<16)|p.X); }
        internal static bool SendSlot(IntPtr h,Point card,Point original) {
            var a=Coord(card);
            var z=IntPtr.Zero;
            if (!PostMessage(h,0x200,z,a)) return false;
            bool down=PostMessage(h,0x201,(IntPtr)1,a);
            bool up=!down || PostMessage(h,0x202,z,a) || PostMessage(h,0x202,z,a);
            return PostMessage(h,0x200,z,Coord(original)) && down && up;
        }
        internal static bool Select(IntPtr h, int pid, Rectangle b,Point card) {
            int now;
            Rectangle current;
            Point p=Cursor.Position;
            var absolute=new Point(b.Left+card.X,b.Top+card.Y);
            if(!b.Contains(p) || !b.Contains(absolute) || WindowFromPoint(absolute)!=h ||
               WindowFromPoint(p)!=h || Busy() || !Bounds(h,out current) || current!=b ||
               GetWindowThreadProcessId(h,out now)==0 || now!=pid || h!=GetForegroundWindow()) return false;
            return SendSlot(h,card,new Point(p.X-b.X,p.Y-b.Y));
        }
    }
}
